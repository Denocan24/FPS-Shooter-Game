using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Çoklu FPS Silah Sistemi:
/// 1 Tuşu -> AK-47 (Otomatik Tüfek: seri atış, 30'luk şarjör, tekli mermi)
/// 2 Tuşu -> Pompalı Tüfek (Shotgun: yarı otomatik pompalı, 8 saçmalı yayılım, tek tek fişek doldurma)
/// 3 Tuşu -> Tabanca (Pistol: yarı otomatik hızlı tetik, 15'lik şarjör, çevik nişan)
/// Sağ Tık -> Nişan Alma (Zoom / ADS)
/// </summary>
public class FPSWeaponSystem : MonoBehaviour
{
    public enum WeaponType
    {
        AutomaticRifle,
        Shotgun,
        Pistol
    }

    [System.Serializable]
    public class WeaponSlotConfig
    {
        [Tooltip("Silah adı (UI ve debug için)")]
        public string weaponName = "AK-47";

        [Tooltip("Silah mekaniği türü")]
        public WeaponType weaponType = WeaponType.AutomaticRifle;

        [Tooltip("Sahnede açılıp kapatılacak el + silah modeli")]
        public GameObject weaponModelObject;

        [Header("--- Mühimmat ---")]
        public int magazineSize = 30;
        public int maxReserveAmmo = 120;

        [Header("--- Atış ---")]
        [Tooltip("Saniyede atış sayısı (AK-47: 10, Pompalı: 1.15)")]
        public float fireRate = 10f;

        [Tooltip("Basılı tutunca seri atış yapar mı?")]
        public bool isAutomatic = true;

        [Tooltip("Tek atışta çıkan saçma/mermi sayısı (AK-47: 1, Pompalı: 8)")]
        public int pelletsPerShot = 1;

        [Tooltip("Saçılma koni açısı (derece)")]
        public float pelletSpreadAngle = 0f;

        [Tooltip("Zoom yaparken saçılma çarpanı")]
        [Range(0.1f, 1f)] public float zoomPelletSpreadMultiplier = 0.65f;

        [Tooltip("Mermi menzili (metre)")]
        public float weaponRange = 150f;

        [Tooltip("Atış başına crosshair genişleme miktarı")]
        public float crosshairSpreadAmount = 25f;

        [Header("--- Şarjör / Fişek Yenileme ---")]
        [Tooltip("True ise fişekler tek tek doldurulur (Pompalı tüfek gibi)")]
        public bool isShellByShellReload = false;

        [Tooltip("Normal silahta tam şarjör süresi; tek tek doldurmada fişek başına süre")]
        public float reloadTime = 1.8f;

        [Tooltip("Pompalı doldurma bittiğinde kurma kolu çekme süresi")]
        public float pumpFinishTime = 0.38f;
    }

    [Header("=== Silah Slotları (1: AK-47, 2: Pompalı, 3: Tabanca) ===")]
    [SerializeField] private List<WeaponSlotConfig> weapons = new List<WeaponSlotConfig>();

    [Tooltip("Silah değiştirme geçiş bekleme süresi (saniye)")]
    [SerializeField] private float switchCooldown = 0.35f;

    [Header("=== Atış & İsabet (Raycast) Ayarları ===")]
    [Tooltip("Atış ışınının çıkacağı kamera (boşsa Main Camera otomatik bulunur)")]
    [SerializeField] private Camera shootCamera;

    [Tooltip("Merminin çarpacağı katmanlar")]
    [SerializeField] private LayerMask hitLayerMask = ~0;

    [Header("=== Nişan Alma (Zoom / ADS) Ayarları ===")]
    [Tooltip("Sağ fare tuşuna basılı tutulduğunda zoom/nişan alma aktif olsun mu?")]
    [SerializeField] private bool allowZoom = true;

    [Tooltip("Şarjör yenileme sırasında zoom iptal edilsin mi?")]
    [SerializeField] private bool cancelZoomOnReload = true;

    [Tooltip("Zoom yaparken atışta crosshair genişleme çarpanı")]
    [SerializeField, Range(0.1f, 1f)] private float zoomSpreadMultiplier = 0.5f;

    [Header("=== Otomatik Şarjör Değiştirme ===")]
    [Tooltip("Tüm silahlarda şarjör 0'a düştüğünde otomatik olarak şarjör yenilensin mi?")]
    [SerializeField] private bool autoReloadOnEmpty = true;

    [Tooltip("Son atıştan sonra otomatik şarjör değişiminin başlaması için kısa gecikme (saniye)")]
    [SerializeField] private float autoReloadDelay = 0.22f;

    // ---- Public Durum Bilgileri ----
    public int CurrentWeaponIndex { get; private set; }
    public WeaponSlotConfig CurrentWeapon =>
        (weapons != null && CurrentWeaponIndex >= 0 && CurrentWeaponIndex < weapons.Count)
            ? weapons[CurrentWeaponIndex]
            : null;

    public bool IsShotgun => CurrentWeapon != null && CurrentWeapon.weaponType == WeaponType.Shotgun;
    public bool IsPistol => CurrentWeapon != null && CurrentWeapon.weaponType == WeaponType.Pistol;

    public int CurrentAmmo
    {
        get => (_ammoInMag != null && CurrentWeaponIndex < _ammoInMag.Length) ? _ammoInMag[CurrentWeaponIndex] : 0;
        private set
        {
            if (_ammoInMag != null && CurrentWeaponIndex < _ammoInMag.Length)
                _ammoInMag[CurrentWeaponIndex] = value;
        }
    }

    public int ReserveAmmo
    {
        get => (_ammoReserve != null && CurrentWeaponIndex < _ammoReserve.Length) ? _ammoReserve[CurrentWeaponIndex] : 0;
        private set
        {
            if (_ammoReserve != null && CurrentWeaponIndex < _ammoReserve.Length)
                _ammoReserve[CurrentWeaponIndex] = value;
        }
    }

    public int MagazineSize => CurrentWeapon != null ? CurrentWeapon.magazineSize : 30;
    public bool IsReloading { get; private set; }
    public bool IsZooming { get; private set; }
    public bool CanShoot => CurrentWeapon != null && !IsReloading && _nextFireTime <= Time.time && CurrentAmmo > 0;

    // ---- Events ----
    /// <summary>Ateş edildiğinde tetiklenir (kalan mermi, yedek mermi, crosshair saçılımı)</summary>
    public event Action<int, int, float> OnShoot;

    /// <summary>Şarjör yenileme başladığında tetiklenir (toplam tahmini süre)</summary>
    public event Action<float> OnReloadStart;

    /// <summary>Pompalı tüfekte her bir fişek sürüldüğünde tetiklenir</summary>
    public event Action OnReloadShell;

    /// <summary>Pompalı tüfek doldurma bittiğinde kurma kolu çekilirken tetiklenir</summary>
    public event Action OnReloadPump;

    /// <summary>Şarjör yenileme bittiğinde tetiklenir (yeni mermi, yedek mermi)</summary>
    public event Action<int, int> OnReloadComplete;

    /// <summary>Mermi veya yedek mermi değiştiğinde tetiklenir</summary>
    public event Action<int, int> OnAmmoChanged;

    /// <summary>Mermi bittiğinde tıklandığında (kuru tetik)</summary>
    public event Action OnDryFire;

    /// <summary>Mermi ilk nesneye temas ettiğinde tetiklenir</summary>
    public event Action<RaycastHit> OnBulletHit;

    /// <summary>Zoom (nişan alma) durumu değiştiğinde tetiklenir</summary>
    public event Action<bool> OnZoomChanged;

    /// <summary>Silah değiştirildiğinde tetiklenir (slot index, silah konfigürasyonu)</summary>
    public event Action<int, WeaponSlotConfig> OnWeaponSwitched;

    // ---- Dahili Değişkenler ----
    private int[] _ammoInMag;
    private int[] _ammoReserve;
    private float _nextFireTime;
    private Coroutine _reloadCoroutine;
    private Coroutine _autoReloadCoroutine;

    private void Awake()
    {
        if (shootCamera == null) shootCamera = Camera.main;
        if (shootCamera == null) shootCamera = GetComponentInChildren<Camera>();

        if (GetComponent<FPSBulletImpact>() == null && FindAnyObjectByType<FPSBulletImpact>() == null)
        {
            gameObject.AddComponent<FPSBulletImpact>();
        }

        EnsureDefaultWeapons();
        InitializeAmmoPools();
    }

    private void Start()
    {
        EquipWeapon(0, true);
    }

    private void OnDisable()
    {
        CancelAutoReload();
        SetZoomState(false);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
        {
            SetZoomState(false);
            return;
        }
        HandleInput();
    }

    private void EnsureDefaultWeapons()
    {
        if (weapons == null) weapons = new List<WeaponSlotConfig>();

        if (weapons.Count == 0)
        {
            weapons.Add(new WeaponSlotConfig
            {
                weaponName = "AK-47",
                weaponType = WeaponType.AutomaticRifle,
                magazineSize = 30,
                maxReserveAmmo = 120,
                fireRate = 10f,
                isAutomatic = true,
                pelletsPerShot = 1,
                pelletSpreadAngle = 0f,
                zoomPelletSpreadMultiplier = 0.5f,
                weaponRange = 150f,
                crosshairSpreadAmount = 25f,
                isShellByShellReload = false,
                reloadTime = 1.8f,
                pumpFinishTime = 0f
            });

            weapons.Add(new WeaponSlotConfig
            {
                weaponName = "Shotgun",
                weaponType = WeaponType.Shotgun,
                magazineSize = 8,
                maxReserveAmmo = 32,
                fireRate = 1.15f,
                isAutomatic = false,
                pelletsPerShot = 8,
                pelletSpreadAngle = 5.5f,
                zoomPelletSpreadMultiplier = 0.65f,
                weaponRange = 65f,
                crosshairSpreadAmount = 55f,
                isShellByShellReload = true,
                reloadTime = 0.55f,
                pumpFinishTime = 0.38f
            });
        }

        // Eksik slotlar varsa varsayılan olarak tamamla (örn. 3. slot Tabanca)
        if (weapons.Count < 3)
        {
            weapons.Add(new WeaponSlotConfig
            {
                weaponName = "Pistol",
                weaponType = WeaponType.Pistol,
                magazineSize = 15,
                maxReserveAmmo = 75,
                fireRate = 6.5f,
                isAutomatic = false,
                pelletsPerShot = 1,
                pelletSpreadAngle = 0f,
                zoomPelletSpreadMultiplier = 0.5f,
                weaponRange = 110f,
                crosshairSpreadAmount = 18f,
                isShellByShellReload = false,
                reloadTime = 1.67f,
                pumpFinishTime = 0f
            });
        }

        // Eksik model referanslarını WeaponHolder altından otomatik bul
        Transform holder = FindWeaponHolder();
        if (holder != null)
        {
            if (weapons.Count > 0 && weapons[0].weaponModelObject == null)
            {
                Transform ar1 = holder.Find("ar1(automatic rifle)");
                if (ar1 != null) weapons[0].weaponModelObject = ar1.gameObject;
            }
            if (weapons.Count > 1 && weapons[1].weaponModelObject == null)
            {
                Transform sg = holder.Find("shotgun1");
                if (sg != null) weapons[1].weaponModelObject = sg.gameObject;
            }
            if (weapons.Count > 2 && weapons[2].weaponModelObject == null)
            {
                Transform pistol = holder.Find("pistol1");
                if (pistol != null)
                {
                    weapons[2].weaponModelObject = pistol.gameObject;
                }
                else
                {
                    GameObject prefab = Resources.Load<GameObject>("GLASSOFCOINS - FPS low poly fps/pistol1/pistol1_prefab/pistol1_prefab");
                    if (prefab != null)
                    {
                        GameObject instance = Instantiate(prefab, holder);
                        instance.name = "pistol1";
                        instance.transform.localPosition = new Vector3(0.0f, -0.05f, 0.25f);
                        instance.transform.localRotation = Quaternion.identity;
                        instance.transform.localScale = Vector3.one;

                        Animator anim = instance.GetComponent<Animator>();
                        if (anim == null) anim = instance.AddComponent<Animator>();
                        RuntimeAnimatorController ctrl = Resources.Load<RuntimeAnimatorController>("Animations/Pistol/Pistol_AnimatorController");
                        if (ctrl != null) anim.runtimeAnimatorController = ctrl;
                        anim.applyRootMotion = false;
                        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                        if (instance.GetComponent<AR1WeaponAnimator>() == null)
                        {
                            instance.AddComponent<AR1WeaponAnimator>();
                        }

                        instance.SetActive(false);
                        weapons[2].weaponModelObject = instance;
                    }
                }
            }
        }
    }

    private Transform FindWeaponHolder()
    {
        if (shootCamera != null)
        {
            Transform t = shootCamera.transform.Find("WeaponHolder");
            if (t != null) return t;
        }
        GameObject holderGO = GameObject.Find("WeaponHolder");
        return holderGO != null ? holderGO.transform : null;
    }

    private void InitializeAmmoPools()
    {
        _ammoInMag = new int[weapons.Count];
        _ammoReserve = new int[weapons.Count];
        for (int i = 0; i < weapons.Count; i++)
        {
            _ammoInMag[i] = weapons[i].magazineSize;
            _ammoReserve[i] = weapons[i].maxReserveAmmo;
        }
    }

    private void HandleInput()
    {
        // 1, 2 ve 3 tuşlarıyla silah değiştirme
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
        {
            SwitchWeapon(0);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
        {
            SwitchWeapon(1);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
        {
            SwitchWeapon(2);
        }

        WeaponSlotConfig activeWeapon = CurrentWeapon;
        if (activeWeapon == null) return;

        // Sağ fare tuşuna basılı tutulduğu sürece zoom yap, bırakıldığında sonlandır
        bool wantsZoom = allowZoom
                         && Input.GetMouseButton(1)
                         && (!cancelZoomOnReload || !IsReloading);
        SetZoomState(wantsZoom);

        // Pompalı tüfekte fişek doldururken ateş tuşuna basılırsa doldurmayı kes ve ateş et
        if (IsReloading && activeWeapon.isShellByShellReload && CurrentAmmo > 0 && Input.GetMouseButtonDown(0))
        {
            CancelReload();
        }

        // Ateş girdisi
        bool shootInput = activeWeapon.isAutomatic ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);

        if (shootInput)
        {
            if (CanShoot)
            {
                Shoot();
            }
            else if (!IsReloading && CurrentAmmo <= 0 && Input.GetMouseButtonDown(0))
            {
                OnDryFire?.Invoke();
                if (ReserveAmmo > 0)
                {
                    StartReload();
                }
            }
        }

        // R tuşu ile şarjör / fişek yenileme
        if (Input.GetKeyDown(KeyCode.R) && !IsReloading && CurrentAmmo < activeWeapon.magazineSize && ReserveAmmo > 0)
        {
            StartReload();
        }
    }

    public void SwitchWeapon(int slotIndex)
    {
        if (weapons == null || slotIndex < 0 || slotIndex >= weapons.Count) return;
        if (slotIndex == CurrentWeaponIndex) return;

        EquipWeapon(slotIndex, false);
    }

    private void EquipWeapon(int slotIndex, bool instant)
    {
        if (weapons == null || slotIndex < 0 || slotIndex >= weapons.Count) return;

        // Aktif reload, bekleyen otomatik reload veya zoom varsa temizle
        CancelAutoReload();
        if (IsReloading)
        {
            CancelReload();
        }
        SetZoomState(false);

        CurrentWeaponIndex = slotIndex;

        for (int i = 0; i < weapons.Count; i++)
        {
            if (weapons[i].weaponModelObject != null)
            {
                weapons[i].weaponModelObject.SetActive(i == slotIndex);
            }
        }

        _nextFireTime = instant ? Time.time : Time.time + switchCooldown;

        OnWeaponSwitched?.Invoke(CurrentWeaponIndex, CurrentWeapon);
        OnAmmoChanged?.Invoke(CurrentAmmo, ReserveAmmo);

        // Geçilen silahın şarjörü boşsa ve yedek mermi varsa otomatik doldur
        if (!instant && autoReloadOnEmpty && CurrentAmmo <= 0 && ReserveAmmo > 0)
        {
            ScheduleAutoReload(switchCooldown);
        }
    }

    private void SetZoomState(bool zooming)
    {
        if (IsZooming == zooming) return;
        IsZooming = zooming;
        OnZoomChanged?.Invoke(IsZooming);
    }

    private void Shoot()
    {
        WeaponSlotConfig weapon = CurrentWeapon;
        if (weapon == null) return;

        _nextFireTime = Time.time + (1f / Mathf.Max(0.1f, weapon.fireRate));
        CurrentAmmo--;

        float spread = IsZooming ? weapon.crosshairSpreadAmount * zoomSpreadMultiplier : weapon.crosshairSpreadAmount;
        OnShoot?.Invoke(CurrentAmmo, ReserveAmmo, spread);
        OnAmmoChanged?.Invoke(CurrentAmmo, ReserveAmmo);

        PerformHitScan(weapon);

        if (autoReloadOnEmpty && CurrentAmmo <= 0 && ReserveAmmo > 0)
        {
            float delay = weapon.weaponType == WeaponType.Shotgun
                ? Mathf.Max(autoReloadDelay, 0.35f)
                : autoReloadDelay;
            ScheduleAutoReload(delay);
        }
    }

    private void PerformHitScan(WeaponSlotConfig weapon)
    {
        if (shootCamera == null) shootCamera = Camera.main;
        if (shootCamera == null) return;

        int pellets = Mathf.Max(1, weapon.pelletsPerShot);
        float coneAngle = weapon.pelletSpreadAngle * (IsZooming ? weapon.zoomPelletSpreadMultiplier : 1f);
        float spreadRadius = coneAngle > 0f ? Mathf.Tan(coneAngle * Mathf.Deg2Rad) : 0f;

        Ray centerRay = shootCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        for (int p = 0; p < pellets; p++)
        {
            Vector3 direction = centerRay.direction;
            if (spreadRadius > 0f)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * spreadRadius;
                direction = (centerRay.direction
                             + shootCamera.transform.right * offset.x
                             + shootCamera.transform.up * offset.y).normalized;
            }

            RaycastHit[] hits = Physics.RaycastAll(
                centerRay.origin,
                direction,
                weapon.weaponRange,
                hitLayerMask,
                QueryTriggerInteraction.Ignore
            );

            if (hits.Length == 0) continue;

            bool found = false;
            RaycastHit closestHit = default;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTransform = hits[i].collider.transform;
                if (hitTransform == transform || hitTransform.IsChildOf(transform))
                    continue;

                if (hits[i].distance < closestDistance)
                {
                    closestDistance = hits[i].distance;
                    closestHit = hits[i];
                    found = true;
                }
            }

            if (found)
            {
                OnBulletHit?.Invoke(closestHit);
            }
        }
    }

    public void StartReload()
    {
        CancelAutoReload();

        WeaponSlotConfig weapon = CurrentWeapon;
        if (weapon == null || IsReloading || CurrentAmmo >= weapon.magazineSize || ReserveAmmo <= 0) return;

        if (_reloadCoroutine != null)
        {
            StopCoroutine(_reloadCoroutine);
        }

        if (weapon.isShellByShellReload)
        {
            _reloadCoroutine = StartCoroutine(ShellByShellReloadRoutine(weapon));
        }
        else
        {
            _reloadCoroutine = StartCoroutine(MagazineReloadRoutine(weapon));
        }
    }

    private void ScheduleAutoReload(float delay)
    {
        if (!autoReloadOnEmpty || IsReloading || CurrentAmmo > 0 || ReserveAmmo <= 0)
            return;

        CancelAutoReload();
        _autoReloadCoroutine = StartCoroutine(AutoReloadRoutine(delay));
    }

    private void CancelAutoReload()
    {
        if (_autoReloadCoroutine != null)
        {
            StopCoroutine(_autoReloadCoroutine);
            _autoReloadCoroutine = null;
        }
    }

    private IEnumerator AutoReloadRoutine(float delay)
    {
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        _autoReloadCoroutine = null;

        if (!IsReloading && CurrentAmmo <= 0 && ReserveAmmo > 0)
        {
            StartReload();
        }
    }

    private void CancelReload()
    {
        CancelAutoReload();

        if (_reloadCoroutine != null)
        {
            StopCoroutine(_reloadCoroutine);
            _reloadCoroutine = null;
        }
        if (IsReloading)
        {
            IsReloading = false;
            OnReloadComplete?.Invoke(CurrentAmmo, ReserveAmmo);
        }
    }

    private IEnumerator MagazineReloadRoutine(WeaponSlotConfig weapon)
    {
        IsReloading = true;
        OnReloadStart?.Invoke(weapon.reloadTime);

        yield return new WaitForSeconds(weapon.reloadTime);

        int neededAmmo = weapon.magazineSize - CurrentAmmo;
        int ammoToLoad = Mathf.Min(neededAmmo, ReserveAmmo);

        CurrentAmmo += ammoToLoad;
        ReserveAmmo -= ammoToLoad;

        IsReloading = false;
        _reloadCoroutine = null;

        OnReloadComplete?.Invoke(CurrentAmmo, ReserveAmmo);
        OnAmmoChanged?.Invoke(CurrentAmmo, ReserveAmmo);
    }

    private IEnumerator ShellByShellReloadRoutine(WeaponSlotConfig weapon)
    {
        IsReloading = true;

        int shellsToLoad = Mathf.Min(weapon.magazineSize - CurrentAmmo, ReserveAmmo);
        float totalEstimatedDuration = (shellsToLoad * weapon.reloadTime) + weapon.pumpFinishTime;
        OnReloadStart?.Invoke(totalEstimatedDuration);

        while (CurrentAmmo < weapon.magazineSize && ReserveAmmo > 0)
        {
            OnReloadShell?.Invoke();
            yield return new WaitForSeconds(weapon.reloadTime);

            CurrentAmmo++;
            ReserveAmmo--;
            OnAmmoChanged?.Invoke(CurrentAmmo, ReserveAmmo);
        }

        OnReloadPump?.Invoke();
        if (weapon.pumpFinishTime > 0f)
        {
            yield return new WaitForSeconds(weapon.pumpFinishTime);
        }

        IsReloading = false;
        _reloadCoroutine = null;

        OnReloadComplete?.Invoke(CurrentAmmo, ReserveAmmo);
        OnAmmoChanged?.Invoke(CurrentAmmo, ReserveAmmo);
    }
}
