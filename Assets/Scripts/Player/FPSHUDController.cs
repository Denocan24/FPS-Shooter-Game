using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using TMPro;

/// <summary>
/// Profesyonel FPS HUD Yöneticisi.
/// Can Barı (hasar sönümleme ve dolma animasyonları),
/// Dinamik 4 parçalı Crosshair (ateş ettikçe genişleyen, yumuşakça toparlanan),
/// Cephanelik Barı (atış kick animasyonu, reload çemberi/barı ve kritik mermi uyarıları).
/// </summary>
public class FPSHUDController : MonoBehaviour
{
    [Header("=== Sistem Referansları ===")]
    [SerializeField] private FPSHealthSystem healthSystem;
    [SerializeField] private FPSWeaponSystem weaponSystem;

    [Header("=== Can Barı Elemanları ===")]
    [Tooltip("Ön plandaki anlık can barı (yeşil/cyan dolgu)")]
    [SerializeField] private Image healthFillPrimary;

    [Tooltip("Arka plandaki gecikmeli sönen can barı (kırmızı/beyaz hasar izi - damage catch-up)")]
    [SerializeField] private Image healthFillDamageGhost;

    [Tooltip("Can miktarını gösteren metin")]
    [SerializeField] private TextMeshProUGUI healthText;

    [Tooltip("Hasar alındığında ekran kenarlarında parlayan kırmızı panel")]
    [SerializeField] private CanvasGroup damageVignette;

    [Header("=== Can Barı Animasyon Ayarları ===")]
    [SerializeField] private float damageGhostDelay = 0.4f;
    [SerializeField] private float damageGhostSpeed = 2f;
    [SerializeField] private Color fullHealthColor = new Color(0.1f, 0.9f, 0.5f, 1f);
    [SerializeField] private Color lowHealthColor = new Color(0.95f, 0.2f, 0.2f, 1f);

    [Header("=== Crosshair Elemanları (4 Parça) ===")]
    [SerializeField] private RectTransform crossTop;
    [SerializeField] private RectTransform crossBottom;
    [SerializeField] private RectTransform crossLeft;
    [SerializeField] private RectTransform crossRight;
    [SerializeField] private Image crossDot; // Merkez nokta

    [Header("=== Crosshair Animasyon Ayarları ===")]
    [Tooltip("Normal durma mesafesi")]
    [SerializeField] private float crosshairBaseDistance = 12f;

    [Tooltip("Toparlanma (damping) hızı")]
    [SerializeField] private float crosshairReturnSpeed = 15f;

    [Tooltip("Zoom (nişan alma) sırasında crosshair mesafe çarpanı")]
    [SerializeField, Range(0.2f, 1f)] private float zoomCrosshairMultiplier = 0.55f;

    [Tooltip("Pompalı tüfek seçiliyken crosshair genişlik çarpanı")]
    [SerializeField] private float shotgunCrosshairMultiplier = 1.6f;

    [Tooltip("Tabanca seçiliyken crosshair genişlik çarpanı")]
    [SerializeField] private float pistolCrosshairMultiplier = 0.8f;

    [Tooltip("Atış anında crosshair parlaması")]
    [SerializeField] private Color crosshairNormalColor = new Color(1f, 1f, 1f, 0.85f);
    [SerializeField] private Color crosshairFireColor = new Color(0.2f, 0.85f, 1f, 1f);

    [Header("=== Cephane Elemanları ===")]
    [SerializeField] private TextMeshProUGUI currentAmmoText;
    [SerializeField] private TextMeshProUGUI reserveAmmoText;
    [SerializeField] private TextMeshProUGUI weaponNameText;
    [SerializeField] private RectTransform ammoContainer; // Punch / recoil ölçeklemesi için
    [SerializeField] private Image reloadProgressBar;
    [SerializeField] private CanvasGroup reloadGroup;
    [SerializeField] private TextMeshProUGUI lowAmmoWarningText;

    [Header("=== Cephane Renk & Efekt Ayarları ===")]
    [SerializeField] private Color ammoNormalColor = Color.white;
    [SerializeField] private Color ammoLowColor = new Color(1f, 0.35f, 0.2f);
    [SerializeField] private Color ammoEmptyColor = new Color(0.9f, 0.1f, 0.1f);

    // Dahili durum değişkenleri
    private Coroutine _ghostHealthCoroutine;
    private Coroutine _vignetteCoroutine;
    private Coroutine _ammoPunchCoroutine;
    private Coroutine _reloadProgressCoroutine;

    private float _currentCrosshairSpread;
    private Vector3 _originalAmmoContainerScale = Vector3.one;
    private Image[] _crosshairImages;

    private void Awake()
    {
        // Otomatik referans bulma
        if (healthSystem == null) healthSystem = FindFirstObjectByType<FPSHealthSystem>();
        if (weaponSystem == null) weaponSystem = FindFirstObjectByType<FPSWeaponSystem>();

        if (ammoContainer != null)
        {
            _originalAmmoContainerScale = ammoContainer.localScale;
        }

        // Crosshair image bileşenlerini topla
        var list = new System.Collections.Generic.List<Image>();
        if (crossTop) list.Add(crossTop.GetComponent<Image>());
        if (crossBottom) list.Add(crossBottom.GetComponent<Image>());
        if (crossLeft) list.Add(crossLeft.GetComponent<Image>());
        if (crossRight) list.Add(crossRight.GetComponent<Image>());
        if (crossDot) list.Add(crossDot);
        _crosshairImages = list.ToArray();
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
            weaponSystem.OnReloadStart += HandleReloadStart;
            weaponSystem.OnReloadComplete += HandleReloadComplete;
            weaponSystem.OnAmmoChanged += HandleAmmoChanged;
            weaponSystem.OnDryFire += HandleDryFire;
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
            weaponSystem.OnReloadStart -= HandleReloadStart;
            weaponSystem.OnReloadComplete -= HandleReloadComplete;
            weaponSystem.OnAmmoChanged -= HandleAmmoChanged;
            weaponSystem.OnDryFire -= HandleDryFire;
            weaponSystem.OnWeaponSwitched -= HandleWeaponSwitched;
        }
    }

    private void Start()
    {
        if (reloadGroup != null) reloadGroup.alpha = 0f;
        if (damageVignette != null) damageVignette.alpha = 0f;
        if (lowAmmoWarningText != null) lowAmmoWarningText.gameObject.SetActive(false);

        EnsureWeaponNameLabel();
        if (weaponSystem != null && weaponSystem.CurrentWeapon != null)
        {
            HandleWeaponSwitched(weaponSystem.CurrentWeaponIndex, weaponSystem.CurrentWeapon);
            HandleAmmoChanged(weaponSystem.CurrentAmmo, weaponSystem.ReserveAmmo);
        }

        _currentCrosshairSpread = crosshairBaseDistance;
        UpdateCrosshairPositions(_currentCrosshairSpread);
    }

    private void EnsureWeaponNameLabel()
    {
        if (weaponNameText != null || ammoContainer == null) return;

        GameObject labelGO = new GameObject("Weapon_Name_Text", typeof(RectTransform));
        labelGO.transform.SetParent(ammoContainer, false);

        RectTransform rt = labelGO.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(0f, 18f);
        rt.sizeDelta = new Vector2(0f, 26f);

        weaponNameText = labelGO.AddComponent<TextMeshProUGUI>();
        weaponNameText.fontSize = 18f;
        weaponNameText.fontStyle = FontStyles.Bold;
        weaponNameText.alignment = TextAlignmentOptions.MidlineRight;
        weaponNameText.color = new Color(0.8f, 0.9f, 1f, 0.9f);
    }

    private void Update()
    {
        UpdateCrosshairAnimation();
    }

    #region --- CAN BARI VE HASAR ANİMASYONLARI ---

    private void HandleHealthChanged(float current, float max, float delta)
    {
        float targetFill = max > 0 ? Mathf.Clamp01(current / max) : 0f;

        if (healthText != null)
        {
            healthText.text = Mathf.CeilToInt(current).ToString();
        }

        if (healthFillPrimary != null)
        {
            healthFillPrimary.fillAmount = targetFill;
            healthFillPrimary.color = Color.Lerp(lowHealthColor, fullHealthColor, targetFill);
        }

        // Hasar mı alındı yoksa iyileşme mi?
        if (delta < 0)
        {
            // Hasar izi (Damage Ghost) animasyonu
            if (_ghostHealthCoroutine != null) StopCoroutine(_ghostHealthCoroutine);
            _ghostHealthCoroutine = StartCoroutine(AnimateGhostHealth(targetFill));

            // Ekran hasar flaşı (Vignette)
            if (damageVignette != null)
            {
                if (_vignetteCoroutine != null) StopCoroutine(_vignetteCoroutine);
                _vignetteCoroutine = StartCoroutine(AnimateDamageVignette(Mathf.Clamp01(Mathf.Abs(delta) / 40f)));
            }
        }
        else
        {
            // İyileşmede ghost anında eşitlenir
            if (healthFillDamageGhost != null)
            {
                healthFillDamageGhost.fillAmount = targetFill;
            }
        }
    }

    private IEnumerator AnimateGhostHealth(float targetFill)
    {
        yield return new WaitForSeconds(damageGhostDelay);

        if (healthFillDamageGhost != null)
        {
            while (healthFillDamageGhost.fillAmount > targetFill)
            {
                healthFillDamageGhost.fillAmount = Mathf.MoveTowards(
                    healthFillDamageGhost.fillAmount,
                    targetFill,
                    damageGhostSpeed * Time.deltaTime
                );
                yield return null;
            }
            healthFillDamageGhost.fillAmount = targetFill;
        }
    }

    private IEnumerator AnimateDamageVignette(float intensity)
    {
        float startAlpha = Mathf.Max(0.35f, intensity);
        damageVignette.alpha = startAlpha;

        while (damageVignette.alpha > 0f)
        {
            damageVignette.alpha = Mathf.MoveTowards(damageVignette.alpha, 0f, Time.deltaTime * 2.5f);
            yield return null;
        }
    }

    #endregion

    #region --- DİNAMİK CROSSHAIR ANİMASYONU ---

    private void HandleWeaponShoot(int curAmmo, int resAmmo, float spreadAmount)
    {
        _currentCrosshairSpread += spreadAmount;
        _currentCrosshairSpread = Mathf.Min(_currentCrosshairSpread, 110f);

        // Atışta crosshair parlasın
        SetCrosshairColor(crosshairFireColor);
    }

    private void UpdateCrosshairAnimation()
    {
        float targetBaseDistance = crosshairBaseDistance;
        if (weaponSystem != null)
        {
            if (weaponSystem.IsShotgun)
                targetBaseDistance *= shotgunCrosshairMultiplier;
            else if (weaponSystem.IsPistol)
                targetBaseDistance *= pistolCrosshairMultiplier;

            if (weaponSystem.IsZooming)
                targetBaseDistance *= zoomCrosshairMultiplier;
        }

        // Merkeze doğru yumuşak geri toplanma
        _currentCrosshairSpread = Mathf.Lerp(
            _currentCrosshairSpread,
            targetBaseDistance,
            Time.deltaTime * crosshairReturnSpeed
        );

        UpdateCrosshairPositions(_currentCrosshairSpread);

        // Rengi normale doğru yumuşat
        if (_crosshairImages != null && _crosshairImages.Length > 0)
        {
            Color cur = _crosshairImages[0].color;
            Color next = Color.Lerp(cur, crosshairNormalColor, Time.deltaTime * 10f);
            SetCrosshairColor(next);
        }
    }

    private void UpdateCrosshairPositions(float dist)
    {
        if (crossTop) crossTop.anchoredPosition = new Vector2(0, dist);
        if (crossBottom) crossBottom.anchoredPosition = new Vector2(0, -dist);
        if (crossLeft) crossLeft.anchoredPosition = new Vector2(-dist, 0);
        if (crossRight) crossRight.anchoredPosition = new Vector2(dist, 0);
    }

    private void SetCrosshairColor(Color col)
    {
        if (_crosshairImages == null) return;
        for (int i = 0; i < _crosshairImages.Length; i++)
        {
            if (_crosshairImages[i] != null)
                _crosshairImages[i].color = col;
        }
    }

    #endregion

    #region --- CEPHANELİK VE RELOAD ANİMASYONU ---

    private void HandleAmmoChanged(int current, int reserve)
    {
        if (currentAmmoText != null)
        {
            currentAmmoText.text = current.ToString("00");

            if (current <= 0)
                currentAmmoText.color = ammoEmptyColor;
            else if (weaponSystem != null && current <= weaponSystem.MagazineSize * 0.25f)
                currentAmmoText.color = ammoLowColor;
            else
                currentAmmoText.color = ammoNormalColor;
        }

        if (reserveAmmoText != null)
        {
            reserveAmmoText.text = $"/ {reserve:000}";
        }

        if (lowAmmoWarningText != null && weaponSystem != null)
        {
            lowAmmoWarningText.gameObject.SetActive(current <= weaponSystem.MagazineSize * 0.25f && current > 0);
        }
    }

    private void HandleDryFire()
    {
        // Mermi yokken tıklandığında panel kırmızı titrer
        if (_ammoPunchCoroutine != null) StopCoroutine(_ammoPunchCoroutine);
        _ammoPunchCoroutine = StartCoroutine(AnimateAmmoDryFirePunch());
    }

    private void HandleWeaponSwitched(int slotIndex, FPSWeaponSystem.WeaponSlotConfig weapon)
    {
        if (weaponNameText != null && weapon != null)
        {
            weaponNameText.text = $"[{slotIndex + 1}] {weapon.weaponName.ToUpperInvariant()}";
        }
    }

    private void HandleReloadStart(float duration)
    {
        if (_reloadProgressCoroutine != null) StopCoroutine(_reloadProgressCoroutine);
        _reloadProgressCoroutine = StartCoroutine(AnimateReloadRoutine(duration));
    }

    private void HandleReloadComplete(int current, int reserve)
    {
        if (_reloadProgressCoroutine != null)
        {
            StopCoroutine(_reloadProgressCoroutine);
            _reloadProgressCoroutine = null;
        }
        if (reloadGroup != null) reloadGroup.alpha = 0f;
    }

    private IEnumerator AnimateReloadRoutine(float duration)
    {
        if (reloadGroup != null) reloadGroup.alpha = 1f;
        if (reloadProgressBar != null) reloadProgressBar.fillAmount = 0f;

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            if (reloadProgressBar != null)
            {
                reloadProgressBar.fillAmount = Mathf.Clamp01(timer / duration);
            }
            yield return null;
        }

        if (reloadGroup != null) reloadGroup.alpha = 0f;
    }

    private IEnumerator AnimateAmmoDryFirePunch()
    {
        if (ammoContainer == null) yield break;

        // Hafifçe sola-sağa sallanma
        Vector3 startPos = ammoContainer.anchoredPosition3D;
        for (int i = 0; i < 4; i++)
        {
            ammoContainer.anchoredPosition3D = startPos + new Vector3(Random.Range(-8f, 8f), 0f, 0f);
            yield return new WaitForSeconds(0.03f);
        }
        ammoContainer.anchoredPosition3D = startPos;
    }

    #endregion
}