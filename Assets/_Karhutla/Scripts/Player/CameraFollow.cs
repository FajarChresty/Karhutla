using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Karhutla
{
    /// <summary>
    /// Kamera 2.5D / HD-2D bergaya Octopath Traveler &amp; Eiyuden Chronicle.
    ///
    ///  - Terkunci pada sudut tetap (lockToFixedAngle = true, yaw 0° menghadap ke depan diorama) dan menempel
    ///    halus mengikuti karakter sehingga tidak bisa diputar 360 derajat.
    ///  - Lensa telephoto (FOV 34°) dengan pitch ~26° dan jarak ~13.5m untuk memberi efek diorama miniatur 2.5D
    ///    yang proporsional antara karakter 2D dan lingkungan 3D.
    ///  - Efek Tilt-Shift Depth of Field (URP) opsional agar fokus tajam pada karakter dan lembut di kejauhan.
    ///  - Zoom halus dengan scroll mouse (minDistance..maxDistance) tetap tersedia, dan cutscene tetap didukung
    ///    melalui SetCutsceneFocus / ClearCutsceneFocus.
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        public static readonly string[] ViewNames = { "Depan", "Kanan", "Belakang", "Kiri" };

        public static CameraFollow Instance { get; private set; }

        public Transform target;

        [Header("Mode Diorama Octopath / Eiyuden")]
        [Tooltip("Kunci kamera ke sudut tetap (tidak bisa diputar 360 derajat) dan menempel mengikuti karakter.")]
        public bool lockToFixedAngle = true;
        [Tooltip("Sudut yaw tetap saat kamera terkunci (0 = menghadap ke utara/depan diorama).")]
        public float fixedYaw = 0f;
        [Tooltip("Terapkan FOV telephoto (34°) secara otomatis saat Start untuk tampilan diorama HD-2D.")]
        public bool overrideFieldOfView = true;
        [Range(20f, 65f)] public float dioramaFieldOfView = 34f;

        [Header("Jarak & zoom")]
        [Tooltip("Jarak kamera awal dari titik fokus (meter).")]
        public float initialDistance = 13.5f;
        public float minDistance = 9f;
        public float maxDistance = 18f;
        [Tooltip("Meter per 1 notch scroll mouse.")]
        public float zoomSpeed = 1.2f;
        [Tooltip("Kehalusan zoom (detik). Makin kecil = makin cepat.")]
        public float zoomSmoothTime = 0.14f;

        [Header("Sudut & fokus")]
        [Tooltip("Sudut pandang vertikal (derajat, 0 = sejajar tanah, 90 = dari atas).")]
        [Range(5f, 80f)] public float pitch = 26f;
        [Range(5f, 80f)] public float minPitch = 15f;
        [Range(5f, 85f)] public float maxPitch = 45f;
        [Tooltip("Tinggi titik fokus di atas pijakan karakter (meter).")]
        public float focusHeight = 1.15f;

        [Header("Efek Tilt-Shift (URP Depth of Field)")]
        [Tooltip("Aktifkan efek blur lembut di latar depan &amp; belakang seperti Octopath Traveler / Eiyuden.")]
        public bool enableTiltShiftDof = true;
        [Range(1f, 32f)] public float dofAperture = 8.5f;
        [Range(10f, 150f)] public float dofFocalLength = 40f;

        [Header("Mouse look (nonaktif di mode Octopath)")]
        [Tooltip("Dinonaktifkan agar kamera tidak berputar 360 derajat.")]
        public bool mouseLook = false;
        [Tooltip("Derajat per piksel gerak mouse/touchpad.")]
        public float lookSensitivity = 0.12f;
        public bool invertY = false;
        [Tooltip("Kunci dan sembunyikan kursor saat bermain (hanya bila mouse look aktif).")]
        public bool lockCursor = false;

        [Header("Rotasi (nonaktif di mode Octopath)")]
        [Tooltip("Lama putaran 90 derajat (detik, kira-kira).")]
        public float rotateSmoothTime = 0.2f;
        public bool allowRotation = false;
        [Tooltip("Rotasi bebas dengan mouse kanan/tengah dinonaktifkan agar kamera tetap terkunci.")]
        public bool allowMouseDrag = false;
        [Tooltip("Derajat per piksel gerak mouse.")]
        public float dragSensitivity = 0.25f;
        public bool dragChangesPitch = true;

        [Header("Mengikuti")]
        [Tooltip("Kehalusan mengikuti pemain (detik). Kecil = menempel erat pada karakter.")]
        public float followSmoothTime = 0.08f;

        [Header("Hindari menembus objek")]
        public bool avoidObstacles = false;
        public float collisionPadding = 0.35f;
        [Tooltip("Jarak terdekat kamera ke fokus saat terhalang.")]
        public float minCollisionDistance = 0.8f;

        /// <summary>0 = Depan, 1 = Kanan, 2 = Belakang, 3 = Kiri (arah 90 derajat terdekat).</summary>
        public int ViewIndex
        {
            get { return ((Mathf.RoundToInt(targetYaw / 90f) % 4) + 4) % 4; }
        }
        public string ViewName { get { return ViewNames[ViewIndex]; } }
        public float Distance { get { return distance; } }

        /// <summary>Posisi kamera awal relatif terhadap pemain (dipakai Scene Builder agar kamera tidak lompat saat Play).</summary>
        public Vector3 InitialOffset
        {
            get { return Quaternion.Euler(pitch, fixedYaw, 0f) * new Vector3(0f, 0f, -initialDistance) + Vector3.up * focusHeight; }
        }

        private float yaw, targetYaw, yawVelocity;
        private float currentPitch, targetPitch, pitchVelocity;
        private float distance, targetDistance, distanceVelocity;
        private Vector3 focus, focusVelocity;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private bool wasWantingLock;
        private int skipLookFrames;
        private float fastRotateTimer;

        private Transform originalTarget;
        private bool isCutsceneOverridden;
        private float savedFollowSmoothTime;
        private float savedRotateSmoothTime;

        private Volume dofVolume;
        private VolumeProfile dofProfile;
        private DepthOfField dofEffect;

        public void SetCutsceneFocus(Transform cutsceneTarget, float targetYawAngle, float targetPitchAngle, float targetDist, float smoothTime = 0.5f)
        {
            if (!isCutsceneOverridden)
            {
                originalTarget = target;
                savedFollowSmoothTime = followSmoothTime;
                savedRotateSmoothTime = rotateSmoothTime;
            }
            isCutsceneOverridden = true;
            target = cutsceneTarget;
            targetYaw = targetYawAngle;
            targetPitch = targetPitchAngle;
            targetDistance = targetDist;
            followSmoothTime = smoothTime;
            rotateSmoothTime = smoothTime;
        }

        public void ClearCutsceneFocus()
        {
            if (isCutsceneOverridden && originalTarget != null)
            {
                target = originalTarget;
            }
            isCutsceneOverridden = false;
            followSmoothTime = savedFollowSmoothTime > 0f ? savedFollowSmoothTime : 0.08f;
            rotateSmoothTime = savedRotateSmoothTime > 0f ? savedRotateSmoothTime : 0.2f;
            targetYaw = lockToFixedAngle ? fixedYaw : targetYaw;
            targetPitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            targetDistance = Mathf.Clamp(initialDistance, minDistance, maxDistance);
        }

        private void Awake() { Instance = this; }
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (dofProfile != null) Destroy(dofProfile);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Kunci kursor hanya saat mouse look aktif dan input tidak terkunci (menu/dialog = kursor bebas).</summary>
        private void UpdateCursor()
        {
            bool want = !lockToFixedAngle && mouseLook && lockCursor && !GameState.InputLocked;
            if (want)
            {
                if (Cursor.lockState != CursorLockMode.Locked && (!wasWantingLock || GameInput.LeftClickPressed))
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    skipLookFrames = 2; // abaikan lonjakan gerak saat kursor baru dikunci
                }
                Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
            }
            else
            {
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            wasWantingLock = want;
        }

        private void Start()
        {
            SanitizeSettings();
            savedFollowSmoothTime = followSmoothTime;
            savedRotateSmoothTime = rotateSmoothTime;

            var cam = GetComponent<Camera>();
            if (cam != null && overrideFieldOfView)
            {
                cam.fieldOfView = dioramaFieldOfView;
            }

            currentPitch = targetPitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            distance = targetDistance = Mathf.Clamp(initialDistance, minDistance, maxDistance);
            yaw = targetYaw = fixedYaw;

            if (lockToFixedAngle)
            {
                mouseLook = false;
                allowRotation = false;
                allowMouseDrag = false;
            }

            if (target != null) focus = target.position + Vector3.up * focusHeight;
            SetupTiltShiftDof(cam);
            Apply(true);
        }

        private void SetupTiltShiftDof(Camera cam)
        {
            if (!Application.isPlaying || !enableTiltShiftDof || cam == null) return;

            var camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            var volGo = new GameObject("DioramaDofVolume");
            volGo.transform.SetParent(transform, false);
            volGo.layer = gameObject.layer;

            dofVolume = volGo.AddComponent<Volume>();
            dofVolume.isGlobal = true;
            dofVolume.priority = 10f;

            dofProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            dofEffect = dofProfile.Add<DepthOfField>(true);
            dofEffect.mode.Override(DepthOfFieldMode.Bokeh);
            dofEffect.focusDistance.Override(distance);
            dofEffect.focalLength.Override(dofFocalLength);
            dofEffect.aperture.Override(dofAperture);
            dofVolume.sharedProfile = dofProfile;
        }

        private void SanitizeSettings()
        {
            minDistance = Mathf.Max(0.5f, minDistance);
            maxDistance = Mathf.Max(minDistance + 0.5f, maxDistance);
            maxPitch = Mathf.Max(minPitch + 1f, maxPitch);
            zoomSmoothTime = Mathf.Max(0.01f, zoomSmoothTime);
            rotateSmoothTime = Mathf.Max(0.01f, rotateSmoothTime);
            followSmoothTime = Mathf.Max(0f, followSmoothTime);
        }

        private void Update()
        {
            UpdateCursor();
            fastRotateTimer -= Time.unscaledDeltaTime;
            if (GameState.InputLocked) return;

            // Zoom (scroll)
            float scroll = GameInput.ScrollDelta;
            if (Mathf.Abs(scroll) > 0.001f)
            {
                targetDistance = Mathf.Clamp(targetDistance - scroll * zoomSpeed, minDistance, maxDistance);
            }

            // Dalam mode diorama Octopath/Eiyuden, rotasi 360 derajat dikunci penuh
            if (lockToFixedAngle)
            {
                if (!isCutsceneOverridden)
                {
                    targetYaw = fixedYaw;
                    targetPitch = Mathf.Clamp(pitch, minPitch, maxPitch);
                }
                return;
            }

            if (GameInput.CameraLockTogglePressed)
            {
                mouseLook = !mouseLook;
                Notifier.Show(mouseLook ? "Kamera mouse look diaktifkan (M untuk mengunci kembali)." : "Kamera terkunci 4 arah diskrit.");
            }

            if (!allowRotation) return;

            // Rotasi 4 arah (Z/C)
            if (GameInput.CameraRightPressed) Rotate(1);
            else if (GameInput.CameraLeftPressed) Rotate(-1);

            // Mouse look: kamera mengikuti gerak mouse/touchpad langsung (tanpa tombol)
            if (mouseLook)
            {
                if (skipLookFrames > 0) { skipLookFrames--; return; }
                if (!lockCursor || Cursor.lockState == CursorLockMode.Locked)
                {
                    Vector2 look = GameInput.LookDelta;
                    if (look.sqrMagnitude > 0.0001f) fastRotateTimer = 0.3f;
                    targetYaw += look.x * lookSensitivity;
                    float dy = look.y * lookSensitivity * (invertY ? -1f : 1f);
                    targetPitch = Mathf.Clamp(targetPitch - dy, minPitch, maxPitch);
                }
                return;
            }

            // Rotasi bebas dengan mouse (hanya bila mouse look dimatikan)
            if (allowMouseDrag && GameInput.CameraDragHeld)
            {
                Vector2 d = GameInput.MouseDelta;
                targetYaw += d.x * dragSensitivity;
                if (dragChangesPitch) targetPitch = Mathf.Clamp(targetPitch - d.y * dragSensitivity, minPitch, maxPitch);
            }
        }

        /// <summary>Putar satu langkah 90 derajat (menempel ke arah terdekat dulu). direction: +1 kanan, -1 kiri.</summary>
        public void Rotate(int direction)
        {
            if (lockToFixedAngle && !isCutsceneOverridden) return;
            direction = direction >= 0 ? 1 : -1;
            targetYaw = Mathf.Round(targetYaw / 90f) * 90f + 90f * direction;
        }

        /// <summary>Langsung ke arah tertentu (0 Depan, 1 Kanan, 2 Belakang, 3 Kiri) lewat rute terpendek.</summary>
        public void SetView(int index)
        {
            if (lockToFixedAngle && !isCutsceneOverridden) return;
            index = ((index % 4) + 4) % 4;
            float snapped = Mathf.Round(targetYaw / 90f) * 90f;
            targetYaw = snapped + Mathf.DeltaAngle(snapped, index * 90f);
        }

        /// <summary>Atur zoom langsung (dibatasi min/max).</summary>
        public void SetDistance(float meters)
        {
            targetDistance = Mathf.Clamp(meters, minDistance, maxDistance);
        }

        private void LateUpdate()
        {
            if (target == null) return;
            Apply(false);
        }

        private void Apply(bool immediate)
        {
            if (target == null) return;

            Vector3 desiredFocus = target.position + Vector3.up * focusHeight;
            if (immediate || followSmoothTime <= 0.0001f) { focus = desiredFocus; focusVelocity = Vector3.zero; }
            else focus = Vector3.SmoothDamp(focus, desiredFocus, ref focusVelocity, followSmoothTime);

            if (immediate)
            {
                yaw = targetYaw;
                currentPitch = targetPitch;
                distance = targetDistance;
            }
            else
            {
                float rotateTime = fastRotateTimer > 0f ? Mathf.Min(rotateSmoothTime, 0.03f) : rotateSmoothTime;
                yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVelocity, rotateTime);
                currentPitch = Mathf.SmoothDamp(currentPitch, targetPitch, ref pitchVelocity, rotateTime);
                distance = Mathf.SmoothDamp(distance, targetDistance, ref distanceVelocity, zoomSmoothTime);
            }

            Quaternion orbit = Quaternion.Euler(currentPitch, yaw, 0f);
            Vector3 back = orbit * Vector3.back;

            float usable = Mathf.Max(minCollisionDistance, FreeDistance(focus, back, distance));
            float finalDist = Mathf.Min(distance, usable);
            Vector3 position = focus + back * finalDist;

            transform.position = position;
            Vector3 look = focus - position;
            if (look.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);

            if (dofVolume != null && dofEffect != null)
            {
                dofVolume.enabled = enableTiltShiftDof;
                if (enableTiltShiftDof)
                {
                    dofEffect.focusDistance.value = Mathf.Max(0.5f, finalDist);
                    dofEffect.focalLength.value = dofFocalLength;
                    dofEffect.aperture.value = dofAperture;
                }
            }
        }

        /// <summary>Jarak bebas dari fokus ke arah kamera sebelum menabrak objek (dikurangi padding). Pemain, NPC, dan trigger diabaikan.</summary>
        private float FreeDistance(Vector3 from, Vector3 dir, float wanted)
        {
            if (!avoidObstacles) return wanted;

            int count = Physics.RaycastNonAlloc(from, dir, hits, wanted + collisionPadding, ~0, QueryTriggerInteraction.Ignore);
            float nearest = wanted + collisionPadding;
            for (int i = 0; i < count; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (col.transform.IsChildOf(target) || col.GetComponentInParent<NpcController>() != null) continue;
                if (hits[i].distance < nearest) nearest = hits[i].distance;
            }
            return nearest - collisionPadding;
        }
    }
}
