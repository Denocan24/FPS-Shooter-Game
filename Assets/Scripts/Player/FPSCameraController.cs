using UnityEngine;

/// <summary>
/// FPS Kamera Kontrolücüsü: Fare ile bakış + Procedural Head Bob + İniş Sarsıntısı
/// Player nesnesinin child'ı olan Main Camera'ya eklenir.
/// </summary>
public class FPSCameraController : MonoBehaviour
{
    [Header("=== Fare Bakış Ayarları ===")]
    [Tooltip("Fare hassasiyeti")]
    [SerializeField] private float mouseSensitivity = 2f;

    [Tooltip("Dikey bakış açısı sınırı (derece)")]
    [SerializeField] private float verticalClampAngle = 85f;

    [Tooltip("Fare yumuşatıcı (smoothing)")]
    [SerializeField] private float mouseSmoothTime = 0.03f;

    [Header("=== Head Bob - Yürüme ===")]
    [Tooltip("Yürüme sallanım frekansı (Hz)")]
    [SerializeField] private float walkBobFrequency = 8f;

    [Tooltip("Yürüme dikey sallanım genliği")]
    [SerializeField] private float walkBobAmplitudeY = 0.035f;

    [Tooltip("Yürüme yatay sallanım genliği")]
    [SerializeField] private float walkBobAmplitudeX = 0.02f;

    [Header("=== Head Bob - Koşma ===")]
    [Tooltip("Koşma sallanım frekansı (Hz)")]
    [SerializeField] private float sprintBobFrequency = 11f;

    [Tooltip("Koşma dikey sallanım genliği")]
    [SerializeField] private float sprintBobAmplitudeY = 0.065f;

    [Tooltip("Koşma yatay sallanım genliği")]
    [SerializeField] private float sprintBobAmplitudeX = 0.035f;

        [Header("=== Çömelme Kamera Ayarları ===")]
    [Tooltip("Çömelirken kameranın fazladan aşağı inme miktarı")]
    [SerializeField] private float crouchCameraYOffset = 0.55f;
    [SerializeField] private float crouchCameraSmoothSpeed = 12f;

    [Header("=== Head Bob - Çömelme ===")]
    [Tooltip("Çömelme sallanım frekansı (Hz)")]
    [SerializeField] private float crouchBobFrequency = 5f;

    [Tooltip("Çömelme dikey sallanım genliği")]
    [SerializeField] private float crouchBobAmplitudeY = 0.015f;

    [Tooltip("Çömelme yatay sallanım genliği")]
    [SerializeField] private float crouchBobAmplitudeX = 0.01f;

    [Header("=== Head Bob - Eğim (Tilt/Roll) ===")]
    [Tooltip("Yürürken kamera sağ-sol eğilme açısı (derece)")]
    [SerializeField] private float walkTiltAngle = 0.5f;

    [Tooltip("Koşarken kamera sağ-sol eğilme açısı (derece)")]
    [SerializeField] private float sprintTiltAngle = 1.2f;

    [Header("=== İniş Sarsıntısı ===")]
    [Tooltip("İniş sarsıntı şiddeti çarpanı")]
    [SerializeField] private float landingShakeIntensity = 0.15f;

    [Tooltip("İniş sarsıntı sönüm süresi (saniye)")]
    [SerializeField] private float landingShakeDuration = 0.3f;

    [Tooltip("Minimum düşüş mesafesi (sarsıntı başlamak için)")]
    [SerializeField] private float minFallDistanceForShake = 0.5f;

    [Header("=== Koşma FOV Efekti ===")]
    [Tooltip("Normal FOV değeri")]
    [SerializeField] private float normalFOV = 60f;

    [Tooltip("Koşma FOV değeri")]
    [SerializeField] private float sprintFOV = 68f;

    [Tooltip("FOV geçiş hızı")]
    [SerializeField] private float fovSmoothSpeed = 8f;

    [Header("=== Zoom (Sağ Tık ADS) Ayarları ===")]
    [Tooltip("Sağ tık basılı tutulduğundaki kamera FOV değeri")]
    [SerializeField] private float zoomFOV = 38f;

    [Tooltip("Zoom FOV geçiş hızı")]
    [SerializeField] private float zoomFovSmoothSpeed = 12f;

    [Tooltip("Zoom sırasında fare hassasiyeti çarpanı")]
    [SerializeField, Range(0.1f, 1f)] private float zoomSensitivityMultiplier = 0.55f;

    [Tooltip("Zoom sırasında head bob sarsıntı çarpanı")]
    [SerializeField, Range(0f, 1f)] private float zoomBobMultiplier = 0.35f;

    [Header("=== Referanslar ===")]
    [Tooltip("Player hareket scripti (otomatik bulunur)")]
    [SerializeField] private FPSPlayerController playerController;

    [Tooltip("Silah sistemi (otomatik bulunur)")]
    [SerializeField] private FPSWeaponSystem weaponSystem;

    // ---- Dahili Değişkenler ----
    private Camera _camera;
    private float _xRotation;        // Dikey (yukarı/aşağı) rotasyon
    private float _yRotation;        // Yatay (sağ/sol) rotasyon
    private Vector2 _currentMouseDelta;
    private Vector2 _currentMouseDeltaVelocity;

    // Head Bob
    private float _bobTimer;
    private Vector3 _originalLocalPosition;
    private float _currentBobOffsetY;
    private float _currentBobOffsetX;
    private float _currentTiltAngle;
    private float _currentCrouchYOffset;

    // Landing Shake
    private float _landingShakeTimer;
    private float _landingShakeAmount;
    private float _fallStartY;
    private bool _wasGrounded;

    // FOV
    private float _targetFOV;

    private void Awake()
    {
        _camera = GetComponent<Camera>();
        if (_camera == null)
        {
            _camera = GetComponentInChildren<Camera>();
        }

        // Player controller ve weapon system'i bul
        if (playerController == null)
        {
            playerController = GetComponentInParent<FPSPlayerController>();
        }
        if (weaponSystem == null)
        {
            weaponSystem = GetComponentInParent<FPSWeaponSystem>();
            if (weaponSystem == null) weaponSystem = FindAnyObjectByType<FPSWeaponSystem>();
        }
    }

    private void Start()
    {
        _originalLocalPosition = transform.localPosition;
        _targetFOV = normalFOV;

        if (_camera != null)
        {
            _camera.fieldOfView = normalFOV;
        }
    }

    private void Update()
    {
        if (playerController == null || Time.timeScale <= 0f) return;

        HandleMouseLook();
        HandleHeadBob();
        HandleLandingShake();
        HandleFOV();
        ApplyCameraTransform();
    }

    /// <summary>
    /// Fare ile bakış kontrolü.
    /// </summary>
    private void HandleMouseLook()
    {
        float sensitivity = mouseSensitivity;
        if (weaponSystem != null && weaponSystem.IsZooming)
        {
            sensitivity *= zoomSensitivityMultiplier;
        }

        Vector2 targetMouseDelta = new Vector2(
            Input.GetAxisRaw("Mouse X") * sensitivity,
            Input.GetAxisRaw("Mouse Y") * sensitivity
        );

        _currentMouseDelta = Vector2.SmoothDamp(
            _currentMouseDelta,
            targetMouseDelta,
            ref _currentMouseDeltaVelocity,
            mouseSmoothTime
        );

        // Dikey rotasyon (kamera)
        _xRotation -= _currentMouseDelta.y;
        _xRotation = Mathf.Clamp(_xRotation, -verticalClampAngle, verticalClampAngle);

        // Yatay rotasyon (player gövdesi)
        _yRotation += _currentMouseDelta.x;

        // Player gövdesini döndür
        if (playerController != null)
        {
            playerController.transform.rotation = Quaternion.Euler(0f, _yRotation, 0f);
        }
    }

    /// <summary>
    /// Procedural head bobbing - yürüme, koşma ve çömelme için farklı parametreler.
    /// Sinüs dalgası tabanlı, doğal adım hissi.
    /// </summary>
    private void HandleHeadBob()
    {
        if (playerController == null) return;

        bool isMoving = playerController.InputVector.magnitude > 0.1f && playerController.IsGrounded;

        if (!isMoving)
        {
            // Durduğunda bob'u yumuşakça sıfırla
            _bobTimer = 0f;
            _currentBobOffsetY = Mathf.Lerp(_currentBobOffsetY, 0f, Time.deltaTime * 8f);
            _currentBobOffsetX = Mathf.Lerp(_currentBobOffsetX, 0f, Time.deltaTime * 8f);
            _currentTiltAngle = Mathf.Lerp(_currentTiltAngle, 0f, Time.deltaTime * 8f);
            return;
        }

        // Mevcut duruma göre parametreleri seç
        float frequency, amplitudeY, amplitudeX, tiltAngle;
        GetBobParameters(out frequency, out amplitudeY, out amplitudeX, out tiltAngle);

        if (weaponSystem != null && weaponSystem.IsZooming)
        {
            amplitudeY *= zoomBobMultiplier;
            amplitudeX *= zoomBobMultiplier;
            tiltAngle *= zoomBobMultiplier;
        }

        // Hıza göre frekansı ince ayarla
        _bobTimer += Time.deltaTime * frequency;

        // Dikey bob (sin dalgası) - adım benzeri hareket
        float targetBobY = Mathf.Sin(_bobTimer) * amplitudeY;

        // Yatay bob (cos dalgası, yarım frekans) - sağa sola sallanım
        float targetBobX = Mathf.Cos(_bobTimer * 0.5f) * amplitudeX;

        // Eğim (roll) - adım attıkça hafif sağ-sol eğilme
        float targetTilt = Mathf.Sin(_bobTimer * 0.5f) * tiltAngle;

        // Yumuşak geçiş
        _currentBobOffsetY = Mathf.Lerp(_currentBobOffsetY, targetBobY, Time.deltaTime * 12f);
        _currentBobOffsetX = Mathf.Lerp(_currentBobOffsetX, targetBobX, Time.deltaTime * 12f);
        _currentTiltAngle = Mathf.Lerp(_currentTiltAngle, targetTilt, Time.deltaTime * 12f);
    }

    /// <summary>
    /// Duruma göre bob parametrelerini belirle.
    /// </summary>
    private void GetBobParameters(out float frequency, out float amplitudeY, out float amplitudeX, out float tiltAngle)
    {
        switch (playerController.CurrentState)
        {
            case FPSPlayerController.MovementState.Sprinting:
                frequency = sprintBobFrequency;
                amplitudeY = sprintBobAmplitudeY;
                amplitudeX = sprintBobAmplitudeX;
                tiltAngle = sprintTiltAngle;
                break;
            case FPSPlayerController.MovementState.Crouching:
                frequency = crouchBobFrequency;
                amplitudeY = crouchBobAmplitudeY;
                amplitudeX = crouchBobAmplitudeX;
                tiltAngle = 0f;
                break;
            default: // Walking
                frequency = walkBobFrequency;
                amplitudeY = walkBobAmplitudeY;
                amplitudeX = walkBobAmplitudeX;
                tiltAngle = walkTiltAngle;
                break;
        }
    }

    /// <summary>
    /// Yere iniş sarsıntısı.
    /// </summary>
    private void HandleLandingShake()
    {
        bool currentlyGrounded = playerController.IsGrounded;

        // Havadayken düşüş başlangıcını takip et
        if (!currentlyGrounded && _wasGrounded)
        {
            _fallStartY = transform.position.y;
        }

        // Yere iniş anı
        if (currentlyGrounded && !_wasGrounded)
        {
            float fallDistance = _fallStartY - transform.position.y;
            if (fallDistance > minFallDistanceForShake)
            {
                float normalizedFall = Mathf.Clamp01((fallDistance - minFallDistanceForShake) / 5f);
                _landingShakeAmount = normalizedFall * landingShakeIntensity;
                _landingShakeTimer = landingShakeDuration;
            }
        }

        _wasGrounded = currentlyGrounded;

        // Sarsıntı zamanlayıcısı
        if (_landingShakeTimer > 0f)
        {
            _landingShakeTimer -= Time.deltaTime;
            if (_landingShakeTimer <= 0f)
            {
                _landingShakeTimer = 0f;
                _landingShakeAmount = 0f;
            }
        }
    }

    /// <summary>
    /// Koşma ve Zoom (sağ tık) sırasında FOV değişimi.
    /// </summary>
    private void HandleFOV()
    {
        if (_camera == null) return;

        bool isZooming = weaponSystem != null && weaponSystem.IsZooming;
        float smoothSpeed = isZooming ? zoomFovSmoothSpeed : fovSmoothSpeed;

        if (isZooming)
        {
            _targetFOV = zoomFOV;
        }
        else if (playerController.IsSprinting)
        {
            _targetFOV = sprintFOV;
        }
        else
        {
            _targetFOV = normalFOV;
        }

        _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, _targetFOV, Time.deltaTime * smoothSpeed);
    }

    /// <summary>
    /// Tüm efektleri kameraya uygula.
    /// </summary>
    private void ApplyCameraTransform()
    {
        // --- Pozisyon ---
        Vector3 bobOffset = new Vector3(_currentBobOffsetX, _currentBobOffsetY, 0f);

        // İniş sarsıntısı offset
        Vector3 landingOffset = Vector3.zero;
        if (_landingShakeTimer > 0f)
        {
            float progress = _landingShakeTimer / landingShakeDuration;
            // Sönen sinüs sarsıntısı (damped oscillation)
            float shakeY = Mathf.Sin(progress * Mathf.PI * 4f) * _landingShakeAmount * progress;
            landingOffset = new Vector3(0f, shakeY, 0f);
        }

                // Çömelme kamera dikey ofseti
        float targetCrouchY = (playerController != null && playerController.IsCrouching) ? -crouchCameraYOffset : 0f;
        _currentCrouchYOffset = Mathf.Lerp(_currentCrouchYOffset, targetCrouchY, Time.deltaTime * crouchCameraSmoothSpeed);
        Vector3 crouchOffset = new Vector3(0f, _currentCrouchYOffset, 0f);

        transform.localPosition = _originalLocalPosition + bobOffset + landingOffset + crouchOffset;

        // --- Rotasyon ---
        float totalRoll = _currentTiltAngle;

        // İniş sarsıntısı rotasyonu
        if (_landingShakeTimer > 0f)
        {
            float progress = _landingShakeTimer / landingShakeDuration;
            float shakeRoll = Mathf.Sin(progress * Mathf.PI * 6f) * _landingShakeAmount * 15f * progress;
            totalRoll += shakeRoll;
        }

        transform.localRotation = Quaternion.Euler(_xRotation, 0f, totalRoll);
    }
}