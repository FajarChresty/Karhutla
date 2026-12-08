using System;
using System.Collections.Generic;
using UnityEngine;

namespace Karhutla
{
    public enum OfficialInvestigationStatus
    {
        AktifMenjabat,
        TertekanProtes,
        Dinonaktifkan,
        DiprosesHukum
    }

    public enum ForemanInvestigationStatus
    {
        AktifBertugas,
        DiawasiWarga,
        Diberhentikan,
        Ditahan
    }

    [Serializable]
    public class ClueData
    {
        public string id;
        public string title;
        public string locationName;
        [TextArea(2, 5)]
        public string description;
    }

    /// <summary>
    /// Sistem Penyelidikan & Misi Mengungkap Pejabat Korup (GDD Bab 3.4 & 3.5).
    ///
    /// Aturan GDD:
    ///  - Pemain menyelidiki izin pembukaan lahan ilegal yang menjadi akar bencana karhutla.
    ///  - Mengumpulkan bukti (clues) dari berbagai penjuru desa (Balai Desa, Pondok Gambut, dll).
    ///  - Melakukan konfrontasi bersama jurnalis & warga untuk membongkar perizinan korup ke penegak hukum.
    ///  - Keberhasilan misi ini menjadi salah satu dari 3 pilar penentu Ending permainan.
    /// </summary>
    public class InvestigationSystem : MonoBehaviour
    {
        public static InvestigationSystem Instance { get; private set; }

        public const string ClueKonsesi = "clue_konsesi";
        public const string ClueKwitansi = "clue_kwitansi";
        public const string CluePetaBakar = "clue_peta_bakar";
        public const string ClueMandor = "clue_mandor";

        public static readonly ClueData[] AllClues =
        {
            new ClueData
            {
                id = ClueKonsesi,
                title = "Salinan Izin Konsesi Bodong PT Sawit Alam",
                locationName = "Arsip Balai Desa",
                description = "Dokumen izin pelepasan kawasan hutan lindung gambut dengan tanda tangan palsu dan cap stempel ilegal milik pejabat daerah."
            },
            new ClueData
            {
                id = ClueKwitansi,
                title = "Buku Kas & Kwitansi Aliran Dana Siluman",
                locationName = "Berkas Investigasi Mas Hendra",
                description = "Catatan transfer uang pelicin ratusan juta rupiah yang mengalir ke rekening oknum aparat desa untuk membiarkan pembakaran lahan."
            },
            new ClueData
            {
                id = CluePetaBakar,
                title = "Peta Titik Koordinat Sulutan Api Gambut",
                locationName = "Pondok Ladang Gambut",
                description = "Peta topografi konsesi gambut dengan coretan koordinat titik sulutan api yang sengaja diatur searah angin menuju pemukiman warga."
            },
            new ClueData
            {
                id = ClueMandor,
                title = "Buku Harian Operasional Mandor Tejo",
                locationName = "Pondok Mandor Sawit",
                description = "Log kerja harian mandor lapangan yang mencatat perintah 'pembersihan cepat lahan gambut sebelum musim hujan' dari petinggi korporasi."
            }
        };

        private readonly HashSet<string> collectedClueIds = new HashSet<string>();

        public bool CorruptionExposed { get; private set; }
        // [NOTE - Fase Kebakaran] Pencatatan jumlah partisipasi aksi protes warga.
        public int ProtestCount { get; private set; }
        public OfficialInvestigationStatus OfficialStatus { get; private set; } = OfficialInvestigationStatus.AktifMenjabat;
        public ForemanInvestigationStatus ForemanStatus { get; private set; } = ForemanInvestigationStatus.AktifBertugas;
        public int ClueCount => collectedClueIds.Count;
        public int TotalClues => AllClues.Length;
        public bool HasProtestMomentum => ProtestCount >= 1;
        public bool CanExpose => ClueCount >= 3 && !CorruptionExposed;
        public bool CanConfront => ClueCount >= 3 && HasProtestMomentum && !CorruptionExposed;

        public event Action<ClueData> OnClueFound;
        public event Action OnCorruptionExposed;
        public event Action<OfficialInvestigationStatus, ForemanInvestigationStatus> OnStatusChanged;

        public void RecordProtest()
        {
            ProtestCount++;
            UpdateTargetStatuses();
            if (CanConfront)
            {
                Notifier.Show("Gelombang protes warga menguat! Temui Mas Hendra, Pak Kades, atau Podium Balai Desa untuk konfrontasi terbuka!");
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool HasClue(string clueId)
        {
            return collectedClueIds.Contains(clueId);
        }

        public static ClueData GetClueData(string clueId)
        {
            foreach (var c in AllClues) if (c.id == clueId) return c;
            return null;
        }

        /// <summary>Kumpulkan bukti penyelidikan baru.</summary>
        public bool CollectClue(string clueId)
        {
            var data = GetClueData(clueId);
            if (data == null) return false;

            if (collectedClueIds.Add(clueId))
            {
                Notifier.Show("BUKTI DITEMUKAN [" + ClueCount + "/" + TotalClues + "]:\n" + data.title + " (" + data.locationName + ")");
                DayReportSystem.LogActivity("Menemukan bukti korupsi: " + data.title);
                OnClueFound?.Invoke(data);

                if (CanExpose)
                {
                    UpdateTargetStatuses();
                    if (HasProtestMomentum)
                    {
                        Notifier.Show("Bukti sudah cukup kuat (" + ClueCount + "/" + TotalClues + ") dan dukungan warga siap! Temui Mas Hendra atau Pak Kades untuk konfrontasi!");
                    }
                    else
                    {
                        Notifier.Show("Bukti sudah cukup kuat (" + ClueCount + "/" + TotalClues + ")! Ikuti Aksi Protes Warga di Podium Balai Desa untuk menggalang konfrontasi bersama Mas Hendra.");
                    }
                }
                return true;
            }
            return false;
        }

        private void UpdateTargetStatuses()
        {
            if (CorruptionExposed) return;

            var nextOfficial = OfficialStatus;
            var nextForeman = ForemanStatus;

            if (HasProtestMomentum || ClueCount >= 3)
            {
                if (nextOfficial == OfficialInvestigationStatus.AktifMenjabat)
                    nextOfficial = OfficialInvestigationStatus.TertekanProtes;
                if (nextForeman == ForemanInvestigationStatus.AktifBertugas)
                    nextForeman = ForemanInvestigationStatus.DiawasiWarga;
            }

            if (nextOfficial != OfficialStatus || nextForeman != ForemanStatus)
            {
                OfficialStatus = nextOfficial;
                ForemanStatus = nextForeman;
                DayReportSystem.LogActivity("Status Investigasi: Pejabat " + GetStatusLabel(OfficialStatus) + ", Mandor " + GetStatusLabel(ForemanStatus));
                OnStatusChanged?.Invoke(OfficialStatus, ForemanStatus);
            }
        }

        /// <summary>
        /// Memulai adegan konfrontasi terbuka sebelum status pejabat/mandor berubah dan skandal dibongkar.
        /// </summary>
        public void StartConfrontationSequence(string title = "Konfrontasi Skandal Izin Gambut")
        {
            if (CorruptionExposed)
            {
                Notifier.Show("Skandal perizinan ilegal sudah resmi dilaporkan ke publik dan penegak hukum.");
                return;
            }

            if (ClueCount < 3)
            {
                Notifier.Show("Bukti belum cukup kuat! Kumpulkan setidaknya 3 bukti dokumen ilegal (" + ClueCount + "/3).");
                return;
            }

            if (!HasProtestMomentum)
            {
                Notifier.Show("Dukungan warga belum terkonsolidasi! Ikuti Aksi Protes Warga di Podium Balai Desa terlebih dahulu.");
                return;
            }

            if (DialogueManager.Instance != null && !DialogueManager.Instance.IsActive)
            {
                string[] confrontationLines =
                {
                    "Mas Hendra: \"Warga desa sudah berkumpul! Pak Kades Surya, Pak Tejo, jelaskan salinan izin konsesi dan catatan aliran dana ini!\"",
                    "Pak Tejo: \"Sa-saya cuma menjalankan perintah atasan proyek! Jangan libatkan saya sendirian!\"",
                    "Pak Kades Surya: \"Hentikan! Kalian tidak punya wewenang menuduh aparat desa tanpa sidang resmi!\"",
                    "Mas Hendra: \"Semua bukti dokumen (" + ClueCount + " berkas otentik) sudah kami salin ke media dan kejaksaan. Warga tidak bisa lagi dibungkam!\""
                };
                DialogueManager.Instance.Begin(title, confrontationLines, () => ExposeCorruption());
            }
            else
            {
                ExposeCorruption();
            }
        }

        /// <summary>
        /// Aksi Puncak: Membongkar skandal korupsi perizinan ilegal ke publik dan aparat hukum,
        /// serta mengubah status pejabat (Pak Kades) dan mandor (Pak Tejo) sebelum ending.
        /// </summary>
        public bool ExposeCorruption()
        {
            if (CorruptionExposed)
            {
                Notifier.Show("Skandal perizinan ilegal sudah resmi dilaporkan ke publik dan penegak hukum.");
                return false;
            }

            if (ClueCount < 3)
            {
                Notifier.Show("Bukti belum cukup kuat! Kumpulkan setidaknya 3 bukti dokumen ilegal (" + ClueCount + "/3).");
                return false;
            }

            if (!HasProtestMomentum)
            {
                Notifier.Show("Dukungan warga belum terkonsolidasi! Ikuti Aksi Protes Warga di Podium Balai Desa terlebih dahulu (" + ProtestCount + "/1).");
                return false;
            }

            CorruptionExposed = true;
            OfficialStatus = OfficialInvestigationStatus.DiprosesHukum;
            ForemanStatus = ForemanInvestigationStatus.Ditahan;

            DayReportSystem.LogActivity("KONFRONTASI BERHASIL: Korupsi perizinan lahan terbongkar!");
            DayReportSystem.LogActivity("Perubahan Status: Pak Kades Surya -> " + GetStatusLabel(OfficialStatus) + " | Mandor Tejo -> " + GetStatusLabel(ForemanStatus));

            ApplyWorldStatusChanges();
            OnStatusChanged?.Invoke(OfficialStatus, ForemanStatus);

            // Dialog / Narasi pengungkapan korupsi
            ModalManager.Show(
                "SKANDAL KORUPSI TERBONGKAR!",
                "Dengan " + ClueCount + " bukti dokumen otentik dan dukungan aksi protes warga bersama Mas Hendra, "
                + "konfrontasi di Balai Desa memaksa pengakuan oknum terkait. Rekayasa izin pembukaan lahan ilegal PT Sawit Alam resmi disiarkan ke media nasional dan dilaporkan ke kejaksaan!\n\n"
                + "<b>Perubahan Status Sebelum Akhir Cerita:</b>\n"
                + "• Pejabat (Pak Kades Surya): <color=#FFAA55>" + GetStatusLabel(OfficialStatus) + "</color>\n"
                + "• Mandor (Pak Tejo): <color=#FF7777>" + GetStatusLabel(ForemanStatus) + "</color>\n\n"
                + "<size=20>Mandor proyek diamankan aparat dan pejabat desa dinonaktifkan untuk pemeriksaan hukum.</size>",
                "Tuntaskan Keadilan", null,
                choice => {
                    Notifier.Show("Misi Selesai: Konspirasi dibongkar! Pejabat diproses hukum & Mandor ditahan.");
                });

            OnCorruptionExposed?.Invoke();
            return true;
        }

        public void ApplyWorldStatusChanges()
        {
            if (!CorruptionExposed) return;

            var npcs = FindObjectsByType<NpcController>(FindObjectsSortMode.None);
            for (int i = 0; i < npcs.Length; i++)
            {
                var npc = npcs[i];
                if (npc == null) continue;

                if (npc.NpcId == "Pak Tejo" && ForemanStatus == ForemanInvestigationStatus.Ditahan)
                {
                    if (npc.gameObject.activeSelf)
                    {
                        npc.gameObject.SetActive(false);
                    }
                }
                else if (npc.NpcId == "Pak Kades" && OfficialStatus >= OfficialInvestigationStatus.Dinonaktifkan)
                {
                    npc.SetScheduleTarget(npc.HomePosition, 0.5f, "Balai Desa", "Dinonaktifkan (" + GetStatusLabel(OfficialStatus) + ")", immediate: false);
                }
            }
        }

        public static string GetStatusLabel(OfficialInvestigationStatus status)
        {
            switch (status)
            {
                case OfficialInvestigationStatus.AktifMenjabat: return "Aktif Menjabat";
                case OfficialInvestigationStatus.TertekanProtes: return "Tertekan Protes Warga";
                case OfficialInvestigationStatus.Dinonaktifkan: return "Dinonaktifkan";
                case OfficialInvestigationStatus.DiprosesHukum: return "Dinonaktifkan & Diproses Hukum";
                default: return status.ToString();
            }
        }

        public static string GetStatusLabel(ForemanInvestigationStatus status)
        {
            switch (status)
            {
                case ForemanInvestigationStatus.AktifBertugas: return "Aktif Bertugas";
                case ForemanInvestigationStatus.DiawasiWarga: return "Diawasi Warga";
                case ForemanInvestigationStatus.Diberhentikan: return "Diberhentikan";
                case ForemanInvestigationStatus.Ditahan: return "Diberhentikan & Ditahan Aparat";
                default: return status.ToString();
            }
        }

        // Simpan & Muat
        public List<string> GetSavedClues()
        {
            return new List<string>(collectedClueIds);
        }

        public void RestoreState(List<string> clues, bool exposed, int protestCount = 0, int officialStatus = 0, int foremanStatus = 0)
        {
            collectedClueIds.Clear();
            if (clues != null)
            {
                foreach (var c in clues) collectedClueIds.Add(c);
            }
            CorruptionExposed = exposed;
            ProtestCount = Mathf.Max(0, protestCount);
            OfficialStatus = (OfficialInvestigationStatus)Mathf.Clamp(officialStatus, 0, (int)OfficialInvestigationStatus.DiprosesHukum);
            ForemanStatus = (ForemanInvestigationStatus)Mathf.Clamp(foremanStatus, 0, (int)ForemanInvestigationStatus.Ditahan);
            if (CorruptionExposed)
            {
                if (OfficialStatus < OfficialInvestigationStatus.Dinonaktifkan)
                    OfficialStatus = OfficialInvestigationStatus.DiprosesHukum;
                if (ForemanStatus < ForemanInvestigationStatus.Diberhentikan)
                    ForemanStatus = ForemanInvestigationStatus.Ditahan;
                ApplyWorldStatusChanges();
            }
        }
    }
}
