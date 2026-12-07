using UnityEngine;

/// <summary>
/// AR1 (Automatic Rifle) ve FPS kolları için profesyonel prosedürel animasyon kontrolcüsü.
/// Sway (fare bakış salınımı), Bobbing (adım sarsıntısı), Recoil (ateş tepmesi),
/// Jump/Airborne eğilme, Crouch (çömelme offseti) ve Sprint (koşma pozisyonu).
/// </summary>
public class AR1WeaponAnimator : MonoBehaviour
{
    [Header("=== Referanslar ===")]
    [SerializeField] private FPSPlayerController playerController;
    [SerializeField] private FPSWeaponSystem weaponSystem;
    [SerializeField] private Animator animator;

    [Header("=== Temel Pozisyon & Rotasyon ===")]
    [SerializeField] private Vector3 defaultLocalPosition = new Vector3(0.0f, -0.05f, 0.25f);
    [SerializeField] private Vector3 defaultLocalRotation = Vector3.zero;

    [Header("=== Fare Sway (Silah Salınımı) ===")]
    [SerializeField] private float swayAmount = 1.8f;
    [SerializeField] private float maxSwayAmount = 5.0f;
    [SerializeField] private float swaySmooth = 8.0f;
    [SerializeField] private float swayRotationAmount = 2.5f;

    [Header("=== Ateş Tepmesi (Recoil Kick) ===")]
    [Tooltip("Geriye ve yukarıya tepme pozisyonu")]
    [SerializeField] private Vector3 recoilKickPosition = new Vector3(0f, 0.02f, -0.06f);
    [Tooltip("Namlu yukarı kalkma ve hafif sağa dönme açısı")]
    [SerializeField] private Vector3 recoilKickRotation = new Vector3(-4.5f, 1.2f, 0.8f);
    [SerializeField] private float recoilReturnSpeed = 16f;
    [SerializeField] private float recoilSnappiness = 25f;

    [Header("=== Hareket Bobbing (Adım Sallanımı) ===")]
    [SerializeField] private float walkBobSpeed = 9f;
    [SerializeField] private float walkBobAmountX = 0.008f;
    [SerializeField] private float walkBobAmountY = 0.012f;
    [SerializeField] private float sprintBobSpeed = 13f;
    [SerializeField] private float sprintBobAmountX = 0.015f;
    [SerializeField] private float sprintBobAmountY = 0.025f;

    [Header("=== Durum Pozisyon & Rotasyon Ofsetleri ===")]
    [Tooltip("Koşarken silahın aşağı-yana çekilmesi")]
    [SerializeField] private Vector3 sprintPositionOffset = new Vector3(0.04f, -0.07f, -0.03f);
    [SerializeField] private Vector3 sprintRotationOffset = new Vector3(-12f, 22f, -10f);

    [Tooltip("Çömelirken silah ofseti")]
    [SerializeField] private Vector3 crouchPositionOffset = new Vector3(0f, 0.015f, 0.02f);
    [SerializeField] private Vector3 crouchRotationOffset = new Vector3(-2f, 0f, 0f);

    [Tooltip("Zıplarken / havadayken silahın aşağı eğilmesi")]
    [SerializeField] private Vector3 jumpPositionOffset = new Vector3(0f, -0.04f, -0.02f);
    [SerializeField] private Vector3 jumpRotationOffset = new Vector3(6f, 0f, 0f);

    [SerializeField] private float stateTransitionSpeed = 9f;

    [Header("=== Zoom / Nişan (ADS) Ayarları ===")]
    [Tooltip("Sağ tık basılı tutulduğunda silahın ekstra konum ofseti")]
    [SerializeField] private Vector3 zoomPositionOffset = new Vector3(0f, 0.01f, -0.04f);
    [SerializeField] private Vector3 zoomRotationOffset = Vector3.zero;
    [SerializeField] private float zoomTransitionSpeed = 12f;
    [SerializeField, Range(0f, 1f)] private float zoomSwayMultiplier = 0.35f;
    [SerializeField, Range(0f, 1f)] private float zoomBobMultiplier = 0.35f;
    [SerializeField, Range(0.1f, 1f)] private float zoomRecoilMultiplier = 0.6f;

    [Tooltip("Pompalı tüfek kullanırken ekstra geri tepme çarpanı")]
    [SerializeField] private float shotgunRecoilMultiplier = 1.85f;

    [Tooltip("Tabanca kullanırken geri tepme çarpanı")]
    [SerializeField] private float pistolRecoilMultiplier = 0.75f;

    // Dahili Durum Değişkenleri
    private Vector3 _currentRecoilPos;
    private Vector3 _targetRecoilPos;
    private Vector3 _currentRecoilRot;
    private Vector3 _targetRecoilRot;

    private float _bobTimer;
    private Vector3 _currentBobPos;

    private Vector3 _swayPos;
    private Quaternion _swayRot;

    private Vector3 _statePosOffset;
    private Vector3 _stateRotOffset;

    private Vector3 _zoomPosOffset;
    private Vector3 _zoomRotOffset;
    private bool _hasIsAimingParam;
    private bool _hasDrawParam;
    private bool _hasPumpParam;

    // Animator Hashleri
    private static readonly int FireHash = Animator.StringToHash("Fire");
    private static readonly int ReloadHash = Animator.StringToHash("Reload");
    private static readonly int ReloadEmptyHash = Animator.StringToHash("ReloadEmpty");
    private static readonly int DrawHash = Animator.StringToHash("Draw");
    private static readonly int PumpHash = Animator.StringToHash("Pump");
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");
    private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
    private static readonly int IsAirborneHash = Animator.StringToHash("IsAirborne");
    private static readonly int IsAimingHash = Animator.StringToHash("IsAiming");

    private bool IsZooming => weaponSystem != null && weaponSystem.IsZooming;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (playerController == null) playerController = FindFirstObjectByType<FPSPlayerController>();
        if (weaponSystem == null) weaponSystem = FindFirstObjectByType<FPSWeaponSystem>();

        if (animator != null)
        {
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.nameHash == IsAimingHash) _hasIsAimingParam = true;
                else if (param.nameHash == DrawHash) _hasDrawParam = true;
                else if (param.nameHash == PumpHash) _hasPumpParam = true;
            }
        }
    }

    private void OnEnable()
    {
        // Silah açıldığında eski tepme ve ofsetleri sıfırla
        _currentRecoilPos = Vector3.zero;
        _targetRecoilPos = Vector3.zero;
        _currentRecoilRot = Vector3.zero;
        _targetRecoilRot = Vector3.zero;
        _zoomPosOffset = Vector3.zero;
        _zoomRotOffset = Vector3.zero;

        if (weaponSystem != null)
        {
            weaponSystem.OnShoot += OnWeaponFired;
            weaponSystem.OnReloadStart += OnWeaponReloadStarted;
            weaponSystem.OnReloadShell += OnWeaponReloadShell;
            weaponSystem.OnReloadPump += OnWeaponReloadPump;
        }

        if (animator != null && _hasDrawParam)
        {
            animator.SetTrigger(DrawHash);
        }
    }

    private void OnDisable()
    {
        if (weaponSystem != null)
        {
            weaponSystem.OnShoot -= OnWeaponFired;
            weaponSystem.OnReloadStart -= OnWeaponReloadStarted;
            weaponSystem.OnReloadShell -= OnWeaponReloadShell;
            weaponSystem.OnReloadPump -= OnWeaponReloadPump;
        }
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;

        HandleAnimatorParameters();
        HandleSway();
        HandleBobbing();
        HandleStateOffsets();
        HandleZoomOffsets();
        HandleRecoilRecovery();

        ApplyFinalTransform();
    }

    private void OnWeaponFired(int currentAmmo, int reserveAmmo, float spread)
    {
        // 1. Animator tetikle
        if (animator != null)
        {
            animator.SetTrigger(FireHash);
        }

        // 2. Prosedürel fiziksel geri tepme uygula
        float recoilMult = IsZooming ? zoomRecoilMultiplier : 1f;
        if (weaponSystem != null)
        {
            if (weaponSystem.IsShotgun)
                recoilMult *= shotgunRecoilMultiplier;
            else if (weaponSystem.IsPistol)
                recoilMult *= pistolRecoilMultiplier;
        }
        _targetRecoilPos += new Vector3(
            Random.Range(-recoilKickPosition.x * 0.5f, recoilKickPosition.x * 0.5f),
            recoilKickPosition.y,
            recoilKickPosition.z
        ) * recoilMult;

        _targetRecoilRot += new Vector3(
            recoilKickRotation.x,
            Random.Range(-recoilKickRotation.y, recoilKickRotation.y),
            Random.Range(-recoilKickRotation.z, recoilKickRotation.z)
        ) * recoilMult;
    }

    private void OnWeaponReloadStarted(float duration)
    {
        // Pompalı tüfek tek tek fişek animasyonunu OnWeaponReloadShell üzerinden tetikler
        if (weaponSystem != null && weaponSystem.IsShotgun) return;

        if (animator != null)
        {
            if (weaponSystem != null && weaponSystem.CurrentAmmo <= 0)
            {
                animator.SetTrigger(ReloadEmptyHash);
            }
            else
            {
                animator.SetTrigger(ReloadHash);
            }
        }
    }

    private void OnWeaponReloadShell()
    {
        if (animator != null)
        {
            animator.SetTrigger(ReloadHash);
        }
    }

    private void OnWeaponReloadPump()
    {
        if (animator != null && _hasPumpParam)
        {
            animator.SetTrigger(PumpHash);
        }
    }

    private void HandleAnimatorParameters()
    {
        if (animator == null || playerController == null) return;

        bool isGrounded = playerController.IsGrounded;
        bool isMoving = playerController.InputVector.magnitude > 0.1f && isGrounded;
        bool isRunning = playerController.IsSprinting && isMoving;
        bool isCrouching = playerController.IsCrouching;

        animator.SetBool(IsMovingHash, isMoving);
        animator.SetBool(IsRunningHash, isRunning);
        animator.SetBool(IsCrouchingHash, isCrouching);
        animator.SetBool(IsAirborneHash, !isGrounded);

        if (_hasIsAimingParam)
        {
            animator.SetBool(IsAimingHash, IsZooming);
        }
    }

    private void HandleSway()
    {
        float swayMult = IsZooming ? zoomSwayMultiplier : 1f;
        float mouseX = Input.GetAxisRaw("Mouse X") * swayAmount * swayMult;
        float mouseY = Input.GetAxisRaw("Mouse Y") * swayAmount * swayMult;

        mouseX = Mathf.Clamp(mouseX, -maxSwayAmount, maxSwayAmount);
        mouseY = Mathf.Clamp(mouseY, -maxSwayAmount, maxSwayAmount);

        Vector3 targetSwayPos = new Vector3(-mouseX * 0.005f, -mouseY * 0.005f, 0f);
        _swayPos = Vector3.Lerp(_swayPos, targetSwayPos, Time.deltaTime * swaySmooth);

        Quaternion targetSwayRot = Quaternion.Euler(
            mouseY * swayRotationAmount,
            -mouseX * swayRotationAmount,
            mouseX * swayRotationAmount * 0.7f
        );
        _swayRot = Quaternion.Slerp(_swayRot, targetSwayRot, Time.deltaTime * swaySmooth);
    }

    private void HandleBobbing()
    {
        if (playerController == null) return;

        bool isGrounded = playerController.IsGrounded;
        bool isMoving = playerController.InputVector.magnitude > 0.1f && isGrounded;

        if (isMoving)
        {
            float bobMult = IsZooming ? zoomBobMultiplier : 1f;
            float speed = playerController.IsSprinting ? sprintBobSpeed : walkBobSpeed;
            float amountX = (playerController.IsSprinting ? sprintBobAmountX : walkBobAmountX) * bobMult;
            float amountY = (playerController.IsSprinting ? sprintBobAmountY : walkBobAmountY) * bobMult;

            _bobTimer += Time.deltaTime * speed;
            float bobX = Mathf.Cos(_bobTimer * 0.5f) * amountX;
            float bobY = Mathf.Sin(_bobTimer) * amountY;

            _currentBobPos = Vector3.Lerp(_currentBobPos, new Vector3(bobX, bobY, 0f), Time.deltaTime * 10f);
        }
        else
        {
            _bobTimer = 0f;
            _currentBobPos = Vector3.Lerp(_currentBobPos, Vector3.zero, Time.deltaTime * 6f);
        }
    }

    private void HandleStateOffsets()
    {
        if (playerController == null) return;

        Vector3 targetPos = Vector3.zero;
        Vector3 targetRot = Vector3.zero;

        if (!playerController.IsGrounded)
        {
            // Zıplama / Havada kalma
            targetPos = jumpPositionOffset;
            targetRot = jumpRotationOffset;
        }
        else if (playerController.IsSprinting && playerController.InputVector.magnitude > 0.1f)
        {
            // Koşma
            targetPos = sprintPositionOffset;
            targetRot = sprintRotationOffset;
        }
        else if (playerController.IsCrouching)
        {
            // Çömelme
            targetPos = crouchPositionOffset;
            targetRot = crouchRotationOffset;
        }

        _statePosOffset = Vector3.Lerp(_statePosOffset, targetPos, Time.deltaTime * stateTransitionSpeed);
        _stateRotOffset = Vector3.Lerp(_stateRotOffset, targetRot, Time.deltaTime * stateTransitionSpeed);
    }

    private void HandleZoomOffsets()
    {
        Vector3 targetPos = IsZooming ? zoomPositionOffset : Vector3.zero;
        Vector3 targetRot = IsZooming ? zoomRotationOffset : Vector3.zero;

        _zoomPosOffset = Vector3.Lerp(_zoomPosOffset, targetPos, Time.deltaTime * zoomTransitionSpeed);
        _zoomRotOffset = Vector3.Lerp(_zoomRotOffset, targetRot, Time.deltaTime * zoomTransitionSpeed);
    }

    private void HandleRecoilRecovery()
    {
        // Hedef recoil sıfıra doğru toparlanır
        _targetRecoilPos = Vector3.Lerp(_targetRecoilPos, Vector3.zero, Time.deltaTime * recoilReturnSpeed);
        _targetRecoilRot = Vector3.Lerp(_targetRecoilRot, Vector3.zero, Time.deltaTime * recoilReturnSpeed);

        // Mevcut recoil hedefe doğru hızla fırlar (snappy)
        _currentRecoilPos = Vector3.Slerp(_currentRecoilPos, _targetRecoilPos, Time.deltaTime * recoilSnappiness);
        _currentRecoilRot = Vector3.Slerp(_currentRecoilRot, _targetRecoilRot, Time.deltaTime * recoilSnappiness);
    }

    private void ApplyFinalTransform()
    {
        // Nihai Yerel Pozisyon: Default + Sway + Bobbing + State Offset + Zoom + Recoil
        transform.localPosition = defaultLocalPosition + _swayPos + _currentBobPos + _statePosOffset + _zoomPosOffset + _currentRecoilPos;

        // Nihai Yerel Rotasyon: Default * Sway * StateRot * ZoomRot * Recoil
        Quaternion baseRot = Quaternion.Euler(defaultLocalRotation);
        Quaternion stateRot = Quaternion.Euler(_stateRotOffset);
        Quaternion zoomRot = Quaternion.Euler(_zoomRotOffset);
        Quaternion recoilRot = Quaternion.Euler(_currentRecoilRot);

        transform.localRotation = baseRot * _swayRot * stateRot * zoomRot * recoilRot;
    }
}
