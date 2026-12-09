using System;
using System.Collections.Generic;
using UnityEngine;

namespace Karhutla
{
    /// <summary>
    /// Satu slot kegiatan jadwal harian NPC untuk satu periode waktu (Pagi, Siang, Malam).
    /// </summary>
    [Serializable]
    public class ScheduleSlot
    {
        public TimeOfDay period;
        public string locationName;
        public Vector3 destination;
        public float wanderRadius = 3f;
        public string activityDescription;

        public ScheduleSlot() { }

        public ScheduleSlot(TimeOfDay p, string loc, Vector3 dest, float radius, string act)
        {
            period = p;
            locationName = loc;
            destination = dest;
            wanderRadius = radius;
            activityDescription = act;
        }
    }

    /// <summary>
    /// Kelompok slot jadwal harian NPC untuk satu fase cerita tertentu.
    /// </summary>
    [Serializable]
    public class PhaseScheduleEntry
    {
        public StoryPhase phase;
        public List<ScheduleSlot> slots = new List<ScheduleSlot>();
    }

    /// <summary>
    /// Jadwal & Rutinitas Harian Warga (GDD Bab 6.3, 8.2 & 8.3).
    /// Mengatur pergerakan warga antar lokasi sesuai periode waktu (Pagi, Siang, Malam),
    /// fase cerita (Tenang, Ketegangan, Bencana Kebakaran), serta kondisi darurat/butuh bantuan.
    /// </summary>
    [RequireComponent(typeof(NpcController))]
    public class NpcSchedule : MonoBehaviour
    {
        [Header("Jadwal Periode Default / Fase Tenang (Pagi, Siang, Malam)")]
        public List<ScheduleSlot> dailySlots = new List<ScheduleSlot>();

        [Header("Jadwal Dinamis per Fase Cerita (GDD Bab 8.2 & 8.3)")]
        public List<PhaseScheduleEntry> phaseSchedules = new List<PhaseScheduleEntry>();

        [Header("Jadwal Darurat / Bencana (Opsional)")]
        [Tooltip("Jika dicentang, saat bencana masuk tingkat Bahaya/Kritis, NPC pindah ke lokasi darurat.")]
        public bool hasEmergencySchedule = true;
        public string emergencyLocationName = "Posko Balai Desa";
        public Vector3 emergencyDestination = new Vector3(-2f, 1f, 12f);
        public float emergencyWanderRadius = 2.5f;
        public string emergencyActivity = "Siaga di Posko Darurat";

        private NpcController controller;
        private ScheduleSlot activeSlot;
        private bool inEmergency;

        public StoryPhase CurrentPhaseApplied { get; private set; }
        public bool IsInEmergency => inEmergency;
        public string CurrentLocationName
        {
            get
            {
                if (controller != null && controller.PopulationState == NpcPopulationState.Mengungsi)
                    return "Posko Pengungsian Luar Desa";
                return inEmergency ? emergencyLocationName : (activeSlot != null ? activeSlot.locationName : "Desa");
            }
        }
        public string CurrentActivity
        {
            get
            {
                if (controller != null && controller.PopulationState == NpcPopulationState.Mengungsi)
                    return "Mengungsi";
                if (controller != null && controller.PopulationState == NpcPopulationState.ButuhBantuan)
                    return "Membutuhkan bantuan segera";
                return inEmergency ? emergencyActivity : (activeSlot != null ? activeSlot.activityDescription : "Beraktivitas");
            }
        }

        private void Awake()
        {
            controller = GetComponent<NpcController>();
        }

        private void Start()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPeriodChanged += HandlePeriodChanged;
                TimeManager.Instance.OnDayChanged += HandleDayChanged;
                TimeManager.Instance.OnTimeSkipped += HandleTimeSkipped;
                TimeManager.Instance.OnTimeJumped += HandleTimeJumped;
            }

            if (DisasterSystem.Instance != null)
            {
                DisasterSystem.Instance.OnDangerChanged += HandleDangerChanged;
            }

            if (DisasterTimeline.Instance != null)
            {
                DisasterTimeline.Instance.OnPhaseChanged += HandlePhaseChanged;
            }

            // Lengkapi profil fase default bila belum diatur di Inspector
            NpcPhaseStoryProfile.ApplyDefaultsIfMissing(controller, this);

            // Inisialisasi awal posisi jadwal
            ApplySchedule(immediate: true);
        }

        private void OnDestroy()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPeriodChanged -= HandlePeriodChanged;
                TimeManager.Instance.OnDayChanged -= HandleDayChanged;
                TimeManager.Instance.OnTimeSkipped -= HandleTimeSkipped;
                TimeManager.Instance.OnTimeJumped -= HandleTimeJumped;
            }

            if (DisasterSystem.Instance != null)
            {
                DisasterSystem.Instance.OnDangerChanged -= HandleDangerChanged;
            }

            if (DisasterTimeline.Instance != null)
            {
                DisasterTimeline.Instance.OnPhaseChanged -= HandlePhaseChanged;
            }
        }

        private void HandlePeriodChanged(TimeOfDay newPeriod)
        {
            ApplySchedule(immediate: false);
        }

        private void HandleDayChanged(int day)
        {
            ApplySchedule(immediate: false);
        }

        private void HandleTimeSkipped(int fromDay, int toDay)
        {
            ApplySchedule(immediate: true);
        }

        private void HandleTimeJumped()
        {
            ApplySchedule(immediate: true);
        }

        private void HandleDangerChanged(DangerLevel danger)
        {
            ApplySchedule(immediate: false);
        }

        private void HandlePhaseChanged(StoryPhase newPhase)
        {
            ApplySchedule(immediate: false);
        }

        /// <summary>
        /// Menerapkan jadwal saat ini ke NPC Controller.
        /// immediate = true jika waktu melompat/skip atau saat load game (teleport instan).
        /// </summary>
        public void ApplySchedule(bool immediate = false)
        {
            if (controller == null) controller = GetComponent<NpcController>();
            if (controller == null) return;

            CurrentPhaseApplied = DisasterTimeline.Instance != null ? DisasterTimeline.Instance.CurrentPhase : StoryPhase.Pengenalan;

            if (controller.PopulationState == NpcPopulationState.Mengungsi || controller.PopulationState == NpcPopulationState.Meninggal)
            {
                inEmergency = true;
                activeSlot = null;
                return;
            }

            if (controller.PopulationState == NpcPopulationState.ButuhBantuan)
            {
                inEmergency = true;
                var def = ItemDatabase.Get(controller.assistanceItemId);
                string itemName = def != null ? def.DisplayName : controller.assistanceItemId;
                string loc = !string.IsNullOrEmpty(emergencyLocationName) ? emergencyLocationName : "Desa";
                controller.SetScheduleTarget(controller.transform.position, 0.8f, loc, "Butuh bantuan (" + itemName + ")!", true);
                return;
            }

            var disaster = DisasterSystem.Instance;
            bool dangerState = disaster != null && disaster.CurrentDanger >= DangerLevel.Bahaya;

            if (hasEmergencySchedule && dangerState)
            {
                inEmergency = true;
                controller.SetScheduleTarget(emergencyDestination, emergencyWanderRadius, emergencyLocationName, emergencyActivity, immediate);
                return;
            }

            inEmergency = false;
            TimeOfDay currentPeriod = TimeManager.Instance != null ? TimeManager.Instance.Period : TimeOfDay.Pagi;
            List<ScheduleSlot> slots = FindSlotsForPhase(CurrentPhaseApplied);
            activeSlot = FindSlotForPeriod(slots, currentPeriod) ?? FindSlotForPeriod(dailySlots, currentPeriod);

            if (activeSlot != null)
            {
                controller.SetScheduleTarget(activeSlot.destination, activeSlot.wanderRadius, activeSlot.locationName, activeSlot.activityDescription, immediate);
            }
        }

        private List<ScheduleSlot> FindSlotsForPhase(StoryPhase phase)
        {
            var exact = FindExactPhaseSlots(phase);
            if (exact != null && exact.Count > 0) return exact;

            // Fallback bertahap dalam satu babak cerita yang sama
            if (phase == StoryPhase.PuncakDarurat)
                return FindExactPhaseSlots(StoryPhase.FokusSurvival) ?? FindExactPhaseSlots(StoryPhase.KebakaranMulai) ?? dailySlots;
            if (phase == StoryPhase.FokusSurvival)
                return FindExactPhaseSlots(StoryPhase.KebakaranMulai) ?? dailySlots;
            if (phase == StoryPhase.Ketegangan)
                return FindExactPhaseSlots(StoryPhase.InsidenKorupsi) ?? dailySlots;
            if (phase == StoryPhase.TandaAwal)
                return FindExactPhaseSlots(StoryPhase.Pengenalan) ?? dailySlots;

            return dailySlots;
        }

        private List<ScheduleSlot> FindExactPhaseSlots(StoryPhase phase)
        {
            for (int i = 0; i < phaseSchedules.Count; i++)
            {
                if (phaseSchedules[i] != null && phaseSchedules[i].phase == phase && phaseSchedules[i].slots != null && phaseSchedules[i].slots.Count > 0)
                    return phaseSchedules[i].slots;
            }
            return null;
        }

        private static ScheduleSlot FindSlotForPeriod(List<ScheduleSlot> slots, TimeOfDay period)
        {
            if (slots == null || slots.Count == 0) return null;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].period == period) return slots[i];
            }

            // Fallback: slot pertama jika tidak ditemukan
            return slots[0];
        }

        /// <summary>
        /// Menambahkan atau memperbarui slot jadwal untuk fase cerita & periode waktu tertentu.
        /// </summary>
        public void SetPhaseSlot(StoryPhase phase, TimeOfDay period, string locName, Vector3 dest, float radius, string activity)
        {
            PhaseScheduleEntry entry = null;
            for (int i = 0; i < phaseSchedules.Count; i++)
            {
                if (phaseSchedules[i] != null && phaseSchedules[i].phase == phase)
                {
                    entry = phaseSchedules[i];
                    break;
                }
            }
            if (entry == null)
            {
                entry = new PhaseScheduleEntry { phase = phase };
                phaseSchedules.Add(entry);
            }

            for (int i = 0; i < entry.slots.Count; i++)
            {
                if (entry.slots[i].period == period)
                {
                    entry.slots[i].locationName = locName;
                    entry.slots[i].destination = dest;
                    entry.slots[i].wanderRadius = radius;
                    entry.slots[i].activityDescription = activity;
                    return;
                }
            }
            entry.slots.Add(new ScheduleSlot(period, locName, dest, radius, activity));
        }

        /// <summary>
        /// Menambahkan atau memperbarui slot jadwal untuk periode tertentu.
        /// </summary>
        public void SetSlot(TimeOfDay period, string locName, Vector3 dest, float radius, string activity)
        {
            for (int i = 0; i < dailySlots.Count; i++)
            {
                if (dailySlots[i].period == period)
                {
                    dailySlots[i].locationName = locName;
                    dailySlots[i].destination = dest;
                    dailySlots[i].wanderRadius = radius;
                    dailySlots[i].activityDescription = activity;
                    return;
                }
            }
            dailySlots.Add(new ScheduleSlot(period, locName, dest, radius, activity));
        }
    }
}
