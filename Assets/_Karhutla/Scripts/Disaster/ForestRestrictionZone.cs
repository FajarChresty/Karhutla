using UnityEngine;

namespace Karhutla
{
    /// <summary>
    /// Zona Larangan / Gerbang Pembatasan Akses Area Hutan Dalam (GDD Bab 4.3 & 8.3).
    /// Memperingatkan dan menahan pemain jika masuk ke zona api/hutan dalam tanpa perlindungan masker
    /// saat kebakaran aktif atau sebelum progres tertentu.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ForestRestrictionZone : MonoBehaviour
    {
        [Header("Aturan Pembatasan")]
        public string zoneName = "Zona Hutan Dalam (Titik Api)";
        public bool requireMaskDuringFire = true;
        public bool blockWithoutMask = true;
        public int minCluesToEnterDeepForest = 0;

        [Tooltip("Titik aman untuk mengembalikan pemain jika masuk tanpa izin/perlindungan.")]
        public Transform safeReturnPoint;
        public float pushBackDistance = 4f;

        private float lastWarnTime = -10f;

        private void Awake()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            CheckRestriction(other);
        }

        private void OnTriggerStay(Collider other)
        {
            CheckRestriction(other);
        }

        private void CheckRestriction(Collider other)
        {
            var player = other.GetComponent<PlayerController>();
            if (player == null) return;

            var dis = DisasterSystem.Instance;
            var surv = SurvivalSystem.Instance;
            var inv = InvestigationSystem.Instance;

            bool fireActive = dis != null && dis.FireStarted;
            bool hasMask = surv != null && surv.IsMasked;
            bool enoughClues = inv == null || inv.ClueCount >= minCluesToEnterDeepForest;

            if (!enoughClues)
            {
                DenyEntry(player, zoneName + " belum aman dijelajahi! Kumpulkan minimal " + minCluesToEnterDeepForest + " bukti penyelidikan terlebih dahulu.");
                return;
            }

            if (fireActive && requireMaskDuringFire && !hasMask)
            {
                if (blockWithoutMask)
                {
                    DenyEntry(player, "DILARANG MASUK: " + zoneName + " dipenuhi asap tebal! Gunakan Masker terlebih dahulu.");
                }
                else if (Time.unscaledTime - lastWarnTime > 5f)
                {
                    lastWarnTime = Time.unscaledTime;
                    Notifier.Show("PERINGATAN: Memasuki " + zoneName + " tanpa Masker sangat berbahaya!");
                }
            }
        }

        private void DenyEntry(PlayerController player, string message)
        {
            if (Time.unscaledTime - lastWarnTime > 2.5f)
            {
                lastWarnTime = Time.unscaledTime;
                AudioManager.Instance?.PlayFireAlert();
                Notifier.Show(message);
            }

            if (safeReturnPoint != null)
            {
                player.TeleportTo(safeReturnPoint.position);
                return;
            }

            Vector3 away = player.transform.position - transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            away.Normalize();
            player.TeleportTo(player.transform.position + away * pushBackDistance);
        }
    }
}
