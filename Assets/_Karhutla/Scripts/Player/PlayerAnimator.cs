using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Karhutla
{
    /// <summary>
    /// Mengatur animasi dan penyajian 2.5D karakter pemain (rig sprite 4 arah di Prefabs/character.prefab).
    /// Mengintegrasikan kemiringan sudut kamera (camera pitch tilt), dinamika langkah 2.5D (step bounce),
    /// kemiringan halus saat berbelok (banking lean), serta bayangan kontak (blob shadow) di bawah kaki.
    /// </summary>
    public class PlayerAnimator : MonoBehaviour
    {
        // Urutan harus sama dengan nilai parameter "Facing" di controller.
        private enum Facing { Depan = 0, Belakang = 1, Kiri = 2, Kanan = 3 }

        [Tooltip("Objek tampilan karakter (anak Player). Kosong = anak pertama.")]
        public Transform visual;
        [Tooltip("Kosong = dicari di objek yang sama.")]
        public PlayerController controller;
        [Tooltip("Batas pengali kecepatan animasi jalan (1 = kecepatan jalan normal).")]
        public Vector2 walkAnimSpeedRange = new Vector2(0.8f, 1.6f);
        [Tooltip("Makin besar = arah makin tahan berubah saat bergerak diagonal.")]
        public float diagonalBias = 1.2f;

        [Header("Pengaturan Estetika 2.5D")]
        [Tooltip("Kompensasi kemiringan pandangan kamera atas agar sprite tidak terlihat gepeng (0.6 - 0.85).")]
        public float cameraTiltFactor = 0.72f;
        [Tooltip("Amplitudo pantulan langkah vertikal (bouncy step).")]
        public float stepBobAmount = 0.015f;
        [Tooltip("Kecepatan frekuensi pantulan langkah.")]
        public float stepBobSpeed = 8.5f;

        [Header("Animasi Prosedural Anti-Kaku (Tangan, Kaki, Kepala, Rambut)")]
        [Tooltip("Matikan secara default agar kurva animasi asli (.anim) tidak tertimpa oleh LateUpdate.")]
        public bool enableFluidRigMotion = false;
        public float walkArmSwingDegrees = 6f;
        public float walkLegSwingDegrees = 5f;
        public float hairSwayDegrees = 3.5f;
        public float idleArmRelaxDegrees = 1.5f;

        private class PartState
        {
            public Transform T;
            public Quaternion BaseRot;
            public Vector3 BasePos;
            public Vector3 BaseScale;

            public static PartState Create(Transform t)
            {
                if (t == null) return null;
                return new PartState
                {
                    T = t,
                    BaseRot = t.localRotation,
                    BasePos = t.localPosition,
                    BaseScale = t.localScale
                };
            }

            public void SetRotOffset(float zDeg)
            {
                if (T != null) T.localRotation = BaseRot * Quaternion.Euler(0f, 0f, zDeg);
            }

            public void SetPosOffset(Vector3 delta)
            {
                if (T != null) T.localPosition = BasePos + delta;
            }

            public void SetScaleMult(float xMult, float yMult)
            {
                if (T != null) T.localScale = new Vector3(BaseScale.x * xMult, BaseScale.y * yMult, BaseScale.z);
            }
        }

        private class RigParts
        {
            public Transform Root;
            public PartState Head;
            public PartState Body;
            public PartState LeftArm;
            public PartState RightArm;
            public PartState LeftLeg;
            public PartState RightLeg;
            public PartState HairBack;
            public PartState HairFront;
        }

        private readonly RigParts[] rigs = new RigParts[4];
        private float moveBlend = 0f;

        private static readonly int FacingHash = Animator.StringToHash("Facing");
        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");

        private Animator animator;
        private Facing facing = Facing.Depan;
        private Vector3 baseVisualLocalPos = new Vector3(0f, -1.02f, 0f);
        private float stepCycle = 0f;
        private float idleCycle = 0f;
        private float currentLean = 0f;

        private Transform shadowTransform;
        private Vector3 baseShadowScale = new Vector3(0.95f, 0.65f, 1f);
        private static Texture2D softShadowTex;
        private const int SilhouetteLayer = 30;
        private Transform smokeOutlineRoot;
        private SortingGroup smokeOutlineGroup;
        private Camera silhouetteCam;
        private RenderTexture silhouetteRT;
        private RawImage silhouetteOverlay;
        private readonly System.Collections.Generic.List<OutlinePair> outlinePairs = new System.Collections.Generic.List<OutlinePair>();

        private struct OutlinePair
        {
            public SpriteRenderer Source;
            public SpriteRenderer Clone;
        }

        public static Texture2D GetOrCreateShadowTexture()
        {
            if (softShadowTex != null) return softShadowTex;
            int size = 64;
            softShadowTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            softShadowTex.wrapMode = TextureWrapMode.Clamp;
            softShadowTex.filterMode = FilterMode.Bilinear;
            float center = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = Mathf.SmoothStep(0f, 1f, alpha);
                    alpha = Mathf.Pow(alpha, 1.4f) * 0.65f; // Falloff radial alami
                    softShadowTex.SetPixel(x, y, new Color(0f, 0f, 0f, alpha));
                }
            }
            softShadowTex.Apply();
            return softShadowTex;
        }

        private void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            ResolveReferences();
            SetupBlobShadow();
        }

        private void ResolveReferences()
        {
            if (visual == null)
            {
                var child = transform.Find("CharacterVisual");
                if (child != null) visual = child;
                else if (transform.childCount > 0) visual = transform.GetChild(0);
            }
            if (visual != null)
            {
                // Setel posisi dasar visual tepat di level pijakan tanah agar sepatu benar-benar menapak
                visual.localPosition = new Vector3(0f, -1.02f, 0f);
                baseVisualLocalPos = visual.localPosition;

                // SortingGroup menyatukan seluruh bagian tubuh karakter agar tidak terpotong setengah oleh partikel asap
                var sg = visual.GetComponent<SortingGroup>();
                if (sg == null) sg = visual.gameObject.AddComponent<SortingGroup>();
                sg.sortingOrder = 0;

                SetupSmokeHighlight();
            }
            if (animator == null)
            {
                if (visual != null) animator = visual.GetComponent<Animator>();
                if (animator == null) animator = GetComponent<Animator>();
            }
            CacheRigParts();
        }

        private void CacheRigParts()
        {
            if (visual == null) return;
            Transform charRoot = visual.Find("character");
            if (charRoot == null) return;

            string[] dirNames = { "Front", "Back", "Side_left", "Side_right" };
            for (int i = 0; i < dirNames.Length; i++)
            {
                Transform dir = charRoot.Find(dirNames[i]);
                if (dir == null) { rigs[i] = null; continue; }

                rigs[i] = new RigParts
                {
                    Root = dir,
                    Head = PartState.Create(FindChildAny(dir, "Head_0", "head_0")),
                    Body = PartState.Create(FindChildAny(dir, "Body_0", "body_0")),
                    LeftArm = PartState.Create(FindChildAny(dir, "left arm_0")),
                    RightArm = PartState.Create(FindChildAny(dir, "right arm_0")),
                    LeftLeg = PartState.Create(FindChildAny(dir, "left leg_0")),
                    RightLeg = PartState.Create(FindChildAny(dir, "right leg_0")),
                    HairBack = PartState.Create(FindChildAny(dir, "hair back_0", "back hair_0", "hair_0")),
                    HairFront = PartState.Create(FindChildAny(dir, "Hair Front_0", "front hair_0"))
                };

                ApplyDirectionSortingOrder(i, rigs[i]);
            }
        }

        private static void ApplyDirectionSortingOrder(int dirIndex, RigParts rig)
        {
            if (rig == null) return;
            // Urutan: 0=Depan, 1=Belakang, 2=Kiri (Side_left), 3=Kanan (Side_right)
            if (dirIndex == 2) // Side_left: sisi kanan karakter menghadap kamera
            {
                SetSortingOrder(rig.RightArm?.T, 2);
                SetSortingOrder(rig.Body?.T, 1);
                SetSortingOrder(rig.RightLeg?.T, 0);
                SetSortingOrder(rig.LeftLeg?.T, -1);
                SetSortingOrder(rig.LeftArm?.T, -2);
            }
            else if (dirIndex == 3) // Side_right: sisi kiri karakter menghadap kamera
            {
                SetSortingOrder(rig.LeftArm?.T, 2);
                SetSortingOrder(rig.Body?.T, 1);
                SetSortingOrder(rig.LeftLeg?.T, 0);
                SetSortingOrder(rig.RightLeg?.T, -1);
                SetSortingOrder(rig.RightArm?.T, -2);
            }
            else // Front / Back: kaki berada di belakang badan dan terpisah rapi
            {
                SetSortingOrder(rig.Body?.T, 1);
                SetSortingOrder(rig.LeftLeg?.T, 0);
                SetSortingOrder(rig.RightLeg?.T, -1);
            }
        }

        private static void SetSortingOrder(Transform t, int order)
        {
            if (t == null) return;
            var sr = t.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = order;
        }

        private static Transform FindChildAny(Transform parent, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var t = parent.Find(names[i]);
                if (t != null) return t;
            }
            return null;
        }

        private void SetupBlobShadow()
        {
            var existing = transform.Find("BlobShadow");
            if (existing != null)
            {
                var mf = existing.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.name.ToLower().Contains("quad"))
                {
                    if (Application.isPlaying) Destroy(existing.gameObject);
                    else DestroyImmediate(existing.gameObject);
                    existing = null;
                }
            }

            GameObject shadowGo;
            if (existing != null)
            {
                shadowGo = existing.gameObject;
            }
            else
            {
                shadowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                shadowGo.name = "BlobShadow";
                shadowGo.transform.SetParent(transform, false);
                var col = shadowGo.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
            }

            shadowGo.transform.localPosition = new Vector3(0f, -0.992f, 0f);
            shadowGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadowGo.transform.localScale = baseShadowScale;

            ConfigureShadowRenderer(shadowGo);
            shadowTransform = shadowGo.transform;
        }

        private void OnDestroy()
        {
            if (silhouetteRT != null)
            {
                silhouetteRT.Release();
                Destroy(silhouetteRT);
                silhouetteRT = null;
            }
            if (silhouetteOverlay != null)
            {
                Destroy(silhouetteOverlay.gameObject);
                silhouetteOverlay = null;
            }
        }

        private void SetupSmokeHighlight()
        {
            outlinePairs.Clear();
            if (visual == null || !Application.isPlaying) return;
            Transform charRoot = visual.Find("character");
            if (charRoot == null) return;

            var existing = transform.Find("SmokeOutline");
            if (existing != null) Destroy(existing.gameObject);

            var rootGo = new GameObject("SmokeOutline");
            rootGo.transform.SetParent(transform, false);
            rootGo.layer = SilhouetteLayer;
            smokeOutlineRoot = rootGo.transform;

            smokeOutlineGroup = rootGo.AddComponent<SortingGroup>();
            smokeOutlineGroup.sortingOrder = 0;

            var sources = charRoot.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < sources.Length; i++)
            {
                var src = sources[i];
                if (src == null) continue;

                var cloneGo = new GameObject("HL_" + src.name);
                cloneGo.transform.SetParent(smokeOutlineRoot, false);
                cloneGo.layer = SilhouetteLayer;
                var sr = cloneGo.AddComponent<SpriteRenderer>();
                sr.sprite = src.sprite;
                sr.sortingOrder = src.sortingOrder;
                sr.color = Color.white; // 100% solid saat dirender ke RenderTexture agar lapisan atas menimpa penuh lapisan bawah

                outlinePairs.Add(new OutlinePair
                {
                    Source = src,
                    Clone = sr
                });
            }

            // Kamera khusus untuk merender karakter secara flat ke RenderTexture (output tunggal tanpa tembus antar layer)
            var camGo = new GameObject("SilhouetteCamera");
            camGo.transform.SetParent(transform, false);
            silhouetteCam = camGo.AddComponent<Camera>();
            silhouetteCam.enabled = false; // Dirender manual hanya saat di dalam asap
            silhouetteCam.clearFlags = CameraClearFlags.SolidColor;
            silhouetteCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            silhouetteCam.cullingMask = 1 << SilhouetteLayer;

            EnsureSilhouetteRenderTexture();

            // Pastikan kamera utama tidak ikut merender layer siluet
            if (Camera.main != null)
            {
                Camera.main.cullingMask &= ~(1 << SilhouetteLayer);
            }

            // Overlay RawImage di belakang seluruh HUD (UIFactory.Canvas)
            if (UIFactory.Canvas != null && silhouetteOverlay == null)
            {
                var ovGo = new GameObject("PlayerSmokeSilhouetteOverlay");
                ovGo.transform.SetParent(UIFactory.Canvas.transform, false);
                ovGo.transform.SetAsFirstSibling();
                var rt = ovGo.AddComponent<RectTransform>();
                UIFactory.Stretch(rt, 0f, 0f, 0f, 0f);
                silhouetteOverlay = ovGo.AddComponent<RawImage>();
                silhouetteOverlay.texture = silhouetteRT;
                silhouetteOverlay.color = Color.clear;
                silhouetteOverlay.raycastTarget = false;
                ovGo.SetActive(false);
            }

            rootGo.SetActive(false);
        }

        private void EnsureSilhouetteRenderTexture()
        {
            int w = Mathf.Max(1, Screen.width);
            int h = Mathf.Max(1, Screen.height);
            if (silhouetteRT != null && silhouetteRT.width == w && silhouetteRT.height == h) return;

            if (silhouetteRT != null)
            {
                silhouetteRT.Release();
                Destroy(silhouetteRT);
            }

            silhouetteRT = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32);
            silhouetteRT.name = "PlayerSilhouetteRT";
            silhouetteRT.Create();
            if (silhouetteCam != null) silhouetteCam.targetTexture = silhouetteRT;
            if (silhouetteOverlay != null) silhouetteOverlay.texture = silhouetteRT;
        }

        private void ConfigureShadowRenderer(GameObject shadowGo)
        {
            var ren = shadowGo.GetComponent<Renderer>();
            if (ren != null)
            {
                ren.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ren.receiveShadows = false;

                Shader shader = null;
                if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
                {
                    shader = Shader.Find("Universal Render Pipeline/Unlit");
                }
                if (shader == null)
                {
                    shader = Shader.Find("Sprites/Default");
                }
                if (shader == null)
                {
                    shader = Shader.Find("Unlit/Transparent");
                }

                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.mainTexture = GetOrCreateShadowTexture();
                    mat.color = Color.white;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                    if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                    ren.sharedMaterial = mat;
                }
            }
        }

        private void Update()
        {
            if (controller == null) return;
            if (animator == null)
            {
                ResolveReferences();
                if (animator == null) return;
            }

            Vector3 velocity = controller.HorizontalVelocity;
            bool moving = controller.IsMoving;
            if (moving) facing = ChooseFacing(velocity);

            animator.SetInteger(FacingHash, (int)facing);
            animator.SetBool(IsMovingHash, moving);

            float speed = 1f;
            if (moving && controller.walkSpeed > 0.01f)
                speed = Mathf.Clamp(velocity.magnitude / controller.walkSpeed, walkAnimSpeedRange.x, walkAnimSpeedRange.y);
            animator.SetFloat(MoveSpeedHash, speed);

            // Dinamika 2.5D: Step Bobbing & Pantulan Berjalan
            moveBlend = Mathf.Lerp(moveBlend, moving ? 1f : 0f, 12f * Time.deltaTime);
            if (visual != null)
            {
                float verticalOffset = 0f;
                if (moving)
                {
                    float cycleSpeed = (controller.IsSprinting ? 1.4f : 1f) * stepBobSpeed;
                    stepCycle += Time.deltaTime * cycleSpeed;
                    verticalOffset = Mathf.Sin(stepCycle) * (controller.IsSprinting ? stepBobAmount * 1.3f : stepBobAmount);

                    // Kemiringan halus (lean/banking) saat berbelok ke samping
                    float targetLean = -velocity.x * 0.8f;
                    currentLean = Mathf.Lerp(currentLean, targetLean, 10f * Time.deltaTime);
                }
                else
                {
                    // Efek pernapasan lembut (breathing) saat diam
                    idleCycle += Time.deltaTime * 2.8f;
                    verticalOffset = Mathf.Sin(idleCycle) * 0.008f;
                    currentLean = Mathf.Lerp(currentLean, 0f, 8f * Time.deltaTime);
                }

                visual.localPosition = new Vector3(baseVisualLocalPos.x, baseVisualLocalPos.y + verticalOffset, baseVisualLocalPos.z);

                // Squash & stretch bayangan di bawah kaki mengikuti hentakan langkah
                if (shadowTransform != null)
                {
                    float squash = 1f - Mathf.Clamp(verticalOffset * 2.5f, -0.15f, 0.15f);
                    shadowTransform.localScale = new Vector3(baseShadowScale.x * squash, baseShadowScale.y * squash, 1f);
                }
            }
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (visual != null && cam != null)
            {
                // Sudut 2.5D: Memadukan yaw kamera dengan sebagian pitch kamera atas (tilt back).
                // Karakter tetap berdiri kokoh di atas tanah, namun wajah dan proporsi tubuh
                // tampil tegak utuh tanpa terdistorsi/tertekan oleh kamera isometrik atas.
                float camPitch = cam.transform.eulerAngles.x;
                float camYaw = cam.transform.eulerAngles.y;
                float tiltAngle = Mathf.Clamp(camPitch * cameraTiltFactor, 10f, 32f);

                visual.rotation = Quaternion.Euler(tiltAngle, camYaw, currentLean);

                if (enableFluidRigMotion)
                {
                    ApplyFluidRigMotion();
                }
                ApplyDepthSeparation();
                UpdateSmokeHighlight();

                // Pastikan bayangan lantai selalu berada tepat sejajar di bawah kaki visual karakter
                if (shadowTransform != null)
                {
                    Transform charChild = visual.Find("character");
                    Vector3 feetPos = charChild != null ? charChild.position : visual.position;

                    float groundY = transform.position.y - 0.992f;
                    RaycastHit[] hits = Physics.RaycastAll(new Vector3(feetPos.x, transform.position.y + 0.5f, feetPos.z), Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
                    System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    for (int i = 0; i < hits.Length; i++)
                    {
                        var h = hits[i];
                        if (h.collider != null && h.collider.transform != transform && !h.collider.transform.IsChildOf(transform))
                        {
                            groundY = h.point.y + 0.008f;
                            break;
                        }
                    }

                    shadowTransform.position = new Vector3(feetPos.x, groundY, feetPos.z);
                    shadowTransform.rotation = Quaternion.Euler(90f, camYaw, 0f);
                }
            }
        }

        private void UpdateSmokeHighlight()
        {
            if (smokeOutlineRoot == null || visual == null || silhouetteCam == null || silhouetteOverlay == null) return;
            var disaster = DisasterSystem.Instance;
            float smoke = (disaster != null && disaster.FireStarted) ? disaster.SmokeAtPlayer : 0f;
            var mainCam = Camera.main;

            if (smoke > 0.08f && mainCam != null)
            {
                if ((mainCam.cullingMask & (1 << SilhouetteLayer)) != 0)
                    mainCam.cullingMask &= ~(1 << SilhouetteLayer);

                EnsureSilhouetteRenderTexture();

                if (!smokeOutlineRoot.gameObject.activeSelf)
                    smokeOutlineRoot.gameObject.SetActive(true);
                if (!silhouetteOverlay.gameObject.activeSelf)
                    silhouetteOverlay.gameObject.SetActive(true);

                smokeOutlineRoot.position = Vector3.zero;
                smokeOutlineRoot.rotation = Quaternion.identity;
                smokeOutlineRoot.localScale = Vector3.one;

                for (int i = 0; i < outlinePairs.Count; i++)
                {
                    var p = outlinePairs[i];
                    if (p.Source == null || p.Clone == null) continue;

                    bool active = p.Source.gameObject.activeInHierarchy && p.Source.enabled;
                    if (p.Clone.gameObject.activeSelf != active)
                        p.Clone.gameObject.SetActive(active);

                    if (!active) continue;
                    p.Clone.transform.position = p.Source.transform.position;
                    p.Clone.transform.rotation = p.Source.transform.rotation;
                    p.Clone.transform.localScale = p.Source.transform.lossyScale;
                    p.Clone.sprite = p.Source.sprite;
                    p.Clone.flipX = p.Source.flipX;
                    p.Clone.flipY = p.Source.flipY;
                    p.Clone.sortingOrder = p.Source.sortingOrder;
                    p.Clone.color = Color.white; // Solid di pass kamera siluet
                }

                // Samakan kamera siluet persis dengan kamera utama, lalu render 1x ke RenderTexture
                silhouetteCam.transform.position = mainCam.transform.position;
                silhouetteCam.transform.rotation = mainCam.transform.rotation;
                silhouetteCam.orthographic = mainCam.orthographic;
                silhouetteCam.fieldOfView = mainCam.fieldOfView;
                silhouetteCam.orthographicSize = mainCam.orthographicSize;
                silhouetteCam.nearClipPlane = mainCam.nearClipPlane;
                silhouetteCam.farClipPlane = mainCam.farClipPlane;
                silhouetteCam.targetTexture = silhouetteRT;
                silhouetteCam.Render();

                // Tampilkan hasil output tunggal dengan transparansi seragam di atas asap
                float pulse = 0.92f + 0.08f * Mathf.Sin(Time.time * 3.5f);
                float strength = Mathf.Clamp01((smoke - 0.08f) / 0.35f);
                silhouetteOverlay.color = new Color(1f, 0.94f, 0.72f, strength * 0.72f * pulse);
            }
            else
            {
                if (smokeOutlineRoot.gameObject.activeSelf)
                    smokeOutlineRoot.gameObject.SetActive(false);
                if (silhouetteOverlay.gameObject.activeSelf)
                    silhouetteOverlay.gameObject.SetActive(false);
            }
        }

        private void ApplyDepthSeparation()
        {
            int dirIndex = (int)facing;
            if (dirIndex < 0 || dirIndex >= rigs.Length) return;
            var rig = rigs[dirIndex];
            if (rig == null || rig.Root == null || !rig.Root.gameObject.activeInHierarchy) return;

            // Pisahkan sedikit posisi Z lokal sesuai arah pandang agar tidak terjadi Z-fighting/clipping di depth buffer 3D
            if (dirIndex == 2) // Side_left
            {
                NudgeZ(rig.RightLeg, -0.015f);
                NudgeZ(rig.LeftLeg, 0.015f);
                NudgeZ(rig.RightArm, -0.02f);
                NudgeZ(rig.LeftArm, 0.02f);
            }
            else if (dirIndex == 3) // Side_right
            {
                NudgeZ(rig.LeftLeg, -0.015f);
                NudgeZ(rig.RightLeg, 0.015f);
                NudgeZ(rig.LeftArm, -0.02f);
                NudgeZ(rig.RightArm, 0.02f);
            }
            else // Front / Back
            {
                NudgeZ(rig.LeftLeg, -0.005f);
                NudgeZ(rig.RightLeg, 0.005f);
            }
        }

        private static void NudgeZ(PartState part, float dz)
        {
            if (part == null || part.T == null) return;
            Vector3 p = part.T.localPosition;
            p.z = part.BasePos.z + dz;
            part.T.localPosition = p;
        }

        private void ApplyFluidRigMotion()
        {
            int dirIndex = (int)facing;
            if (dirIndex < 0 || dirIndex >= rigs.Length) return;
            var rig = rigs[dirIndex];
            if (rig == null || rig.Root == null || !rig.Root.gameObject.activeInHierarchy) return;

            bool isSide = facing == Facing.Kiri || facing == Facing.Kanan;
            float sprintBoost = (controller != null && controller.IsSprinting) ? 1.15f : 1f;

            // 1. Pose Idle kokoh: kaki menapak penuh (0 rotasi), badan & rambut bernapas halus
            float breath = Mathf.Sin(idleCycle);
            float headIdleTilt = Mathf.Sin(idleCycle * 0.65f) * 1.2f + (isSide ? 0f : 0.8f);
            float armIdleWave = breath * 0.8f;
            float relaxAngle = isSide ? 1f : idleArmRelaxDegrees;

            // 2. Gerak berjalan:
            //    - Depan/Belakang: kaki TIDAK diputar ke samping (0°), melainkan melangkah naik + memendek (foreshortening) bergantian kiri/kanan.
            //      Lengan ikut memompa naik-turun halus agar terlihat berjalan ke arah kamera/menjauh.
            //    - Samping: ayunan rotasi kecil yang rapat ke bahu/pinggul (5-6°) + angkatan langkah.
            float walkWave = Mathf.Sin(stepCycle);
            float hairFollow = Mathf.Sin(stepCycle - 0.55f);

            float armSwing = walkWave * (isSide ? walkArmSwingDegrees : 1.5f) * sprintBoost;
            float legSwing = isSide ? walkWave * walkLegSwingDegrees * sprintBoost : 0f;
            float bodySway = walkWave * (isSide ? 0.8f : 0.4f) * sprintBoost;
            float headWalkTilt = 0f; // Tetap stabil agar kepala tidak bergetar saat berjalan
            float hairWalkSway = hairFollow * hairSwayDegrees * sprintBoost;

            float armL = Mathf.Lerp(relaxAngle + armIdleWave, armSwing, moveBlend);
            float armR = Mathf.Lerp(-relaxAngle - armIdleWave, -armSwing, moveBlend);
            float legL = Mathf.Lerp(0f, -legSwing, moveBlend);
            float legR = Mathf.Lerp(0f, legSwing, moveBlend);
            float headRot = Mathf.Lerp(headIdleTilt, headWalkTilt, moveBlend);
            float bodyRot = Mathf.Lerp(breath * 0.3f, bodySway, moveBlend);
            float hairBackRot = Mathf.Lerp(breath * 1.0f, hairWalkSway, moveBlend);
            float hairFrontRot = Mathf.Lerp(breath * 0.6f, hairWalkSway * 0.5f, moveBlend);

            rig.Body?.SetRotOffset(bodyRot);
            rig.Head?.SetRotOffset(headRot);
            rig.LeftArm?.SetRotOffset(armL);
            rig.RightArm?.SetRotOffset(armR);
            rig.LeftLeg?.SetRotOffset(legL);
            rig.RightLeg?.SetRotOffset(legR);
            rig.HairBack?.SetRotOffset(hairBackRot);
            rig.HairFront?.SetRotOffset(hairFrontRot);

            // Langkah kaki bergantian: kaki yang melangkah naik sedikit dan memendek (foreshortening), kaki tumpuan menapak kokoh
            float stepPhaseL = Mathf.Max(0f, -walkWave) * moveBlend;
            float stepPhaseR = Mathf.Max(0f, walkWave) * moveBlend;

            float liftAmount = isSide ? 0.022f : 0.045f;
            float squashAmount = isSide ? 0.05f : 0.11f; // Depan/belakang lebih memendek agar langkah ke depan/belakang terlihat jelas!

            rig.LeftLeg?.SetPosOffset(new Vector3(0f, stepPhaseL * liftAmount * sprintBoost, 0f));
            rig.RightLeg?.SetPosOffset(new Vector3(0f, stepPhaseR * liftAmount * sprintBoost, 0f));
            rig.LeftLeg?.SetScaleMult(1f, 1f - stepPhaseL * squashAmount);
            rig.RightLeg?.SetScaleMult(1f, 1f - stepPhaseR * squashAmount);

            // Pompa lengan berlawanan arah kaki (membantu siluet jalan depan/belakang tanpa melepas bahu)
            float armDepthL = stepPhaseR * (isSide ? 0.008f : 0.018f);
            float armDepthR = stepPhaseL * (isSide ? 0.008f : 0.018f);
            rig.LeftArm?.SetPosOffset(new Vector3(0f, armDepthL + Mathf.Lerp(breath * 0.005f, 0f, moveBlend), 0f));
            rig.RightArm?.SetPosOffset(new Vector3(0f, armDepthR + Mathf.Lerp(breath * 0.005f, 0f, moveBlend), 0f));
            rig.LeftArm?.SetScaleMult(1f, 1f - stepPhaseR * 0.05f);
            rig.RightArm?.SetScaleMult(1f, 1f - stepPhaseL * 0.05f);
        }

        private Facing ChooseFacing(Vector3 worldVelocity)
        {
            var cam = Camera.main;
            float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
            Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * worldVelocity;

            float side = Mathf.Abs(local.x);
            float depth = Mathf.Abs(local.z);
            bool horizontal = facing == Facing.Kiri || facing == Facing.Kanan;

            // Tahan arah yang sedang tampil sampai sumbu lain jelas lebih dominan, supaya tidak berkedip saat diagonal.
            if (horizontal) horizontal = side * diagonalBias >= depth;
            else horizontal = side > depth * diagonalBias;

            if (horizontal) return local.x < 0f ? Facing.Kiri : Facing.Kanan;
            // z positif = menjauhi kamera, jadi yang tampak adalah punggung.
            return local.z > 0f ? Facing.Belakang : Facing.Depan;
        }
    }
}
