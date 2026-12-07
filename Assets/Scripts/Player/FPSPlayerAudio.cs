using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Profesyonel FPS Oyuncu Ses Yöneticisi (Footsteps, Jump, Land, Crouch, Hurt, Gunshot, Reload).
/// Rastgele pitch modülasyonu ile seslerin tekdüze olmasını engeller.
/// </summary>
public class FPSPlayerAudio : MonoBehaviour
{
    [Header("=== Sistem Referansları ===")]
    [SerializeField] private FPSPlayerController playerController;
    [SerializeField] private FPSHealthSystem healthSystem;
    [SerializeField] private FPSWeaponSystem weaponSystem;

    [Header("=== Audio Source Kanalları ===")]
    [SerializeField] private AudioSource footstepSource;
    [SerializeField] private AudioSource weaponSource;
    [SerializeField] private AudioSource playerBodySource;

    [Header("=== Ayak Sesleri (Footsteps) ===")]
    [SerializeField] private AudioClip[] footstepClips;
    [SerializeField] private float walkStepInterval = 0.5f;
    [SerializeField] private float sprintStepInterval = 0.32f;
    [SerializeField] private float crouchStepInterval = 0.7f;
    [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.65f;

    [Header("=== Çömelme Sesleri (Crouch) ===")]
    [SerializeField] private AudioClip crouchDownClip;
    [SerializeField] private AudioClip crouchUpClip;
    [SerializeField, Range(0f, 1f)] private float crouchVolume = 0.5f;

    [Header("=== İniş & Düşme Sesleri (Land / Fall) ===")]
    [SerializeField] private AudioClip landSoftClip;
    [SerializeField] private AudioClip landHardClip;
    [SerializeField, Range(0f, 1f)] private float landVolume = 0.8f;

    [Header("=== Hasar Sesleri (Hurt) ===")]
    [SerializeField] private AudioClip hurtClip;
    [SerializeField, Range(0f, 1f)] private float hurtVolume = 0.9f;

    [Header("=== Silah Sesleri (Weapon) ===")]
    [SerializeField] private AudioClip gunshotClip;
    [SerializeField] private AudioClip reloadClip;
    [SerializeField] private AudioClip shotgunFireClip;
    [SerializeField] private AudioClip shotgunShellLoadClip;
    [SerializeField] private AudioClip shotgunPumpClip;
    [SerializeField] private AudioClip pistolFireClip;
    [SerializeField] private AudioClip pistolReloadClip;
    [SerializeField, Range(0f, 1f)] private float gunshotVolume = 0.95f;
    [SerializeField, Range(0f, 1f)] private float reloadVolume = 0.85f;

    // Dahili Takip Değişkenleri
    private float _stepTimer;
    private bool _wasCrouching;
    private bool _wasGrounded;
    private float _fallApexY;

    private void Awake()
    {
        if (playerController == null) playerController = GetComponent<FPSPlayerController>();
        if (healthSystem == null) healthSystem = GetComponent<FPSHealthSystem>();
        if (weaponSystem == null) weaponSystem = GetComponent<FPSWeaponSystem>();

        SetupAudioSources();
        AutoLoadClipsIfNull();
    }

    private void AutoLoadClipsIfNull()
    {
        // Eğer Inspector'dan henüz atanmamışsa Resources/AssetDatabase mantığıyla otomatik yükle
        if (gunshotClip == null) gunshotClip = Resources.Load<AudioClip>("Audio/gunshot");
        if (reloadClip == null) reloadClip = Resources.Load<AudioClip>("Audio/reload");
        if (shotgunFireClip == null) shotgunFireClip = Resources.Load<AudioClip>("Audio/shotgun_fire");
        if (shotgunShellLoadClip == null) shotgunShellLoadClip = Resources.Load<AudioClip>("Audio/shotgun_shell_load");
        if (shotgunPumpClip == null) shotgunPumpClip = Resources.Load<AudioClip>("Audio/shotgun_pump");
        if (pistolFireClip == null) pistolFireClip = Resources.Load<AudioClip>("Audio/pistol_fire");
        if (pistolReloadClip == null) pistolReloadClip = Resources.Load<AudioClip>("Audio/pistol_reload");
        if (hurtClip == null) hurtClip = Resources.Load<AudioClip>("Audio/hurt");
        if (landSoftClip == null) landSoftClip = Resources.Load<AudioClip>("Audio/land_soft");
        if (landHardClip == null) landHardClip = Resources.Load<AudioClip>("Audio/land_hard");
        if (crouchDownClip == null) crouchDownClip = Resources.Load<AudioClip>("Audio/crouch_down");
        if (crouchUpClip == null) crouchUpClip = Resources.Load<AudioClip>("Audio/crouch_up");

        if (footstepClips == null || footstepClips.Length == 0)
        {
            var list = new System.Collections.Generic.List<AudioClip>();
            for (int i = 1; i <= 4; i++)
            {
                AudioClip c = Resources.Load<AudioClip>($"Audio/footstep_{i}");
                if (c != null) list.Add(c);
            }
            if (list.Count > 0) footstepClips = list.ToArray();
        }
    }

    private void SetupAudioSources()
    {
        if (footstepSource == null)
        {
            footstepSource = gameObject.AddComponent<AudioSource>();
            footstepSource.playOnAwake = false;
            footstepSource.spatialBlend = 0f; // 2D First Person
        }
        if (weaponSource == null)
        {
            weaponSource = gameObject.AddComponent<AudioSource>();
            weaponSource.playOnAwake = false;
            weaponSource.spatialBlend = 0f;
        }
        if (playerBodySource == null)
        {
            playerBodySource = gameObject.AddComponent<AudioSource>();
            playerBodySource.playOnAwake = false;
            playerBodySource.spatialBlend = 0f;
        }
    }

    private void OnEnable()
    {
        if (healthSystem != null)
        {
            healthSystem.OnHealthChanged += HandleHealthChanged;
        }
        if (weaponSystem != null)
        {
            weaponSystem.OnShoot += HandleWeaponShoot;
            weaponSystem.OnReloadStart += HandleWeaponReloadStart;
            weaponSystem.OnReloadShell += HandleShotgunShellLoad;
            weaponSystem.OnReloadPump += HandleShotgunPump;
            weaponSystem.OnWeaponSwitched += HandleWeaponSwitched;
        }
    }

    private void OnDisable()
    {
        if (healthSystem != null)
        {
            healthSystem.OnHealthChanged -= HandleHealthChanged;
        }
        if (weaponSystem != null)
        {
            weaponSystem.OnShoot -= HandleWeaponShoot;
            weaponSystem.OnReloadStart -= HandleWeaponReloadStart;
            weaponSystem.OnReloadShell -= HandleShotgunShellLoad;
            weaponSystem.OnReloadPump -= HandleShotgunPump;
            weaponSystem.OnWeaponSwitched -= HandleWeaponSwitched;
        }
    }

    private void Update()
    {
        HandleFootsteps();
        HandleCrouchAudio();
        HandleLandingAudio();
    }

    // --- AYAK SESLERİ (Adım Takibi) ---
    private void HandleFootsteps()
    {
        if (playerController == null || footstepClips == null || footstepClips.Length == 0) return;

        bool isMoving = playerController.IsGrounded && playerController.InputVector.magnitude > 0.1f;

        if (isMoving)
        {
            float currentInterval = walkStepInterval;
            if (playerController.IsSprinting) currentInterval = sprintStepInterval;
            else if (playerController.IsCrouching) currentInterval = crouchStepInterval;

            _stepTimer += Time.deltaTime;
            if (_stepTimer >= currentInterval)
            {
                _stepTimer = 0f;
                PlayRandomFootstep();
            }
        }
        else
        {
            _stepTimer = walkStepInterval * 0.75f; // İlk adım hemen tetiklensin
        }
    }

    private void PlayRandomFootstep()
    {
        AudioClip clip = footstepClips[Random.Range(0, footstepClips.Length)];
        if (clip != null && footstepSource != null)
        {
            footstepSource.pitch = Random.Range(0.92f, 1.08f);
            float vol = footstepVolume;
            if (playerController.IsSprinting) vol = Mathf.Min(1f, footstepVolume * 1.25f);
            else if (playerController.IsCrouching) vol = footstepVolume * 0.6f;

            footstepSource.PlayOneShot(clip, vol);
        }
    }

    // --- ÇÖMELME SESİ ---
    private void HandleCrouchAudio()
    {
        if (playerController == null) return;

        if (playerController.IsCrouching != _wasCrouching && playerController.IsGrounded)
        {
            AudioClip clip = playerController.IsCrouching ? crouchDownClip : crouchUpClip;
            if (clip != null && playerBodySource != null)
            {
                playerBodySource.pitch = Random.Range(0.95f, 1.05f);
                playerBodySource.PlayOneShot(clip, crouchVolume);
            }
        }

        _wasCrouching = playerController.IsCrouching;
    }

    // --- İNİŞ & DÜŞME SESİ ---
    private void HandleLandingAudio()
    {
        if (playerController == null) return;

        bool isGrounded = playerController.IsGrounded;

        if (!isGrounded && _wasGrounded)
        {
            _fallApexY = transform.position.y;
        }
        else if (!isGrounded)
        {
            if (transform.position.y > _fallApexY) _fallApexY = transform.position.y;
        }
        else if (isGrounded && !_wasGrounded)
        {
            // Yere temas anı
            float fallDist = _fallApexY - transform.position.y;
            if (fallDist > 1.2f)
            {
                bool isHard = fallDist > 3.8f;
                AudioClip clip = isHard ? landHardClip : landSoftClip;
                if (clip != null && playerBodySource != null)
                {
                    playerBodySource.pitch = Random.Range(0.92f, 1.05f);
                    playerBodySource.PlayOneShot(clip, isHard ? landVolume : landVolume * 0.7f);
                }
            }
        }

        _wasGrounded = isGrounded;
    }

    // --- HASAR ALMA SESİ ---
    private void HandleHealthChanged(float current, float max, float delta)
    {
        if (delta < 0f && hurtClip != null && playerBodySource != null)
        {
            playerBodySource.pitch = Random.Range(0.95f, 1.05f);
            playerBodySource.PlayOneShot(hurtClip, hurtVolume);
        }
    }

    // --- ATEŞ ETME SESİ ---
    private void HandleWeaponShoot(int curAmmo, int resAmmo, float spread)
    {
        if (weaponSource == null) return;

        AudioClip clip = gunshotClip;
        if (weaponSystem != null)
        {
            if (weaponSystem.IsShotgun && shotgunFireClip != null)
                clip = shotgunFireClip;
            else if (weaponSystem.IsPistol && pistolFireClip != null)
                clip = pistolFireClip;
        }

        if (clip != null)
        {
            weaponSource.pitch = Random.Range(0.96f, 1.04f); // Hafif mekanik varyasyon
            weaponSource.PlayOneShot(clip, gunshotVolume);
        }
    }

    // --- ŞARJÖR YENİLEME SESİ ---
    private void HandleWeaponReloadStart(float duration)
    {
        // Pompalı tüfek sesleri fişek başına HandleShotgunShellLoad ile çalınır
        if (weaponSystem != null && weaponSystem.IsShotgun) return;

        AudioClip clip = (weaponSystem != null && weaponSystem.IsPistol && pistolReloadClip != null)
            ? pistolReloadClip
            : reloadClip;

        if (clip != null && weaponSource != null)
        {
            weaponSource.pitch = 1.0f;
            weaponSource.PlayOneShot(clip, reloadVolume);
        }
    }

    private void HandleShotgunShellLoad()
    {
        if (shotgunShellLoadClip != null && weaponSource != null)
        {
            weaponSource.pitch = Random.Range(0.95f, 1.05f);
            weaponSource.PlayOneShot(shotgunShellLoadClip, reloadVolume);
        }
    }

    private void HandleShotgunPump()
    {
        if (shotgunPumpClip != null && weaponSource != null)
        {
            weaponSource.pitch = Random.Range(0.97f, 1.03f);
            weaponSource.PlayOneShot(shotgunPumpClip, reloadVolume);
        }
    }

    private void HandleWeaponSwitched(int slotIndex, FPSWeaponSystem.WeaponSlotConfig weapon)
    {
        if (weaponSource != null && shotgunShellLoadClip != null)
        {
            weaponSource.pitch = slotIndex == 1 ? 0.9f : 1.15f;
            weaponSource.PlayOneShot(shotgunShellLoadClip, 0.55f);
        }
    }
}
