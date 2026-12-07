using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Profesyonel FPS oyuncu hareket kontrolcüsü.
/// CharacterController tabanlı: yürüme, koşma, zıplama, yerçekimi, ivmelenme sistemi.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FPSPlayerController : MonoBehaviour
{
    [Header("=== Hareket Ayarları ===")]
    [Tooltip("Normal yürüme hızı (m/s)")]
    [SerializeField] private float walkSpeed = 5f;

    [Tooltip("Koşma hızı (m/s)")]
    [SerializeField] private float sprintSpeed = 9f;

    [Tooltip("Çömelme hızı (m/s)")]
    [SerializeField] private float crouchSpeed = 2.5f;

    [Tooltip("Zoom (nişan alma) sırasında yürüme hızı çarpanı")]
    [SerializeField, Range(0.4f, 1f)] private float zoomWalkSpeedMultiplier = 0.75f;

    [Tooltip("Hız değişim yumuşaklığı (düşük = daha yumuşak)")]
    [SerializeField] private float speedSmoothTime = 0.1f;

    [Header("=== Zıplama Ayarları ===")]
    [Tooltip("Zıplama yüksekliği (metre)")]
    [SerializeField] private float jumpHeight = 1.2f;

    [Tooltip("Yerçekimi çarpanı")]
    [SerializeField] private float gravity = -20f;

    [Tooltip("Yerde iken uygulanan sabit aşağı kuvvet")]
    [SerializeField] private float groundedDownForce = -2f;

        [Header("=== Düşme Hasarı Ayarları ===")]
    [Tooltip("Düşme hasarı aktif mi?")]
    [SerializeField] private bool enableFallDamage = true;

    [Tooltip("Hasar almaya başlamak için gereken minimum güvenli düşüş mesafesi (metre)")]
    [SerializeField] private float minFallDistance = 4.0f;

    [Tooltip("Öldürücü veya kritik hasar verecek maksimum düşüş mesafesi (metre)")]
    [SerializeField] private float fatalFallDistance = 15.0f;

    [Tooltip("Güvenli mesafeden sonra metre başına uygulanacak hasar miktarı")]
    [SerializeField] private float damagePerMeter = 12.0f;

    [Tooltip("Can sistemi referansı (boş bırakılırsa otomatik bulunur)")]
    [SerializeField] private FPSHealthSystem healthSystem;

    [Header("=== Havada Kontrol ===")]
    [Tooltip("Havadayken hareket kontrol çarpanı (0-1)")]
    [SerializeField, Range(0f, 1f)] private float airControlMultiplier = 0.4f;

    [Header("=== Çömelme Ayarları ===")]
    [Tooltip("Çömelme tuşu")]
    [SerializeField] private KeyCode crouchKey = KeyCode.LeftControl;

    [Tooltip("Normal karakter yüksekliği")]
    [SerializeField] private float standingHeight = 2f;

    [Tooltip("Çömelme karakter yüksekliği")]
    [SerializeField] private float crouchHeight = 0.9f;

    [Tooltip("Çömelme geçiş hızı")]
    [SerializeField] private float crouchSmoothSpeed = 10f;

    // ---- Durum Bilgileri (Public Read-Only) ----
    /// <summary>Oyuncunun mevcut hareket durumu.</summary>
    public MovementState CurrentState { get; private set; } = MovementState.Idle;

    /// <summary>Oyuncunun mevcut gerçek hızı (magnitude).</summary>
    public float CurrentSpeed { get; private set; }

    /// <summary>Oyuncu yerde mi?</summary>
    public bool IsGrounded { get; private set; }

    /// <summary>Oyuncu koşuyor mu?</summary>
    public bool IsSprinting { get; private set; }

    /// <summary>Oyuncu çömelmiş mi?</summary>
    public bool IsCrouching { get; private set; }

    /// <summary>Normalize edilmiş hareket girdisi (0-1 arası magnitude).</summary>
    public Vector2 InputVector { get; private set; }

    public enum MovementState
    {
        Idle,
        Walking,
        Sprinting,
        Crouching,
        Airborne
    }

    // ---- Dahili Değişkenler ----
    private CharacterController _controller;
    private FPSWeaponSystem _weaponSystem;
    private Vector3 _velocity;
    private Vector3 _currentMoveDirection;
    private float _currentSpeedRef; // SmoothDamp referansı
    private float _targetSpeed;
    private float _smoothedSpeed;
    private float _targetHeight;
    private Vector3 _lastGroundedPosition;
    private float _fallStartY;
    private bool _wasGrounded;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _weaponSystem = GetComponent<FPSWeaponSystem>();
        if (healthSystem == null) healthSystem = GetComponent<FPSHealthSystem>();
        if (GetComponent<FPSPlayerAudio>() == null) gameObject.AddComponent<FPSPlayerAudio>();
        if (FindAnyObjectByType<FPSDeathScreenController>() == null) gameObject.AddComponent<FPSDeathScreenController>();
        if (FindAnyObjectByType<FPSPauseMenuController>() == null) gameObject.AddComponent<FPSPauseMenuController>();
        _targetHeight = standingHeight;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;

        HandleGroundCheck();
        HandleInput();
        HandleCrouch();
        HandleMovement();
        HandleGravityAndJump();
        ApplyFinalMovement();
        UpdateState();
    }

    /// <summary>
    /// Yerde olma kontrolü.
    /// </summary>
    private void HandleGroundCheck()
    {
        _wasGrounded = IsGrounded;
        IsGrounded = _controller.isGrounded;

        // Yere yeni temas edildiğinde
        if (IsGrounded && !_wasGrounded)
        {
            OnLanded();
        }
        // Yerden ayrıldığında
        else if (!IsGrounded && _wasGrounded)
        {
            _fallStartY = transform.position.y;
        }
        else if (!IsGrounded)
        {
            // Eğer yukarı zıplanmışsa tepe noktasını güncelle
            if (transform.position.y > _fallStartY)
            {
                _fallStartY = transform.position.y;
            }
        }
    }

    /// <summary>
    /// Girdi okuma.
    /// </summary>
    private void HandleInput()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");
        InputVector = new Vector2(horizontal, vertical).normalized;

        // Koşma kontrolü: sadece ileri giderken, çömelmemişken ve zoom yapmıyorken koşulabilir
        bool isZooming = _weaponSystem != null && _weaponSystem.IsZooming;
        IsSprinting = Input.GetKey(KeyCode.LeftShift)
                      && vertical > 0.1f
                      && !IsCrouching
                      && !isZooming
                      && IsGrounded;
    }

    /// <summary>
    /// Çömelme işlemi.
    /// </summary>
        private void HandleCrouch()
    {
        // Tuşa basılı tutulduğu sürece eğil, bırakıldığında direkt ayağa kalk
        bool wantsToCrouch = Input.GetKey(crouchKey) && IsGrounded && !IsSprinting;
        IsCrouching = wantsToCrouch;

        _targetHeight = IsCrouching ? crouchHeight : standingHeight;
        float currentHeight = _controller.height;
        float newHeight = Mathf.Lerp(currentHeight, _targetHeight, Time.deltaTime * crouchSmoothSpeed);
        float heightDiff = newHeight - currentHeight;
        transform.position += new Vector3(0, heightDiff * 0.5f, 0);

        // Yükseklik değişimi kadar merkezi ayarla
        // heightDifference
        _controller.height = newHeight;
        _controller.center = new Vector3(0f, newHeight / 2f, 0f);
    }

    /// <summary>
    /// Yatay hareket hesaplama.
    /// </summary>
    private void HandleMovement()
    {
        // Hedef hız belirleme
        if (InputVector.magnitude < 0.01f)
        {
            _targetSpeed = 0f;
        }
        else if (IsCrouching)
        {
            _targetSpeed = crouchSpeed;
        }
        else if (IsSprinting)
        {
            _targetSpeed = sprintSpeed;
        }
        else
        {
            bool isZooming = _weaponSystem != null && _weaponSystem.IsZooming;
            _targetSpeed = isZooming ? walkSpeed * zoomWalkSpeedMultiplier : walkSpeed;
        }

        // Yumuşak hız geçişi
        _smoothedSpeed = Mathf.SmoothDamp(_smoothedSpeed, _targetSpeed, ref _currentSpeedRef, speedSmoothTime);
        CurrentSpeed = _smoothedSpeed;

        // Hareket yönü hesaplama (transform yönüne göre)
        Vector3 moveDir = (transform.right * InputVector.x + transform.forward * InputVector.y);

        // Havada kontrol azalt
        float controlMultiplier = IsGrounded ? 1f : airControlMultiplier;
        _currentMoveDirection = moveDir * (_smoothedSpeed * controlMultiplier);
    }

    /// <summary>
    /// Yerçekimi ve zıplama.
    /// </summary>
    private void HandleGravityAndJump()
    {
        if (IsGrounded && _velocity.y < 0f)
        {
            _velocity.y = groundedDownForce;
        }

        // Zıplama: yerde ve çömelme modunda değilken
        if (Input.GetButtonDown("Jump") && IsGrounded)
        {
            if (IsCrouching)
            {
                // Çömelme modundayken zıplamak yerine ayağa kalk
                IsCrouching = false;
            }
            else
            {
                // v = sqrt(2 * |gravity| * jumpHeight)
                _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
        }

        // Yerçekimi uygula
        _velocity.y += gravity * Time.deltaTime;
    }

    /// <summary>
    /// Tüm hareketi CharacterController üzerinden uygula.
    /// </summary>
    private void ApplyFinalMovement()
    {
        Vector3 finalMove = _currentMoveDirection + Vector3.up * _velocity.y;
        _controller.Move(finalMove * Time.deltaTime);
    }

    /// <summary>
    /// Hareket durumunu güncelle.
    /// </summary>
    private void UpdateState()
    {
        if (!IsGrounded)
        {
            CurrentState = MovementState.Airborne;
        }
        else if (InputVector.magnitude < 0.01f)
        {
            CurrentState = MovementState.Idle;
        }
        else if (IsCrouching)
        {
            CurrentState = MovementState.Crouching;
        }
        else if (IsSprinting)
        {
            CurrentState = MovementState.Sprinting;
        }
        else
        {
            CurrentState = MovementState.Walking;
        }
    }

    /// <summary>
    /// Yere inişte çağrılır.
    /// </summary>
    private void OnLanded()
    {
        // Düşüş mesafesini hesapla (tepe noktasından iniş noktasına olan dikey fark)
        float fallDistance = _fallStartY - transform.position.y;

        if (enableFallDamage && fallDistance > minFallDistance)
        {
            if (healthSystem != null)
            {
                // Hasar hesabı: Minimum mesafeyi aşan kısım üzerinden hasar
                float excessFall = fallDistance - minFallDistance;
                float calculatedDamage = excessFall * damagePerMeter;

                // Eğer fatal mesafeye ulaştıysa direkt ölümcül (veya 100) hasar ver
                if (fallDistance >= fatalFallDistance)
                {
                    calculatedDamage = Mathf.Max(calculatedDamage, healthSystem.MaxHealth);
                }

                healthSystem.TakeDamage(calculatedDamage);
                Debug.Log($"<color=red>[Fall Damage]</color> {fallDistance:F1}m yükseklikten düşüldü! {calculatedDamage:F1} hasar alındı.");
            }
        }
    }

    // ---- Hata Ayıklama ----
#if UNITY_EDITOR
    private void OnGUI()
    {
        if (!Application.isPlaying) return;

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = Color.white;

        float yPos = 10f;
        float lineHeight = 20f;

        GUI.Label(new Rect(10, yPos, 400, lineHeight), $"State: {CurrentState}", style);
        yPos += lineHeight;
        GUI.Label(new Rect(10, yPos, 400, lineHeight), $"Speed: {CurrentSpeed:F1} m/s", style);
        yPos += lineHeight;
        GUI.Label(new Rect(10, yPos, 400, lineHeight), $"Grounded: {IsGrounded}", style);
        yPos += lineHeight;
        GUI.Label(new Rect(10, yPos, 400, lineHeight), $"Crouching: {IsCrouching}", style);
    }
#endif
}