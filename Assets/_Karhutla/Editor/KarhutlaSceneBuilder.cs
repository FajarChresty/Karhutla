using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Karhutla.EditorTools
{
    /// <summary>
    /// Membuat scene prototype lengkap secara otomatis (objek, material, sistem, referensi).
    ///   Menu: Karhutla > Build Prototype Scene
    /// Saat project pertama kali dibuka dan scene belum ada, script ini akan menawarkan untuk membuatnya.
    /// Semua objek dummy: Capsule, Plane, Cube, Cylinder, Sphere. Tidak butuh aset eksternal.
    /// </summary>
    [InitializeOnLoad]
    public static class KarhutlaSceneBuilder
    {
        private const string Root = "Assets/_Karhutla";
        private const string ScenePath = Root + "/Scenes/KarhutlaPrototype.unity";
        private const string MaterialFolder = Root + "/Materials";

        static KarhutlaSceneBuilder()
        {
            EditorApplication.delayCall += AutoPrompt;
        }

        private static void AutoPrompt()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(ScenePath)) return;
            if (SessionState.GetBool("Karhutla_AskedBuild", false)) return;
            SessionState.SetBool("Karhutla_AskedBuild", true);

            bool yes = EditorUtility.DisplayDialog(
                "Karhutla Prototype",
                "Scene prototype belum dibuat.\n\nBuat otomatis sekarang? (bisa juga lewat menu Karhutla > Build Prototype Scene)",
                "Buat Sekarang", "Nanti");
            if (yes) BuildScene();
        }

        [MenuItem("Karhutla/Reset Saved Relationship Data")]
        public static void ResetSavedData()
        {
            GameSaveSystem.ClearSavedData(); // juga menghapus data hubungan sosial
            EditorUtility.DisplayDialog("Karhutla", "Data simpan permainan dan hubungan sosial (PlayerPrefs) sudah dihapus.", "OK");
        }

        [MenuItem("Karhutla/Open Prototype Scene")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath))
            {
                if (EditorUtility.DisplayDialog("Karhutla", "Scene belum ada. Buat sekarang?", "Buat", "Batal")) BuildScene();
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Karhutla/Build Prototype Scene")]
        public static void BuildScene()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // Scene baru = permainan baru: data simpan lama (permainan + hubungan sosial) tidak cocok lagi dengan isi scene.
            GameSaveSystem.ClearSavedData();

            Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Karhutla/Scenes"));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Karhutla/Materials"));
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- Material ----------
            Material grass = Mat("Tanah_Rumput", new Color(0.35f, 0.58f, 0.25f));
            Material wall = Mat("Bangunan_Dinding", new Color(0.85f, 0.8f, 0.7f));
            Material roof = Mat("Bangunan_Atap", new Color(0.55f, 0.25f, 0.2f));
            Material warungWall = Mat("Warung_Dinding", new Color(0.9f, 0.75f, 0.45f));
            Material warungRoof = Mat("Warung_Atap", new Color(0.75f, 0.15f, 0.1f));
            Material wood = Mat("Kayu", new Color(0.5f, 0.33f, 0.2f));
            Material metal = Mat("Logam", new Color(0.35f, 0.35f, 0.38f));
            Material sign = Mat("Papan", new Color(0.95f, 0.9f, 0.5f));
            Material trunk = Mat("Pohon_Batang", new Color(0.4f, 0.27f, 0.15f));
            Material crown = Mat("Pohon_Daun", new Color(0.13f, 0.48f, 0.15f));
            Material burning = Mat("Pohon_Terbakar", new Color(0.95f, 0.35f, 0.05f), true);
            Material burnt = Mat("Pohon_Hangus", new Color(0.07f, 0.07f, 0.07f));
            Material flame = Mat("Api", new Color(1f, 0.7f, 0.1f), true);
            Material playerMat = Mat("Pemain", new Color(0.2f, 0.5f, 0.95f));
            Material noseMat = Mat("Pemain_Arah", Color.white);
            Material npc1Mat = Mat("NPC_Warga", new Color(0.9f, 0.4f, 0.6f));
            Material npc2Mat = Mat("NPC_Relawan", new Color(0.95f, 0.6f, 0.1f));
            Material npcPejabatMat = Mat("NPC_Pejabat", new Color(0.2f, 0.45f, 0.85f));
            Material npcMedisMat = Mat("NPC_Medis", new Color(0.2f, 0.85f, 0.7f));
            Material npcMekanikMat = Mat("NPC_Mekanik", new Color(0.55f, 0.55f, 0.6f));
            Material npcJurnalisMat = Mat("NPC_Jurnalis", new Color(0.25f, 0.7f, 0.55f));
            Material npcTetuaMat = Mat("NPC_Tetua", new Color(0.55f, 0.35f, 0.2f));
            Material npcPemudaMat = Mat("NPC_Pemuda", new Color(0.95f, 0.8f, 0.2f));
            Material npcMandorMat = Mat("NPC_Mandor", new Color(0.75f, 0.25f, 0.2f));
            Material npcNelayanMat = Mat("NPC_Nelayan", new Color(0.25f, 0.55f, 0.75f));
            Material customerMat = Mat("Pelanggan", Color.white);

            var npcMats = new System.Collections.Generic.Dictionary<string, Material>
            {
                { "warga", npc1Mat },
                { "relawan", npc2Mat },
                { "pejabat", npcPejabatMat },
                { "medis", npcMedisMat },
                { "mekanik", npcMekanikMat },
                { "jurnalis", npcJurnalisMat },
                { "tetua", npcTetuaMat },
                { "pemuda", npcPemudaMat },
                { "mandor", npcMandorMat },
                { "nelayan", npcNelayanMat }
            };

            // ---------- Cahaya ----------
            var lightGo = new GameObject("Directional Light");
            var sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, 30f, 0f);

            // ---------- Lingkungan ----------
            var env = new GameObject("Environment").transform;

            // Tanah utama desa & hutan diperbesar (240m x 250m)
            var ground = Prim(PrimitiveType.Plane, "Tanah", env, new Vector3(0f, 0f, 25f), new Vector3(24f, 1f, 25f), grass, true);
            ground.isStatic = true;

            // Hamparan tanah gambut khusus di hutan utara (warna gambut gelap alami)
            Material peatSoil = Mat("Tanah_Gambut_Utara", new Color(0.18f, 0.12f, 0.08f));
            var peatGround = Prim(PrimitiveType.Plane, "Tanah_Gambut_Utara", env, new Vector3(0f, 0.02f, 65f), new Vector3(24f, 1f, 15f), peatSoil, true);
            peatGround.isStatic = true;

            // Dinding tak terlihat di tepi peta (diperluas sesuai area baru)
            Barrier(env, "Batas_Utara", new Vector3(0f, 2f, 135f), new Vector3(245f, 4f, 1f));
            Barrier(env, "Batas_Selatan", new Vector3(0f, 2f, -85f), new Vector3(245f, 4f, 1f));
            Barrier(env, "Batas_Timur", new Vector3(115f, 2f, 25f), new Vector3(1f, 4f, 225f));
            Barrier(env, "Batas_Barat", new Vector3(-115f, 2f, 25f), new Vector3(1f, 4f, 225f));

            // Rumah-rumah & Fasilitas Desa (GDD Bab 6 & 8) — diberi jarak aman antar bangunan
            var houses = new GameObject("Rumah").transform;
            CreateHouse(houses, "Rumah Pak RT", new Vector2(-16f, 16f), new Vector3(7f, 3.2f, 6f), wall, roof,
                "Rumah Pak RT Bambang. Tempat tinggal sesepuh lingkungan warga RT 02.");
            CreateHouse(houses, "Rumah Warga", new Vector2(-32f, 14f), new Vector3(7f, 3.2f, 6f), wall, roof,
                "Rumah warga desa.");
            CreateHouse(houses, "Gudang Desa", new Vector2(8f, -20f), new Vector3(7f, 3.2f, 5.5f), wall, roof,
                "Gudang logistik dan persediaan darurat desa.");
            VillageRosterBuilder.BuildLandmarks(houses, wall, roof, wood, metal);

            // Bale-bale (tempat istirahat)
            var baleRoot = new GameObject("Bale-bale").transform;
            baleRoot.position = new Vector3(-4f, 0f, -14f);
            var bale = Prim(PrimitiveType.Cube, "Bale-bale Alas", baleRoot, new Vector3(0f, 0.3f, 0f), new Vector3(3.5f, 0.6f, 2.4f), wood, true);
            var rest = bale.AddComponent<RestSpot>();
            rest.promptText = "Tidur sampai besok";
            rest.interactRange = 2.5f;
            AddLabel(baleRoot, new Vector3(0f, 1.6f, 0f), "Bale-bale", Color.white, 0.8f);

            // ---------- Warung & Rumah Pemain (Sesuai Denah 1-14: Open-Top Cutaway agar kamera & pemain leluasa) ----------
            var warungRoot = new GameObject("Warung").transform;
            Material white = Mat("Kulkas", new Color(0.92f, 0.95f, 0.97f));
            Material stove = Mat("Kompor", new Color(0.18f, 0.18f, 0.2f));
            Material chair = Mat("Kursi", new Color(0.6f, 0.4f, 0.25f));
            Material floorTile = Mat("Lantai_Keramik", new Color(0.82f, 0.78f, 0.7f));
            Material patioMat = Mat("Lantai_Halaman", new Color(0.65f, 0.64f, 0.58f));
            Material glassMat = Mat("Kaca_Etalase", new Color(0.65f, 0.85f, 0.92f));
            Material bedMat = Mat("Kasur", new Color(0.32f, 0.52f, 0.78f));
            Material fanMat = Mat("Kipas", new Color(0.25f, 0.65f, 0.75f));
            Material tvScreenMat = Mat("Layar_TV", new Color(0.08f, 0.08f, 0.1f));

            // Lantai Utama Komplek Rumah & Warung (X: 5..23, Z: 0..17.5)
            Prim(PrimitiveType.Cube, "Lantai Komplek Rumah & Warung", warungRoot, new Vector3(14f, 0.03f, 8.75f), new Vector3(18f, 0.06f, 17.5f), floorTile, true);

            // 1. HALAMAN (Kiri Atas: X 5..12, Z 11.5..17.5)
            var halamanFloor = Prim(PrimitiveType.Cube, "1. Halaman", warungRoot, new Vector3(8.5f, 0.07f, 14.5f), new Vector3(7f, 0.06f, 6f), patioMat, true);
            var halamanInt = halamanFloor.AddComponent<SimpleInteractable>();
            halamanInt.promptText = "Periksa Halaman Warung";
            halamanInt.message = "Halaman depan rumah dan warung. Tempat terbuka untuk menyambut warga.";
            AddLabel(warungRoot, new Vector3(8.5f, 1.5f, 14.5f), "1. Halaman", new Color(0.85f, 1f, 0.75f), 0.9f);

            // Dinding Luar & Sekat Ruangan (Cutaway tinggi 2.3m agar kamera atas tetap melihat isi ruangan)
            float wh = 2.3f;
            float wy = wh * 0.5f;
            // Dinding Bawah (Z = 0)
            Prim(PrimitiveType.Cube, "Dinding Selatan", warungRoot, new Vector3(14f, wy, 0f), new Vector3(18.2f, wh, 0.25f), warungWall, true);
            // Dinding Kiri (X = 5, terbuka di Halaman Z 13..17.5)
            Prim(PrimitiveType.Cube, "Dinding Barat", warungRoot, new Vector3(5f, wy, 6.5f), new Vector3(0.25f, wh, 13f), warungWall, true);
            // Dinding Kanan (X = 23, pintu samping warung di Z 13.5..16)
            Prim(PrimitiveType.Cube, "Dinding Timur Bawah", warungRoot, new Vector3(23f, wy, 6.75f), new Vector3(0.25f, wh, 13.5f), warungWall, true);
            Prim(PrimitiveType.Cube, "Dinding Timur Atas", warungRoot, new Vector3(23f, wy, 16.75f), new Vector3(0.25f, wh, 1.5f), warungWall, true);
            // Dinding Atas (Z = 17.5, terbuka di Halaman X 5..9 & Pintu Warung X 15.5..19.5)
            Prim(PrimitiveType.Cube, "Dinding Utara Halaman", warungRoot, new Vector3(10.5f, wy, 17.5f), new Vector3(3f, wh, 0.25f), warungWall, true);
            Prim(PrimitiveType.Cube, "Dinding Utara Warung Kiri", warungRoot, new Vector3(13.75f, wy, 17.5f), new Vector3(3.5f, wh, 0.25f), warungWall, true);
            Prim(PrimitiveType.Cube, "Dinding Utara Warung Kanan", warungRoot, new Vector3(21.25f, wy, 17.5f), new Vector3(3.5f, wh, 0.25f), warungWall, true);

            // Sekat X = 12 (Pemisah Halaman/Ruang Tengah dan Ruang Warung, ada 2 pintu lebar)
            Prim(PrimitiveType.Cube, "Sekat Tengah Atas", warungRoot, new Vector3(12f, wy, 16.5f), new Vector3(0.22f, wh, 2f), warungWall, true);
            Prim(PrimitiveType.Cube, "Sekat Tengah Tengah", warungRoot, new Vector3(12f, wy, 10.75f), new Vector3(0.22f, wh, 4.5f), warungWall, true);

            // Sekat Halaman & Ruang Tengah (Z = 11.5, X 5..8.8)
            Prim(PrimitiveType.Cube, "Sekat Bawah Halaman", warungRoot, new Vector3(6.9f, wy, 11.5f), new Vector3(3.8f, wh, 0.22f), warungWall, true);

            // Sekat Bawah Ruang Warung (Z = 5.5, X 14.5..23, pintu ke Dapur/Lorong di X 12..14.5)
            Prim(PrimitiveType.Cube, "Sekat Warung Selatan", warungRoot, new Vector3(18.75f, wy, 5.5f), new Vector3(8.5f, wh, 0.22f), warungWall, true);

            // 2. RUANG WARUNG (Kanan Atas & Tengah: X 12..23, Z 5.5..17.5)
            AddLabel(warungRoot, new Vector3(17.5f, 3.1f, 17.5f), "2. RUANG WARUNG", new Color(1f, 0.9f, 0.4f), 1.4f);

            // 6. Meja dan Etalase Makanan (Bentuk L di tengah-bawah Warung)
            var etalaseV = Prim(PrimitiveType.Cube, "6. Etalase Makanan (Vertikal)", warungRoot, new Vector3(17.0f, 0.55f, 8.8f), new Vector3(0.8f, 1.1f, 3.0f), wood, true);
            Prim(PrimitiveType.Cube, "Kaca Etalase V", warungRoot, new Vector3(17.0f, 1.3f, 8.8f), new Vector3(0.7f, 0.45f, 2.8f), glassMat, false);
            var etalaseIntV = etalaseV.AddComponent<WarungInteractable>();
            etalaseIntV.mode = WarungInteractable.Mode.Counter;
            etalaseIntV.interactRange = 3.2f;

            var etalaseH = Prim(PrimitiveType.Cube, "6. Meja Etalase Makanan (Horizontal)", warungRoot, new Vector3(15.6f, 0.55f, 10.0f), new Vector3(2.4f, 1.1f, 0.8f), wood, true);
            Prim(PrimitiveType.Cube, "Kaca Etalase H", warungRoot, new Vector3(15.6f, 1.3f, 10.0f), new Vector3(2.2f, 0.45f, 0.7f), glassMat, false);
            var etalaseIntH = etalaseH.AddComponent<WarungInteractable>();
            etalaseIntH.mode = WarungInteractable.Mode.Counter;
            etalaseIntH.interactRange = 3.2f;
            AddLabel(warungRoot, new Vector3(16.2f, 2.0f, 10.0f), "6. Meja & Etalase Makanan", Color.white, 0.55f);

            var signPost = Prim(PrimitiveType.Cube, "Papan Warung", warungRoot, new Vector3(13.6f, 0.8f, 10.0f), new Vector3(0.8f, 1.4f, 0.25f), sign, true);
            var signInt = signPost.AddComponent<WarungInteractable>();
            signInt.mode = WarungInteractable.Mode.Sign;
            signInt.interactRange = 2.4f;
            AddLabel(warungRoot, new Vector3(13.6f, 2.0f, 10.0f), "Buka/Tutup Warung", Color.white, 0.55f);

            // 5. Meja dan Bangku Warung (6 set meja + bangku sesuai tata letak denah)
            var tablesRoot = new GameObject("5. Meja dan Bangku Warung").transform;
            tablesRoot.SetParent(warungRoot, false);
            Vector3[] tablePositions = {
                new Vector3(14.2f, 0.45f, 15.6f),
                new Vector3(20.0f, 0.45f, 15.6f),
                new Vector3(14.2f, 0.45f, 12.8f),
                new Vector3(20.0f, 0.45f, 12.6f),
                new Vector3(20.0f, 0.45f, 9.6f),
                new Vector3(19.8f, 0.45f, 7.3f)
            };
            bool[] tableHorizontal = { false, false, true, false, false, true };
            for (int i = 0; i < tablePositions.Length; i++)
            {
                Vector3 tp = tablePositions[i];
                bool horiz = tableHorizontal[i];
                Vector3 tSize = horiz ? new Vector3(1.8f, 0.75f, 0.85f) : new Vector3(0.85f, 0.75f, 1.8f);
                var table = Prim(PrimitiveType.Cube, "5. Meja Warung " + (i + 1), tablesRoot, tp, tSize, wood, true);

                // Bangku di kedua sisi meja
                if (horiz)
                {
                    Prim(PrimitiveType.Cube, "Bangku " + (i + 1) + "A", tablesRoot, tp + new Vector3(0f, -0.2f, 0.75f), new Vector3(1.6f, 0.4f, 0.35f), chair, false);
                    Prim(PrimitiveType.Cube, "Bangku " + (i + 1) + "B", tablesRoot, tp + new Vector3(0f, -0.2f, -0.75f), new Vector3(1.6f, 0.4f, 0.35f), chair, false);
                }
                else
                {
                    Prim(PrimitiveType.Cube, "Bangku " + (i + 1) + "A", tablesRoot, tp + new Vector3(-0.75f, -0.2f, 0f), new Vector3(0.35f, 0.4f, 1.6f), chair, false);
                    Prim(PrimitiveType.Cube, "Bangku " + (i + 1) + "B", tablesRoot, tp + new Vector3(0.75f, -0.2f, 0f), new Vector3(0.35f, 0.4f, 1.6f), chair, false);
                }

                var seat = new GameObject("Titik Duduk " + (i + 1)).transform;
                seat.SetParent(tablesRoot, false);
                seat.position = horiz ? new Vector3(tp.x, 0f, tp.z - 0.8f) : new Vector3(tp.x - 0.8f, 0f, tp.z);

                var ct = table.AddComponent<CustomerTable>();
                ct.tableNumber = i + 1;
                ct.seatPoint = seat;
                ct.interactRange = 2.4f;
                AddLabel(tablesRoot, new Vector3(tp.x, 1.35f, tp.z), "Meja " + (i + 1), Color.white, 0.48f);
            }

            // 7. Kipas Angin (3 titik sesuai lingkaran pada denah)
            Vector3[] fanPositions = {
                new Vector3(12.25f, 0f, 14.3f),
                new Vector3(22.55f, 0f, 12.6f),
                new Vector3(17.1f, 0f, 6.2f)
            };
            for (int i = 0; i < fanPositions.Length; i++)
            {
                var fp = fanPositions[i];
                var fanBase = Prim(PrimitiveType.Cylinder, "7. Kipas Angin " + (i + 1), warungRoot, fp + new Vector3(0f, 0.7f, 0f), new Vector3(0.45f, 0.7f, 0.45f), metal, true);
                var blades = Prim(PrimitiveType.Cube, "Baling Kipas " + (i + 1), fanBase.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.75f, 0.12f, 0.12f), fanMat, false);
                var fanInt = fanBase.AddComponent<WarungPropInteractable>();
                fanInt.kind = WarungPropKind.KipasAngin;
                fanInt.fanBlades = blades.transform;
                fanInt.interactRange = 2.2f;
                AddLabel(warungRoot, fp + new Vector3(0f, 1.85f, 0f), "7. Kipas", Color.cyan, 0.45f);
            }

            // 10. Lemari Makanan (Alat-alat makan taruh di sini) - Kanan Bawah Warung
            var lemariMakanan = Prim(PrimitiveType.Cube, "10. Lemari Makanan", warungRoot, new Vector3(19.8f, 0.9f, 6.0f), new Vector3(2.0f, 1.8f, 0.8f), wood, true);
            var lemariMakananInt = lemariMakanan.AddComponent<StorageInteractable>();
            lemariMakananInt.kind = StorageKind.Gudang;
            lemariMakananInt.interactRange = 2.4f;
            AddLabel(warungRoot, new Vector3(19.8f, 2.2f, 6.0f), "10. Lemari Makanan", Color.white, 0.55f);

            // 9. Kulkas - Dinding Kanan Warung di bawah Lemari Makanan
            var kulkas = Prim(PrimitiveType.Cube, "9. Kulkas", warungRoot, new Vector3(22.2f, 1.05f, 6.2f), new Vector3(0.95f, 2.1f, 0.95f), white, true);
            var kulkasInt = kulkas.AddComponent<StorageInteractable>();
            kulkasInt.kind = StorageKind.Kulkas;
            kulkasInt.interactRange = 2.4f;
            AddLabel(warungRoot, new Vector3(22.2f, 2.45f, 6.2f), "9. Kulkas", Color.white, 0.55f);

            // 8. Dapur (Kanan Bawah Komplek: X 20.5..23, Z 0..5.5)
            var kompor = Prim(PrimitiveType.Cube, "8. Dapur Kompor", warungRoot, new Vector3(22.2f, 0.55f, 2.0f), new Vector3(1.1f, 1.0f, 2.2f), stove, true);
            var kitchen = kompor.AddComponent<KitchenStation>();
            kitchen.interactRange = 2.6f;
            var mejaDapur = Prim(PrimitiveType.Cube, "8. Meja Persiapan Dapur", warungRoot, new Vector3(22.2f, 0.5f, 4.0f), new Vector3(1.0f, 0.9f, 1.4f), wood, true);
            var mejaDapurInt = mejaDapur.AddComponent<SimpleInteractable>();
            mejaDapurInt.promptText = "Periksa Meja Dapur";
            mejaDapurInt.message = "Meja persiapan bumbu dan bahan masakan di area dapur.";
            AddLabel(warungRoot, new Vector3(22.0f, 1.9f, 2.5f), "8. Dapur", new Color(1f, 0.8f, 0.5f), 0.65f);

            // 3 & 4 di Kiri Tengah (di bawah Halaman)
            // 3. Kamar Tidur 1 (X 5..8.5, Z 7.5..11.5)
            Prim(PrimitiveType.Cube, "Sekat Kanan Kamar 1", warungRoot, new Vector3(8.5f, wy, 8.5f), new Vector3(0.22f, wh, 2.0f), warungWall, true);
            Prim(PrimitiveType.Cube, "Sekat Bawah Kamar 1", warungRoot, new Vector3(6.75f, wy, 7.5f), new Vector3(3.5f, wh, 0.22f), warungWall, true);
            var kasur1 = Prim(PrimitiveType.Cube, "3. Kamar Tidur 1 (Kasur)", warungRoot, new Vector3(6.2f, 0.35f, 9.5f), new Vector3(1.5f, 0.6f, 2.2f), bedMat, true);
            var rest1 = kasur1.AddComponent<RestSpot>();
            rest1.promptText = "Tidur di Kamar 1 (sampai besok)";
            rest1.interactRange = 2.4f;
            AddLabel(warungRoot, new Vector3(6.3f, 1.4f, 9.5f), "3. Kamar Tidur 1", Color.white, 0.52f);

            // 4. Toilet 1 (X 5..8.5, Z 5.5..7.5)
            Prim(PrimitiveType.Cube, "Sekat Bawah Toilet 1", warungRoot, new Vector3(6.75f, wy, 5.5f), new Vector3(3.5f, wh, 0.22f), warungWall, true);
            var toilet1 = Prim(PrimitiveType.Cube, "4. Toilet 1", warungRoot, new Vector3(6.0f, 0.4f, 6.5f), new Vector3(0.8f, 0.7f, 0.8f), white, true);
            var toilet1Int = toilet1.AddComponent<WarungPropInteractable>();
            toilet1Int.kind = WarungPropKind.Toilet;
            toilet1Int.interactRange = 2.2f;
            AddLabel(warungRoot, new Vector3(6.3f, 1.4f, 6.5f), "4. Toilet", Color.white, 0.5f);

            // Ruang Tengah / Santai (antara Kamar 1 & Warung: X 8.5..12, Z 5.5..11.5)
            var mejaSantai = Prim(PrimitiveType.Cube, "Meja Ruang Santai", warungRoot, new Vector3(10.2f, 0.4f, 8.5f), new Vector3(1.2f, 0.7f, 1.2f), wood, true);
            var mejaSantaiInt = mejaSantai.AddComponent<SimpleInteractable>();
            mejaSantaiInt.promptText = "Periksa Ruang Santai";
            mejaSantaiInt.message = "Ruang duduk tengah untuk beristirahat sejenak sebelum melayani pelanggan.";

            // Bagian Bawah Denah (Kiri ke Kanan: Living Room, Kamar Tidur 2, Kamar Tidur 3, Toilet 2)
            // 14. Dispenser (di bawah Toilet 1)
            var dispenser = Prim(PrimitiveType.Cube, "14. Dispenser", warungRoot, new Vector3(5.65f, 0.65f, 4.85f), new Vector3(0.6f, 1.25f, 0.6f), white, true);
            var dispenserInt = dispenser.AddComponent<WarungPropInteractable>();
            dispenserInt.kind = WarungPropKind.Dispenser;
            dispenserInt.interactRange = 2.2f;
            AddLabel(warungRoot, new Vector3(5.65f, 1.65f, 4.85f), "14. Dispenser", Color.cyan, 0.48f);

            // 13. Lemari Piagam (Dinding Kiri Bawah)
            var lemariPiagam = Prim(PrimitiveType.Cube, "13. Lemari Piagam", warungRoot, new Vector3(5.55f, 1.0f, 2.6f), new Vector3(0.65f, 1.9f, 1.8f), wood, true);
            var piagamInt = lemariPiagam.AddComponent<SimpleInteractable>();
            piagamInt.promptText = "Lihat Lemari Piagam";
            piagamInt.message = "Lemari piagam dan penghargaan kebersihan warung keluarga selama bertahun-tahun.";
            AddLabel(warungRoot, new Vector3(5.55f, 2.25f, 2.6f), "13. Lemari Piagam", new Color(1f, 0.85f, 0.4f), 0.48f);

            // 12. Meja TV (Dinding Bawah)
            var mejaTV = Prim(PrimitiveType.Cube, "12. Meja TV", warungRoot, new Vector3(8.2f, 0.42f, 0.7f), new Vector3(1.5f, 0.75f, 0.7f), wood, true);
            var tvScreen = Prim(PrimitiveType.Cube, "Layar TV", mejaTV.transform, new Vector3(0f, 0.75f, 0f), new Vector3(1.1f, 0.65f, 0.12f), tvScreenMat, false);
            var tvInt = mejaTV.AddComponent<WarungPropInteractable>();
            tvInt.kind = WarungPropKind.MejaTV;
            tvInt.tvScreenRenderer = tvScreen.GetComponent<Renderer>();
            tvInt.interactRange = 2.3f;
            AddLabel(warungRoot, new Vector3(8.2f, 1.7f, 0.7f), "12. Meja TV", Color.white, 0.48f);

            // 11. Meja Kecil (Speaker & Foto-foto, mengapit Meja TV)
            var mejaKecilKiri = Prim(PrimitiveType.Cube, "11. Meja Kecil (Speaker & Foto) Kiri", warungRoot, new Vector3(6.6f, 0.38f, 0.7f), new Vector3(0.8f, 0.7f, 0.7f), wood, true);
            Prim(PrimitiveType.Cube, "Speaker Kiri", mejaKecilKiri.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.35f, 0.4f, 0.35f), stove, false);
            var mkKiriInt = mejaKecilKiri.AddComponent<WarungPropInteractable>();
            mkKiriInt.kind = WarungPropKind.SpeakerFoto;
            mkKiriInt.interactRange = 2.2f;

            var mejaKecilKanan = Prim(PrimitiveType.Cube, "11. Meja Kecil (Speaker & Foto) Kanan", warungRoot, new Vector3(9.8f, 0.38f, 0.7f), new Vector3(0.8f, 0.7f, 0.7f), wood, true);
            Prim(PrimitiveType.Cube, "Bingkai Foto", mejaKecilKanan.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.35f, 0.35f, 0.1f), sign, false);
            var mkKananInt = mejaKecilKanan.AddComponent<WarungPropInteractable>();
            mkKananInt.kind = WarungPropKind.SpeakerFoto;
            mkKananInt.interactRange = 2.2f;
            AddLabel(warungRoot, new Vector3(9.8f, 1.35f, 0.7f), "11. Speaker & Foto", Color.white, 0.45f);

            // 3. Kamar Tidur 2 (Bawah Tengah Kiri: X 11.5..14.75, Z 0..4.0)
            Prim(PrimitiveType.Cube, "Sekat Kiri Kamar 2", warungRoot, new Vector3(11.5f, wy, 2.0f), new Vector3(0.22f, wh, 4.0f), warungWall, true);
            Prim(PrimitiveType.Cube, "Sekat Atas Kamar 2", warungRoot, new Vector3(13.8f, wy, 4.0f), new Vector3(1.9f, wh, 0.22f), warungWall, true);
            Prim(PrimitiveType.Cube, "Sekat Kanan Kamar 2", warungRoot, new Vector3(14.75f, wy, 2.0f), new Vector3(0.22f, wh, 4.0f), warungWall, true);
            var kasur2 = Prim(PrimitiveType.Cube, "3. Kamar Tidur 2 (Kasur)", warungRoot, new Vector3(13.2f, 0.35f, 1.4f), new Vector3(1.8f, 0.6f, 1.6f), bedMat, true);
            var rest2 = kasur2.AddComponent<RestSpot>();
            rest2.promptText = "Tidur di Kamar 2 (sampai besok)";
            rest2.interactRange = 2.4f;
            AddLabel(warungRoot, new Vector3(13.2f, 1.4f, 1.4f), "3. Kamar Tidur 2", Color.white, 0.5f);

            // 3. Kamar Tidur 3 (Bawah Tengah Kanan: X 14.75..18.0, Z 0..4.0)
            Prim(PrimitiveType.Cube, "Sekat Atas Kamar 3", warungRoot, new Vector3(15.7f, wy, 4.0f), new Vector3(1.9f, wh, 0.22f), warungWall, true);
            Prim(PrimitiveType.Cube, "Sekat Kanan Kamar 3", warungRoot, new Vector3(18.0f, wy, 2.0f), new Vector3(0.22f, wh, 4.0f), warungWall, true);
            var kasur3 = Prim(PrimitiveType.Cube, "3. Kamar Tidur 3 (Kasur)", warungRoot, new Vector3(16.4f, 0.35f, 1.4f), new Vector3(1.8f, 0.6f, 1.6f), bedMat, true);
            var rest3 = kasur3.AddComponent<RestSpot>();
            rest3.promptText = "Tidur di Kamar 3 (sampai besok)";
            rest3.interactRange = 2.4f;
            AddLabel(warungRoot, new Vector3(16.4f, 1.4f, 1.4f), "3. Kamar Tidur 3", Color.white, 0.5f);

            // 4. Toilet 2 (Bawah Kanan Tengah: X 18.0..20.2, Z 0..4.0, pintu menghadap kanan ke Dapur/Lorong)
            Prim(PrimitiveType.Cube, "Sekat Atas Toilet 2", warungRoot, new Vector3(19.1f, wy, 4.0f), new Vector3(2.2f, wh, 0.22f), warungWall, true);
            Prim(PrimitiveType.Cube, "Sekat Kanan Toilet 2", warungRoot, new Vector3(20.2f, wy, 1.1f), new Vector3(0.22f, wh, 2.2f), warungWall, true);
            var toilet2 = Prim(PrimitiveType.Cube, "4. Toilet 2", warungRoot, new Vector3(18.9f, 0.4f, 1.2f), new Vector3(0.8f, 0.7f, 0.8f), white, true);
            var toilet2Int = toilet2.AddComponent<WarungPropInteractable>();
            toilet2Int.kind = WarungPropKind.Toilet;
            toilet2Int.interactRange = 2.2f;
            AddLabel(warungRoot, new Vector3(18.9f, 1.4f, 1.2f), "4. Toilet", Color.white, 0.5f);

            var spawnPoint = new GameObject("TitikMunculPelanggan").transform;
            spawnPoint.SetParent(warungRoot, false);
            spawnPoint.position = new Vector3(24.5f, 0f, 14.8f);

            // ---------- Pasar (belanja bahan, memakai sesi waktu) ----------
            var pasarRoot = new GameObject("Pasar").transform;
            var pasarBase = Prim(PrimitiveType.Cube, "Lapak Pasar", pasarRoot, new Vector3(-34f, 0.6f, -4f), new Vector3(4f, 1.2f, 2f), wood, true);
            pasarBase.AddComponent<MarketStall>().interactRange = 2.6f;
            Prim(PrimitiveType.Cube, "Atap Pasar", pasarRoot, new Vector3(-34f, 3f, -4f), new Vector3(5f, 0.25f, 3.2f), warungRoof, false);
            AddLabel(pasarRoot, new Vector3(-34f, 3.9f, -4f), "PASAR", new Color(1f, 0.9f, 0.4f), 1.2f);

            // ---------- Pohon (Cylinder + Sphere) — bebas tabrakan dengan bangunan & antar pohon ----------
            var forest = new GameObject("Hutan").transform;
            var rng = new System.Random(1234);
            var blockedZones = new System.Collections.Generic.List<Rect>
            {
                // Komplek Warung & Rumah Pemain (X: 5..23, Z: 0..17.5) + margin 4.5m
                RectFromCenter(14f, 8.75f, 18f, 17.5f, 4.5f),
                // Rumah & Fasilitas Desa + margin 4.5m
                RectFromCenter(-16f, 16f, 7f, 6f, 4.5f),       // Rumah Pak RT
                RectFromCenter(-32f, 14f, 7f, 6f, 4.5f),       // Rumah Warga
                RectFromCenter(8f, -20f, 7f, 5.5f, 4.5f),      // Gudang Desa
                RectFromCenter(-4f, -14f, 3.5f, 2.4f, 4f),     // Bale-bale
                RectFromCenter(-34f, -4f, 5f, 3.2f, 4.5f),     // Pasar
                RectFromCenter(0f, 28f, 11f, 8f, 5f),          // Balai Desa
                RectFromCenter(-26f, 26f, 8f, 6.5f, 4.5f),     // Puskesmas Pembantu
                RectFromCenter(28f, -14f, 8f, 6f, 4.5f),       // Bengkel Kang Dedi
                RectFromCenter(-24f, -16f, 8f, 6f, 4.5f),      // Toko Bu Linda
                RectFromCenter(26f, 28f, 8f, 6f, 4.5f),        // Posko Relawan Pemadam
                RectFromCenter(-44f, -16f, 7f, 5.5f, 4.5f),    // Pondok Ladang Gambut
                RectFromCenter(38f, 10f, 7f, 5f, 4.5f),        // Dermaga Kanal Rawa
                RectFromCenter(-36f, 38f, 7f, 5.5f, 4.5f),     // Pondok Adat Gambut
                RectFromCenter(-14f, 4f, 5f, 4f, 4.5f)         // Pojok Baca Siti
            };
            var placedTrees = new System.Collections.Generic.List<Vector2>();

            int placed = 0;
            int attempts = 0;
            while (placed < 160 && attempts < 2000)
            {
                attempts++;
                float x = Rnd(rng, -65f, 65f);
                float z = Rnd(rng, 18f, 95f);
                if (!IsTreeSpotClear(x, z, blockedZones, placedTrees, 3.2f)) continue;
                placedTrees.Add(new Vector2(x, z));
                CreateTree(forest, placed, new Vector3(x, 0f, z), trunk, crown, Rnd(rng, 0.8f, 1.3f));
                placed++;
            }
            int extra = 0;
            attempts = 0;
            while (extra < 35 && attempts < 1000)
            {
                attempts++;
                float x = Rnd(rng, -56f, 56f);
                float z = Rnd(rng, -56f, 16f);
                bool inVillageCenter = x > -22f && x < 28f && z > -18f && z < 18f;
                if (inVillageCenter) continue;
                if (!IsTreeSpotClear(x, z, blockedZones, placedTrees, 3.2f)) continue;
                placedTrees.Add(new Vector2(x, z));
                CreateTree(forest, placed + extra, new Vector3(x, 0f, z), trunk, crown, Rnd(rng, 0.8f, 1.3f));
                extra++;
            }

            // ---------- Item di dunia (Ditata rapi di atas rak/meja/lokasi logistik logis) ----------
            var pickups = new GameObject("Item").transform;
            // Di Warung & Dapur (sesuai koordinat denah baru)
            CreatePickup(pickups, ItemDatabase.Nasi, new Vector3(15.6f, 1.25f, 10.0f));
            CreatePickup(pickups, ItemDatabase.Air, new Vector3(17.0f, 1.25f, 8.8f));
            CreatePickup(pickups, ItemDatabase.Beras, new Vector3(19.8f, 1.95f, 6.0f));
            CreatePickup(pickups, ItemDatabase.Kopi, new Vector3(14.2f, 0.95f, 12.8f));
            CreatePickup(pickups, ItemDatabase.BubukKopi, new Vector3(22.2f, 1.1f, 4.0f));

            // Di Lapak Pasar Desa
            CreatePickup(pickups, ItemDatabase.Sayur, new Vector3(-31.2f, 1.25f, -2f));
            CreatePickup(pickups, ItemDatabase.Telur, new Vector3(-30.6f, 1.25f, -2f));
            CreatePickup(pickups, ItemDatabase.Pisang, new Vector3(-30.0f, 1.25f, -2f));
            CreatePickup(pickups, ItemDatabase.Mie, new Vector3(-29.4f, 1.25f, -2f));
            CreatePickup(pickups, ItemDatabase.Teh, new Vector3(-28.8f, 1.25f, -2f));

            // Di Posko & Fasilitas Logistik
            CreatePickup(pickups, ItemDatabase.Masker, new Vector3(24f, 1.0f, 24f));
            CreatePickup(pickups, ItemDatabase.Masker, new Vector3(-24f, 1.0f, 21.2f));
            CreatePickup(pickups, ItemDatabase.Air, new Vector3(33.2f, 0.8f, 8.5f));
            CreatePickup(pickups, ItemDatabase.Air, new Vector3(1.5f, 0.8f, 22.8f));
            CreatePickup(pickups, ItemDatabase.Nasi, new Vector3(-6f, 0.7f, -10f));

            // ---------- Titik Investigasi & Sekat Bakar (Sesi 4) ----------
            var storyObjects = new GameObject("Story_Objects").transform;

            // 1. Titik Investigasi Berkas Balai Desa (di teras depan Balai Desa, tidak menempel dinding)
            var clueBalai = Prim(PrimitiveType.Cube, "Meja Arsip Izin Konsesi", storyObjects, new Vector3(0f, 0.5f, 22.8f), new Vector3(1.6f, 0.9f, 0.9f), wood, true);
            var clueSpotBalai = clueBalai.AddComponent<InvestigationClueSpot>();
            clueSpotBalai.clueId = InvestigationSystem.ClueKonsesi;
            clueSpotBalai.interactRange = 2.4f;
            AddLabel(storyObjects, new Vector3(0f, 1.4f, 22.8f), "Arsip Perizinan", Color.yellow, 0.6f);

            // 2. Titik Investigasi Peta di Pondok Ladang Gambut
            var cluePondok = Prim(PrimitiveType.Cube, "Meja Peta Ladang Gambut", storyObjects, new Vector3(-42f, 0.5f, -12f), new Vector3(1.4f, 0.8f, 0.8f), wood, true);
            var clueSpotPondok = cluePondok.AddComponent<InvestigationClueSpot>();
            clueSpotPondok.clueId = InvestigationSystem.CluePetaBakar;
            clueSpotPondok.interactRange = 2.4f;
            AddLabel(storyObjects, new Vector3(-42f, 1.3f, -12f), "Peta Titik Api", Color.yellow, 0.6f);

            // 3. Titik Sekat Bakar Perbatasan Utara (3 Sektor)
            var firebreaks = new GameObject("Sekat_Bakar_Utara").transform;
            firebreaks.SetParent(storyObjects, false);

            CreateFirebreakZone(firebreaks, "Sektor Barat", new Vector3(-24f, 0.05f, 32f), wood);
            CreateFirebreakZone(firebreaks, "Sektor Tengah", new Vector3(0f, 0.05f, 34f), wood);
            CreateFirebreakZone(firebreaks, "Sektor Timur", new Vector3(24f, 0.05f, 32f), wood);

            // ---------- Bahaya Lingkungan Tambahan (GDD Bab 8.4) ----------
            var hazardsRoot = new GameObject("Bahaya_Lingkungan").transform;

            // 1. Zona Tanah Gambut Ambles / Labil
            CreateUnstableGroundZone(hazardsRoot, "Tanah Gambut Labil Utara", new Vector3(8f, 0f, 38f), 4.5f);
            CreateUnstableGroundZone(hazardsRoot, "Tanah Gambut Labil Barat", new Vector3(-35f, 0f, -6f), 4.2f);
            CreateUnstableGroundZone(hazardsRoot, "Tanah Gambut Labil Timur", new Vector3(30f, 0f, 18f), 4.0f);

            // 2. Sumber Air Warga (Sumur Gali Desa & Sumber Air Rawa)
            CreateWaterSource(hazardsRoot, "Sumur Gali Balai Desa", new Vector3(-6f, 0f, 8f));
            CreateWaterSource(hazardsRoot, "Sumber Air Kanal Gambut", new Vector3(36f, 0f, 14f));

            // 3. Podium Aksi Protes Warga di Balai Desa (GDD Bab 4.3 & 7.6)
            var protestGo = Prim(PrimitiveType.Cube, "Podium Aksi Protes", storyObjects, new Vector3(3.5f, 0.55f, 20f), new Vector3(1.2f, 1.1f, 0.8f), sign, true);
            var protestSpot = protestGo.AddComponent<ProtestEventSpot>();
            protestSpot.interactRange = 2.6f;
            AddLabel(storyObjects, new Vector3(3.5f, 1.6f, 20f), "Aksi Protes Warga", new Color(1f, 0.65f, 0.2f), 0.65f);

            // 4. Zona Larangan Hutan Dalam / Titik Api (GDD Bab 4.3 & 8.3)
            var forestGate = new GameObject("Zona_Larangan_Hutan_Dalam");
            forestGate.transform.SetParent(hazardsRoot, false);
            forestGate.transform.position = new Vector3(0f, 1.5f, 44f);
            var gateCol = forestGate.AddComponent<BoxCollider>();
            gateCol.isTrigger = true;
            gateCol.size = new Vector3(80f, 5f, 10f);
            var gateZone = forestGate.AddComponent<ForestRestrictionZone>();
            gateZone.zoneName = "Zona Hutan Dalam (Titik Api)";
            gateZone.pushBackDistance = 4f;
            AddLabel(forestGate.transform, new Vector3(0f, 2.2f, -4f), "Batas Hutan Dalam (Waspada Karhutla)", new Color(1f, 0.35f, 0.2f), 0.8f);

            // ---------- NPC Roster (15 Karakter Bernama & Jadwal - GDD Bab 6 & 8) ----------
            var npcs = new GameObject("NPC").transform;
            VillageRosterBuilder.BuildRoster(npcs, npcMats);

            // ---------- Pemain & kamera ----------
            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.tag = "Player";
            player.transform.position = new Vector3(8.5f, 1f, 14.5f);
            player.GetComponent<Renderer>().sharedMaterial = playerMat;
            Object.DestroyImmediate(player.GetComponent<CapsuleCollider>());
            var cc = player.AddComponent<CharacterController>();
            cc.height = 2f;
            cc.radius = 0.5f;
            cc.center = Vector3.zero;
            cc.stepOffset = 0.3f;
            cc.skinWidth = 0.05f;
            var playerController = player.AddComponent<PlayerController>();
            player.AddComponent<Interactor>();

            // Pasang Prefab Karakter 2D & Animator bila tersedia
            var charPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Karhutla/Prefabs/character.prefab");
            var animController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Player/Player.controller");
            if (charPrefab != null)
            {
                var visualGo = new GameObject("CharacterVisual");
                visualGo.transform.SetParent(player.transform, false);
                visualGo.transform.localPosition = new Vector3(0f, -1.02f, 0f);
                visualGo.transform.localRotation = Quaternion.identity;

                var charInstance = (GameObject)PrefabUtility.InstantiatePrefab(charPrefab, visualGo.transform);
                charInstance.name = "character"; // Wajib "character" karena track animasi memiliki jalur "character/Front", dsb.
                charInstance.transform.localPosition = new Vector3(0f, 0f, -0.52916f); // Kompensasi offset Z rig Alvin (+0.52916) agar tepat di titik tengah (0,0)
                charInstance.transform.localRotation = Quaternion.identity;

                // Sembunyikan kapsul dummy jika karakter 2D aktif
                var mr = player.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;

                // Blob shadow lembut kontak di bawah kaki pemain
                var sGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                sGo.name = "BlobShadow";
                sGo.transform.SetParent(player.transform, false);
                sGo.transform.localPosition = new Vector3(0f, -0.992f, 0f);
                sGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                sGo.transform.localScale = new Vector3(0.95f, 0.65f, 1f);
                var col = sGo.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
                var ren = sGo.GetComponent<Renderer>();
                if (ren != null)
                {
                    ren.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    ren.receiveShadows = false;
                    Shader shadowShader = null;
                    if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
                    {
                        shadowShader = Shader.Find("Universal Render Pipeline/Unlit");
                    }
                    if (shadowShader == null)
                    {
                        shadowShader = Shader.Find("Sprites/Default");
                    }
                    if (shadowShader == null)
                    {
                        shadowShader = Shader.Find("Unlit/Transparent");
                    }

                    if (shadowShader != null)
                    {
                        var shadowMat = new Material(shadowShader);
                        shadowMat.mainTexture = PlayerAnimator.GetOrCreateShadowTexture();
                        shadowMat.color = Color.white;
                        if (shadowMat.HasProperty("_BaseColor")) shadowMat.SetColor("_BaseColor", Color.white);
                        if (shadowMat.HasProperty("_Cull")) shadowMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                        ren.sharedMaterial = shadowMat;
                    }
                }

                var anim = visualGo.AddComponent<Animator>();
                if (animController != null) anim.runtimeAnimatorController = animController;

                var pAnim = player.AddComponent<PlayerAnimator>();
                pAnim.visual = visualGo.transform;
                pAnim.controller = playerController;
            }
            else
            {
                Prim(PrimitiveType.Cube, "Penunjuk Arah", player.transform, new Vector3(0f, 0.5f, 0.55f), new Vector3(0.4f, 0.25f, 0.4f), noseMat, false);
            }

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.5f, 0.75f, 1f);
            cam.fieldOfView = 55f;
            cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            var follow = camGo.AddComponent<CameraFollow>();
            follow.target = player.transform;
            camGo.transform.position = player.transform.position + follow.InitialOffset;
            camGo.transform.rotation = Quaternion.LookRotation(-follow.InitialOffset.normalized, Vector3.up);
            playerController.cameraTransform = camGo.transform;

            // ---------- Sistem (satu GameObject per sistem) ----------
            var systems = new GameObject("_Systems").transform;

            var timeGo = Child(systems, "TimeManager");
            timeGo.AddComponent<TimeManager>();
            var dayNight = timeGo.AddComponent<DayNightCycle>();
            dayNight.sun = sun;
            dayNight.targetCamera = cam;

            Child(systems, "Inventory").AddComponent<Inventory>();
            Child(systems, "AudioManager").AddComponent<AudioManager>();
            var survival = Child(systems, "SurvivalSystem").AddComponent<SurvivalSystem>();
            survival.hungerPerHour = 2.5f;
            survival.thirstPerHour = 3.75f;
            survival.fatiguePerHour = 2.0f;
            survival.sprintFatiguePerSecond = 0.35f;
            survival.smokeFollowRate = 0.045f;
            survival.smokeDamageMax = 0.25f;

            var disasterGo = Child(systems, "DisasterSystem");
            disasterGo.AddComponent<DisasterTimeline>();
            var disaster = disasterGo.AddComponent<DisasterSystem>();
            disaster.fireOrigin = new Vector3(0f, 0f, 48f);
            disaster.maxRadius = 36f;
            disaster.burningMaterial = burning;
            disaster.burntMaterial = burnt;
            disaster.flameMaterial = flame;
            disasterGo.AddComponent<DisasterVisualEffects>();

            // Warung dan sistem pendukungnya (Tahap 2 & Sesi 3)
            var warung = Child(systems, "WarungSystem").AddComponent<WarungSystem>();
            warung.spawnPoint = spawnPoint;
            warung.customerMaterial = customerMat;
            warung.orderPatience = 40f;
            warung.foodPatience = 70f;
            warung.sessionDurationSeconds = 120f;
            warung.baseSpawnInterval = 12f;
            warung.eatSeconds = 5f;
            warung.worstServedSatisfaction = 45f;
            warung.demandInfluence = 0.35f;
            Child(systems, "WarungStorage (Gudang + Kulkas)").AddComponent<WarungStorage>();
            Child(systems, "FoodExpirySystem").AddComponent<FoodExpirySystem>();
            Child(systems, "DayReportSystem").AddComponent<DayReportSystem>();
            Child(systems, "ModalManager").AddComponent<ModalManager>();
            Child(systems, "StorageManager").AddComponent<StorageManager>();
            Child(systems, "ShopManager").AddComponent<ShopManager>();
            Child(systems, "BarterManager").AddComponent<BarterManager>();
            Child(systems, "RelationshipSystem").AddComponent<RelationshipSystem>();
            Child(systems, "SocialActivityManager").AddComponent<SocialActivityManager>();
            Child(systems, "CommunityEventManager").AddComponent<CommunityEventManager>();
            Child(systems, "GiftManager").AddComponent<GiftManager>();
            Child(systems, "GameSaveSystem").AddComponent<GameSaveSystem>();
            Child(systems, "TimeSkipSystem").AddComponent<TimeSkipSystem>();

            // Sistem Sesi 3: Resep Baru & Kebangkrutan Warung
            Child(systems, "RecipeManager").AddComponent<RecipeManager>();
            Child(systems, "BankruptcySystem").AddComponent<BankruptcySystem>();

            // Sistem Sesi 4: Penyelidikan Korupsi & Pemadaman Api / Sekat Bakar
            Child(systems, "InvestigationSystem").AddComponent<InvestigationSystem>();
            Child(systems, "FirefightingMission").AddComponent<FirefightingMission>();

            Child(systems, "DialogueManager").AddComponent<DialogueManager>();
            Child(systems, "TimeActivityManager").AddComponent<TimeActivityManager>();
            Child(systems, "PlotPointSkipManager").AddComponent<PlotPointSkipManager>();
            Child(systems, "ScriptedStorylineEventManager").AddComponent<ScriptedStorylineEventManager>();
            Child(systems, "Day1OnboardingManager").AddComponent<Day1OnboardingManager>();
            Child(systems, "EndingManager").AddComponent<EndingManager>();

            var uiGo = Child(systems, "UI (dibangun saat Play)");
            uiGo.AddComponent<HudUI>();
            uiGo.AddComponent<QuestTrackerUI>();
            uiGo.AddComponent<InteractionPromptUI>();
            uiGo.AddComponent<InventoryUI>();
            uiGo.AddComponent<WarungUI>();
            uiGo.AddComponent<DialogueUI>();
            uiGo.AddComponent<TimeConfirmUI>();
            uiGo.AddComponent<MenuScreenUI>();
            uiGo.AddComponent<RelationshipUI>();
            uiGo.AddComponent<EndingScreenUI>();
            uiGo.AddComponent<GameMenuUI>();

            // ---------- Simpan ----------
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = player;
            Debug.Log("[Karhutla] Scene prototype dibuat: " + ScenePath + ". Tekan Play untuk mencoba.");
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Karhutla Prototype", "Scene berhasil dibuat:\n" + ScenePath + "\n\nTekan tombol Play untuk mencoba.", "OK");
        }

        // ================= Helper =================

        private static Rect RectFromCenter(float cx, float cz, float w, float d, float margin)
        {
            float totalW = w + margin * 2f;
            float totalD = d + margin * 2f;
            return new Rect(cx - totalW * 0.5f, cz - totalD * 0.5f, totalW, totalD);
        }

        private static bool IsTreeSpotClear(float x, float z, System.Collections.Generic.List<Rect> blocked, System.Collections.Generic.List<Vector2> trees, float minSpacing)
        {
            var pt = new Vector2(x, z);
            for (int i = 0; i < blocked.Count; i++)
            {
                if (blocked[i].Contains(pt)) return false;
            }
            float minSq = minSpacing * minSpacing;
            for (int i = 0; i < trees.Count; i++)
            {
                if ((trees[i] - pt).sqrMagnitude < minSq) return false;
            }
            return true;
        }

        private static float Rnd(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }

        private static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Shader FindLitShader()
        {
            Shader s = null;
            if (GraphicsSettings.defaultRenderPipeline != null) s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Sprites/Default");
            return s;
        }

        private static Material Mat(string name, Color color, bool emissive = false)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(FindLitShader());
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.1f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * 1.5f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void Barrier(Transform parent, string name, Vector3 pos, Vector3 scale)
        {
            var go = Prim(PrimitiveType.Cube, name, parent, pos, scale, null, true);
            Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(go.GetComponent<MeshFilter>());
        }

        private static void AddLabel(Transform parent, Vector3 localPos, string text, Color color, float scale)
        {
            var go = new GameObject("Label " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var label = go.AddComponent<WorldLabel>();
            label.text = text;
            label.color = color;
            label.scale = scale;
        }

        private static void CreateHouse(Transform parent, string name, Vector2 xz, Vector3 size, Material wall, Material roof, string message)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            var body = Prim(PrimitiveType.Cube, "Dinding", root, new Vector3(xz.x, size.y / 2f, xz.y), size, wall, true);
            var interact = body.AddComponent<SimpleInteractable>();
            interact.promptText = "Periksa " + name;
            interact.message = message;
            interact.interactRange = 2.2f;

            Prim(PrimitiveType.Cube, "Atap", root, new Vector3(xz.x, size.y + 0.15f, xz.y), new Vector3(size.x + 0.8f, 0.3f, size.z + 0.8f), roof, false);
            AddLabel(root, new Vector3(xz.x, size.y + 1.4f, xz.y), name, Color.white, 1f);
        }

        private static void CreateTree(Transform parent, int index, Vector3 pos, Material trunk, Material crown, float scale)
        {
            var root = new GameObject("Pohon " + index);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;

            Prim(PrimitiveType.Cylinder, "Batang", root.transform, new Vector3(0f, 1.5f, 0f), new Vector3(0.45f, 1.5f, 0.45f), trunk, true);
            Prim(PrimitiveType.Sphere, "Daun", root.transform, new Vector3(0f, 3.6f, 0f), Vector3.one * 2.8f, crown, false);

            root.AddComponent<BurnableTree>();
        }

        private static void CreatePickup(Transform parent, string itemId, Vector3 pos)
        {
            var def = ItemDatabase.Get(itemId);
            var mat = Mat("Item_" + itemId, def.PickupColor);

            var root = new GameObject("Item " + def.DisplayName);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            var pickup = root.AddComponent<ItemPickup>();
            pickup.itemId = itemId;
            pickup.amount = 1;
            pickup.interactRange = 2.5f;

            GameObject visual;
            switch (itemId)
            {
                case ItemDatabase.Air:
                    visual = Prim(PrimitiveType.Cylinder, "Visual", root.transform, Vector3.zero, new Vector3(0.3f, 0.4f, 0.3f), mat, true);
                    break;
                case ItemDatabase.Masker:
                    visual = Prim(PrimitiveType.Cube, "Visual", root.transform, Vector3.zero, new Vector3(0.55f, 0.35f, 0.15f), mat, true);
                    break;
                case ItemDatabase.Kopi:
                    visual = Prim(PrimitiveType.Sphere, "Visual", root.transform, Vector3.zero, Vector3.one * 0.45f, mat, true);
                    break;
                default:
                    visual = Prim(PrimitiveType.Cube, "Visual", root.transform, Vector3.zero, Vector3.one * 0.5f, mat, true);
                    break;
            }
            var col = visual.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            AddLabel(root.transform, new Vector3(0f, 0.9f, 0f), def.DisplayName, Color.white, 0.5f);
        }

        private static void CreateFirebreakZone(Transform parent, string sectorName, Vector3 pos, Material woodMat)
        {
            var zone = new GameObject("SekatBakar_" + sectorName);
            zone.transform.SetParent(parent, false);
            zone.transform.position = pos;

            // Patok kayu penanda sekat bakar
            var post = Prim(PrimitiveType.Cylinder, "Patok Penanda", zone.transform, new Vector3(0f, 0.6f, 0f), new Vector3(0.3f, 1.2f, 0.3f), woodMat, true);

            var fb = zone.AddComponent<FirebreakSpot>();
            fb.sectorName = sectorName;
            fb.requiredStages = 3;
            fb.interactRange = 3.5f;

            AddLabel(zone.transform, new Vector3(0f, 1.8f, 0f), "Sekat Bakar: " + sectorName, Color.cyan, 0.7f);
        }

        private static void CreateUnstableGroundZone(Transform parent, string name, Vector3 pos, float radius)
        {
            var zoneGo = new GameObject(name);
            zoneGo.transform.SetParent(parent, false);
            zoneGo.transform.position = pos;
            var hazard = zoneGo.AddComponent<UnstableGroundHazard>();
            hazard.zoneName = name;
            hazard.hazardRadius = radius;
        }

        private static void CreateWaterSource(Transform parent, string name, Vector3 pos)
        {
            var wellGo = new GameObject(name);
            wellGo.transform.SetParent(parent, false);
            wellGo.transform.position = pos;
            var water = wellGo.AddComponent<WaterSourceHazard>();
            water.sourceName = name;
        }
    }
}
