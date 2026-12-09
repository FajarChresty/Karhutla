using System.Collections.Generic;
using UnityEngine;

namespace Karhutla
{
    /// <summary>
    /// Profil Dialog & Jadwal Dinamis per Fase Cerita untuk 15 NPC Desa (GDD Bab 8.2 & 8.3).
    /// Dipanggil otomatis saat Start() jika NPC belum memiliki konfigurasi fase khusus,
    /// sehingga baik scene lama maupun scene hasil rebuild langsung memiliki variasi dialog
    /// dan rutinitas dari Fase Tenang -> Ketegangan -> Bencana Kebakaran.
    /// </summary>
    public static class NpcPhaseStoryProfile
    {
        private struct PhaseDialogTemplate
        {
            public StoryPhase Phase;
            public string[] Lines;
            public PhaseDialogTemplate(StoryPhase phase, params string[] lines)
            {
                Phase = phase;
                Lines = lines;
            }
        }

        private struct PhaseSlotTemplate
        {
            public StoryPhase Phase;
            public TimeOfDay Period;
            public string Location;
            public Vector3 Destination;
            public float Radius;
            public string Activity;

            public PhaseSlotTemplate(StoryPhase phase, TimeOfDay period, string loc, Vector3 dest, float radius, string act)
            {
                Phase = phase;
                Period = period;
                Location = loc;
                Destination = dest;
                Radius = radius;
                Activity = act;
            }
        }

        private class NpcProfileData
        {
            public bool Vulnerable;
            public bool CanEvacuate = true;
            public string AssistanceItemId = ItemDatabase.Masker;
            public string[] NeedHelpLines;
            public PhaseDialogTemplate[] Dialogs;
            public PhaseSlotTemplate[] Schedules;
        }

        private static readonly Vector3 PoskoBalaiDesa = new Vector3(-2f, 1f, 12f);
        private static readonly Vector3 PoskoPustu = new Vector3(-22f, 1f, 14f);
        private static readonly Vector3 PoskoRelawan = new Vector3(22f, 1f, 22f);
        private static readonly Vector3 PosRonda = new Vector3(-5f, 1f, -5f);

        private static readonly Dictionary<string, NpcProfileData> Profiles = BuildProfiles();

        public static void ApplyDefaultsIfMissing(NpcController npc, NpcSchedule sched)
        {
            if (npc == null) return;
            if (!Profiles.TryGetValue(npc.NpcId, out var data)) return;

            if (npc.phaseDialogues.Count == 0 && data.Dialogs != null)
            {
                for (int i = 0; i < data.Dialogs.Length; i++)
                {
                    npc.SetPhaseDialogue(data.Dialogs[i].Phase, data.Dialogs[i].Lines);
                }
            }

            if ((npc.needHelpLines == null || npc.needHelpLines.Length == 0) && data.NeedHelpLines != null)
            {
                npc.needHelpLines = data.NeedHelpLines;
            }

            npc.vulnerableToDisaster = data.Vulnerable;
            npc.canEvacuateOnHighDanger = data.CanEvacuate;
            if (!string.IsNullOrEmpty(data.AssistanceItemId))
            {
                npc.assistanceItemId = data.AssistanceItemId;
            }

            if (sched != null && sched.phaseSchedules.Count == 0 && data.Schedules != null)
            {
                for (int i = 0; i < data.Schedules.Length; i++)
                {
                    var s = data.Schedules[i];
                    sched.SetPhaseSlot(s.Phase, s.Period, s.Location, s.Destination, s.Radius, s.Activity);
                }
            }
        }

        private static Dictionary<string, NpcProfileData> BuildProfiles()
        {
            return new Dictionary<string, NpcProfileData>
            {
                ["Bu Sari"] = new NpcProfileData
                {
                    Vulnerable = true,
                    CanEvacuate = true,
                    AssistanceItemId = ItemDatabase.Oralit,
                    NeedHelpLines = new[]
                    {
                        "Uhuk... kepalaku pusing sekali menghirup asap seharian. Kalau kamu punya Oralit, tolong bantu aku ya..."
                    },
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Sumur di belakang rumah mulai surut. Cuaca kemarau tahun ini terasa lebih menyengat dari biasanya."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Warga makin resah dengan isu pembukaan lahan sawit. Kemarin aku dengar perdebatan keras di sekitar Balai Desa."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Asap dari hutan utara sudah mulai tercium! Aku sedang menyiapkan tas darurat kalau sewaktu-waktu harus mengungsi."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Langit sudah merah pekat oleh asap. Semoga bantuan medis dan sekat bakar warga cukup menahan api...")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Siang, "Balai Desa", PoskoBalaiDesa, 3f, "Mendengar rapat warga"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Warung Tetangga", new Vector3(-4f, 1f, 10f), 2f, "Menyiapkan tas siaga"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Siang, "Posko Balai Desa", PoskoBalaiDesa, 2.5f, "Antre logistik darurat"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2f, "Berlindung di posko")
                    }
                },
                ["Pak Joko"] = new NpcProfileData
                {
                    Vulnerable = false,
                    CanEvacuate = false,
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Patroli rutin kami menemukan tanah gambut di utara mulai retak dan sangat kering. Satu percikan saja bisa berbahaya."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Sekat kanal dirusak orang tak dikenal! Ketegangan di batas konsesi makin panas, kita harus terus siaga."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Api sudah menyala di batas hutan utara! Tim MPA sedang berjibaku membangun sekat bakar agar desa tidak terbakar."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Ini fase paling kritis! Fokus kita tahan garis sekat bakar dan pastikan warga yang rentan segera mendapat masker!")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Pagi, "Posko Relawan MPA", PoskoRelawan, 3f, "Cek peralatan pemadam"),
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Siang, "Balai Desa", PoskoBalaiDesa, 2.5f, "Koordinasi pengamanan desa"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Garis Sekat Bakar", new Vector3(14f, 1f, 24f), 3.5f, "Patroli titik api"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Siang, "Posko Relawan MPA", PoskoRelawan, 3f, "Siaga pemadaman"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Relawan MPA", PoskoRelawan, 2.5f, "Komando darurat karhutla")
                    }
                },
                ["Bu Warti"] = new NpcProfileData
                {
                    Vulnerable = true,
                    CanEvacuate = true,
                    AssistanceItemId = ItemDatabase.Masker,
                    NeedHelpLines = new[]
                    {
                        "Napas saya sesak sekali... Kain basah saja sudah tidak mempan menahan asap. Tolong kalau ada Masker..."
                    },
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Dedaunan di pekarangan cepat sekali mengering. Aku ingatkan anak-anak jangan main korek di dekat semak."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Ibu-ibu di pasar ramai membicarakan izin lahan yang bermasalah. Semoga tidak sampai ada yang membakar hutan."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Bau asap mulai masuk ke dapur rumah! Aku harus menjaga stok air bersih dan makanan untuk keluarga."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Anak-anak terus batuk karena kabut asap. Kalau situasi makin parah, kami terpaksa mengungsi ke luar desa.")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Siang, "Halaman Balai Desa", PoskoBalaiDesa, 3f, "Ikut diskusi ibu-ibu warga"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2.5f, "Menyiapkan dapur umum"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Pustu", PoskoPustu, 2f, "Memeriksakan sesak napas")
                    }
                },
                ["Pak Kades"] = new NpcProfileData
                {
                    Vulnerable = false,
                    CanEvacuate = false,
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Memang kemarau tahun ini datang lebih awal. Saya sudah meminta RT mendata warga yang kesulitan air bersih."),
                        new PhaseDialogTemplate(StoryPhase.InsidenKorupsi,
                            "Soal izin konsesi itu... semuanya sudah melalui prosedur resmi! Jangan percaya isu liar tanpa bukti."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Desakan warga di Balai Desa semakin keras. Saya harus menjaga situasi desa tetap kondusif di tengah tekanan ini."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Status Siaga Darurat Karhutla resmi berlaku! Semua aparatur dan posko desa saya kerahkan untuk penanganan bencana."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Prioritas utama sekarang menyelamatkan warga dari kabut asap dan mencegah api memasuki pemukiman!")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Pagi, "Kantor Balai Desa", new Vector3(-2f, 1f, 14f), 2f, "Menangani protes & arsip"),
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Siang, "Balai Desa", PoskoBalaiDesa, 2f, "Sidang klarifikasi warga"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2f, "Koordinasi satgas bencana")
                    }
                },
                ["Pak RT"] = new NpcProfileData
                {
                    Vulnerable = false,
                    CanEvacuate = false,
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Warga RT 02 mulai kerja bakti membersihkan semak kering di pinggir jalan supaya tidak mudah terbakar."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Ronda malam saya perketat! Ada laporan orang asing mondar-mandir membawa jeriken di dekat batas ladang."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Kentongan bahaya sudah dipukul! Saya sedang mendata warga lansia dan anak-anak untuk prioritas evakuasi."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Jangan lengah! Pastikan semua warga yang butuh masker atau obat segera tertolong sebelum terlambat.")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Malam, "Pos Ronda", PosRonda, 2.5f, "Ronda ekstra cegah sabotase"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 3f, "Pendataan evakuasi warga"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2.5f, "Mengawal pengungsian warga")
                    }
                },
                ["Bidan Ratna"] = new NpcProfileData
                {
                    Vulnerable = false,
                    CanEvacuate = false,
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Jumlah pasien batuk kering mulai naik minggu ini akibat debu gambut. Stok masker di Pustu harus kita jaga."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Saya khawatir kalau sampai terjadi pembakaran lahan, fasilitas Pustu kita tidak cukup menampung pasien ISPA."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Pustu sekarang beroperasi 24 jam penuh! Kalau ada warga yang sesak atau butuh Oralit, segera kabari saya."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Kualitas udara sudah sangat beracun! Warga rentan seperti Pak Salim, Bu Sari, dan anak-anak harus dipantau ketat!")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Medis Pustu", PoskoPustu, 2f, "Siaga darurat ISPA"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Siang, "Posko Balai Desa", PoskoBalaiDesa, 2.5f, "Pemeriksaan kesehatan pengungsi"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Medis Pustu", PoskoPustu, 2f, "Penanganan darurat korban asap")
                    }
                },
                ["Pak Udin"] = new NpcProfileData
                {
                    Vulnerable = true,
                    CanEvacuate = true,
                    AssistanceItemId = ItemDatabase.Air,
                    NeedHelpLines = new[]
                    {
                        "Tenggorokanku kering sekali... Dehidrasi di tengah asap panas begini. Punya Air Minum untuk berbagi?"
                    },
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Pasokan sayur dari kebun mulai berkurang karena tanah kekeringan. Harga barang bisa naik kalau kemarau panjang."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Banyak pelanggan mengeluh soal proyek perkebunan yang menyerobot jalur air. Suasana desa jadi panas."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Jalur distribusi ke kota mulai terganggu asap! Sekarang kita mengandalkan barter sesama warga desa."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Dagangan sudah tidak bisa jalan, yang penting sekarang nyawa selamat. Aku bersiap ikut rombongan pengungsi.")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2.5f, "Barter logistik darurat"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2f, "Menunggu evakuasi")
                    }
                },
                ["Kang Dedi"] = new NpcProfileData
                {
                    Vulnerable = false,
                    CanEvacuate = false,
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Aku mulai mengecek ulang mesin pompa air rawa. Kemarau panjang begini pompa harus siap tempur kapan saja."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Alat berat perusahaan sawit sering lewat merusak jalan desa. Aku dengar warga siap memprotes ke Balai Desa."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Pompa air sudah saya tarik ke sisi utara! Kami butuh tenaga ekstra untuk membasahi sekat bakar gambut."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Mesin pompa hampir panas terus bekerja nonstop, tapi kita tidak boleh mundur sebelum api terkendali!")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Relawan MPA", PoskoRelawan, 3f, "Mengoperasikan pompa air"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Relawan MPA", PoskoRelawan, 2.5f, "Pemadaman dengan pompa")
                    }
                },
                ["Mas Hendra"] = new NpcProfileData
                {
                    Vulnerable = false,
                    CanEvacuate = false,
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Saya sedang menelusuri anomali izin pembukaan lahan di kabupaten. Ada indikasi kuat kawasan gambut ini diincar."),
                        new PhaseDialogTemplate(StoryPhase.InsidenKorupsi,
                            "Skandal ini nyata! Jika kita bisa mengumpulkan bukti dokumen dan dukungan warga di Balai Desa, kita bisa membongkarnya!"),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Ketegangan makin memuncak. Terus kumpulkan bukti korupsi dan ikuti protes warga sebelum kebakaran pecah!"),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Kebakaran ini bukan murni alam—ini akibat kelalaian dan izin kotor! Saya mendokumentasikan semuanya untuk berita nasional."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Laporan darurat sudah saya kirim ke redaksi pusat. Bertahanlah, bantuan tim pemadam dan penegak hukum pasti datang!")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.InsidenKorupsi, TimeOfDay.Pagi, "Halaman Balai Desa", PoskoBalaiDesa, 3f, "Meliput ketegangan warga"),
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Siang, "Halaman Balai Desa", PoskoBalaiDesa, 3f, "Menggalang bukti & protes"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 3f, "Liputan darurat bencana")
                    }
                },
                ["Pak Salim"] = new NpcProfileData
                {
                    Vulnerable = true,
                    CanEvacuate = true,
                    AssistanceItemId = ItemDatabase.Obat,
                    NeedHelpLines = new[]
                    {
                        "Napas orang tua ini sudah tak kuat menahan asap gambut... Jika ada Obat atau ramuan pernapasan, tolonglah kakek ini..."
                    },
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Tanah gambut sedang resah. Ketika manusia serakah mengeringkan rawa, bara di bawah tanah hanya menunggu waktu."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Pohon sialang dan hutan adat kita terancam oleh keserakahan. Anak-anak muda harus berani bersuara menjaga tanah ini."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Asap sudah mengepung hutan adat... Aku akan bertahan selama mungkin mendoakan dan membimbing warga di posko."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Kabut pekat menutup matahari. Jagalah sesamamu, Nak. Jangan biarkan keserakahan menghancurkan seluruh desa.")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Siang, "Balai Desa", PoskoBalaiDesa, 2f, "Memberi nasihat tetua adat"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2f, "Berlindung di posko warga"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Pustu", PoskoPustu, 1.5f, "Perawatan sesak napas")
                    }
                },
                ["Rian"] = new NpcProfileData
                {
                    Vulnerable = false,
                    CanEvacuate = false,
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Anak-anak muda karang taruna mulai bikin pos pantau api sederhana di bukit utara."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Kami geram melihat mandor sawit bertindak semaunya! Kalau ada aksi warga di Balai Desa, aku pasti di barisan depan."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Ayo bergerak! Aku dan Pak Joko butuh bantuan membangun sekat bakar sebelum api merambat ke rumah warga!"),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Mata perih banget kena asap, tapi kita harus terus estafet air dan masker ke posko-posko!")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Siang, "Balai Desa", PoskoBalaiDesa, 3f, "Mobilisasi pemuda desa"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Relawan MPA", PoskoRelawan, 3.5f, "Bantu tim sekat bakar"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 3f, "Distribusi bantuan darurat")
                    }
                },
                ["Bu Linda"] = new NpcProfileData
                {
                    Vulnerable = true,
                    CanEvacuate = true,
                    AssistanceItemId = ItemDatabase.Masker,
                    NeedHelpLines = new[]
                    {
                        "Tokoku penuh asap, aku lupa menyisakan Masker untuk diriku sendiri... Boleh bantu beri aku satu Masker?"
                    },
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Banyak warga mulai membeli persediaan beras dan air ekstra menghadapi musim kemarau panjang."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Supplier dari luar ragu masuk karena isu konflik lahan. Stok toko harus kuatur lebih ketat."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Uang tidak lagi berarti banyak saat darurat seperti ini. Aku buka pintu gudang untuk barter kebutuhan pokok."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Asap sudah terlalu pekat! Sebagian stok sudah kusumbangkan ke posko, aku bersiap mengungsi bila api mendekat.")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2f, "Menyalurkan logistik sembako"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2f, "Persiapan mengungsi")
                    }
                },
                ["Pak Tejo"] = new NpcProfileData
                {
                    Vulnerable = false,
                    CanEvacuate = true,
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Perusahaan targetnya pembersihan lahan cepat sebelum hujan turun lagi. Jangan ikut campur urusan kerja kami."),
                        new PhaseDialogTemplate(StoryPhase.InsidenKorupsi,
                            "Jangan macam-macam menuduh tanpa bukti! Semua kegiatan di konsesi itu atas perintah atasan!"),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Warga mulai mengawasi gerak-gerikku terus. Situasi di lapangan makin tidak terkendali..."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Api... api gambutnya merambat jauh lebih cepat dari perkiraan! Ini di luar kendali kami!"),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Semua pekerja sudah kabur meninggalkan lokasi! Aku sendiri juga harus menyelamatkan diri dari asap ini!")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Siang, "Pondok Ladang Gambut", new Vector3(-36f, 1f, -14f), 2f, "Mengawasi pekerja konsesi"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2f, "Berlindung dari kemarahan warga & api")
                    }
                },
                ["Siti"] = new NpcProfileData
                {
                    Vulnerable = true,
                    CanEvacuate = true,
                    AssistanceItemId = ItemDatabase.Masker,
                    NeedHelpLines = new[]
                    {
                        "Anak-anak sudah kutitipkan ke posko, tapi aku belum dapat Masker... Tolong bantu kalau kamu punya Masker."
                    },
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Di pojok baca, anak-anak mulai belajar bahaya membakar sampah dan hutan di musim kemarau."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Anak-anak jadi takut melihat orang dewasa bertengkar di Balai Desa. Aku berusaha menenangkan mereka."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Pojok baca terpaksa ditutup sementara karena asap. Aku membantu Bidan Ratna menjaga anak-anak di posko."),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Asapnya makin pekat... Anak-anak harus segera dievakuasi ke tempat yang udaranya lebih bersih!")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Posko Pustu", PoskoPustu, 2f, "Menjaga anak-anak dari asap"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2f, "Mendampingi evakuasi anak")
                    }
                },
                ["Pak Yanto"] = new NpcProfileData
                {
                    Vulnerable = true,
                    CanEvacuate = true,
                    AssistanceItemId = ItemDatabase.Air,
                    NeedHelpLines = new[]
                    {
                        "Air kanal sudah keruh abu semua... Aku kehabisan Air Minum bersih. Boleh minta bantuan Air Minum?"
                    },
                    Dialogs = new[]
                    {
                        new PhaseDialogTemplate(StoryPhase.TandaAwal,
                            "Tinggi muka air kanal rawa turun drastis. Ikan-ikan mulai susah dicari di perairan dangkal."),
                        new PhaseDialogTemplate(StoryPhase.Ketegangan,
                            "Kanal di sebelah utara dijebol untuk jalur angkut sawit! Kalau rawa kering, gambut pasti terbakar hebat."),
                        new PhaseDialogTemplate(StoryPhase.KebakaranMulai,
                            "Perahu saya sekarang dipakai mengangkut air dan warga dari pinggiran rawa ke posko balai desa!"),
                        new PhaseDialogTemplate(StoryPhase.PuncakDarurat,
                            "Kabut asap membuat jarak pandang di sungai tinggal beberapa meter. Jalur air jadi satu-satunya jalan evakuasi!")
                    },
                    Schedules = new[]
                    {
                        new PhaseSlotTemplate(StoryPhase.Ketegangan, TimeOfDay.Siang, "Balai Desa", PoskoBalaiDesa, 2.5f, "Melaporkan kerusakan sekat kanal"),
                        new PhaseSlotTemplate(StoryPhase.KebakaranMulai, TimeOfDay.Pagi, "Dermaga Kanal Rawa", new Vector3(36f, 1f, 10f), 2.5f, "Menyiapkan perahu evakuasi"),
                        new PhaseSlotTemplate(StoryPhase.PuncakDarurat, TimeOfDay.Pagi, "Posko Balai Desa", PoskoBalaiDesa, 2.5f, "Koordinasi evakuasi jalur sungai")
                    }
                }
            };
        }
    }
}
