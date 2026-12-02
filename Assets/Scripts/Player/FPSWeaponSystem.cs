using UnityEngine;
using System;
using System.Collections;

/// <summary>
/// FPS Silah Sistemi — Ateş etme, şarjör değiştirme (reload), cephane takibi ve mermi saçılımı.
/// UI ve Crosshair animasyonları için eventler fırlatır.
/// </summary>
public class FPSWeaponSystem : MonoBehaviour
{
    [Header("=== Mühimmat Ayarları ===")]
    [Tooltip("Şarjör kapasitesi")]
    [SerializeField] private int magazineSize = 30;

    [Tooltip("Toplam yedek mermi")]
    [SerializeField] private int maxReserveAmmo = 120;

    [Tooltip("Atış hızı (saniyede mermi sayısı)")]
    [SerializeField] private float fireRate = 10f; // Dakikada 600 mermi

    [Tooltip("Şarjör değiştirme süresi (saniye)")]
    [SerializeField] private float reloadTime = 1.8f;

    [Tooltip("Otomatik atış modu açık mı? (Basılı tutunca seri atar)")]
    [SerializeField] private bool isAutomatic = true;

    [Header("=== Geri Tepme & Saçılım ===")]
    [Tooltip("Atış başına crosshair genişleme miktarı")]
    [SerializeField] private float crosshairSpreadAmount = 25f;

    [Header("=== Atış & İsabet (Raycast) Ayarları ===")]
    [Tooltip("Mermi menzili (metre)")]
    [SerializeField] private float weaponRange = 150f;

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

    // ---- Public Durum Bilgileri ----
    public int CurrentAmmo { get; private set; }
    public int ReserveAmmo { get; private set; }
    public int MagazineSize => magazineSize;
    public bool IsReloading { get; private set; }
    public bool IsZooming { get; private set; }
    public bool CanShoot => !IsReloading && _nextFireTime <= Time.time && CurrentAmmo > 0;

    // ---- Events ----
    /// <summary>Ateş edildiğinde tetiklenir (kalan mermi, yedek mermi, saçılım miktarı)</summary>
    public event Action<int, int, float> OnShoot;

    /// <summary>Şarjör yenileme başladığında tetiklenir (yenileme süresi)</summary>
    public event Action<float> OnReloadStart;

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

    // ---- Dahili Değişkenler ----
    private float _nextFireTime;
    private Coroutine _reloadCoroutine;

    private void Awake()
    {
        if (shootCamera == null) shootCamera = Camera.main;
        if (shootCamera == null) shootCamera = GetComponentInChildren<Camera>();

        if (GetComponent<FPSBulletImpact>() == null && FindAnyObjectByType<FPSBulletImpact>() == null)
        {
            gameObject.AddComponent<FPSBulletImpact>();
        }
    }

    private void Start()
    {
        CurrentAmmo = magazineSize;
        ReserveAmmo = maxReserveAmmo;
        OnAmmoChanged?.Invoke(CurrentAmmo, ReserveAmmo);
    }

    private void OnDisable()
    {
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

    private void HandleInput()
    {
        // Sağ fare tuşuna basılı tutulduğu sürece zoom yap, bırakıldığında sonlandır
        bool wantsZoom = allowZoom
                         && Input.GetMouseButton(1)
                         && (!cancelZoomOnReload || !IsReloading);
        SetZoomState(wantsZoom);

        // Ateş girdisi
        bool shootInput = isAutomatic ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);

        if (shootInput)
        {
            if (CanShoot)
            {
                Shoot();
            }
            else if (!IsReloading && CurrentAmmo <= 0 && Input.GetMouseButtonDown(0))
            {
                OnDryFire?.Invoke();
                // Otomatik reload denemesi yapılabilir
                if (ReserveAmmo > 0)
                {
                    StartReload();
                }
            }
        }

        // R tuşu ile şarjör yenileme
        if (Input.GetKeyDown(KeyCode.R) && !IsReloading && CurrentAmmo < magazineSize && ReserveAmmo > 0)
        {
            StartReload();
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
        _nextFireTime = Time.time + (1f / fireRate);
        CurrentAmmo--;

        float spread = IsZooming ? crosshairSpreadAmount * zoomSpreadMultiplier : crosshairSpreadAmount;
        OnShoot?.Invoke(CurrentAmmo, ReserveAmmo, spread);
        OnAmmoChanged?.Invoke(CurrentAmmo, ReserveAmmo);

        PerformHitScan();
    }

    private void PerformHitScan()
    {
        if (shootCamera == null) shootCamera = Camera.main;
        if (shootCamera == null) return;

        Ray ray = shootCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] hits = Physics.RaycastAll(ray, weaponRange, hitLayerMask, QueryTriggerInteraction.Ignore);

        if (hits.Length == 0) return;

        bool found = false;
        RaycastHit closestHit = default;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            Transform hitTransform = hits[i].collider.transform;
            // Oyuncunun kendi collider'larını (CharacterController, Model CapsuleCollider vb.) yoksay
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

    public void StartReload()
    {
        if (IsReloading || CurrentAmmo >= magazineSize || ReserveAmmo <= 0) return;

        if (_reloadCoroutine != null)
        {
            StopCoroutine(_reloadCoroutine);
        }
        _reloadCoroutine = StartCoroutine(ReloadRoutine());
    }

    private IEnumerator ReloadRoutine()
    {
        IsReloading = true;
        OnReloadStart?.Invoke(reloadTime);

        yield return new WaitForSeconds(reloadTime);

        int neededAmmo = magazineSize - CurrentAmmo;
        int ammoToLoad = Mathf.Min(neededAmmo, ReserveAmmo);

        CurrentAmmo += ammoToLoad;
        ReserveAmmo -= ammoToLoad;

        IsReloading = false;
        _reloadCoroutine = null;

        OnReloadComplete?.Invoke(CurrentAmmo, ReserveAmmo);
        OnAmmoChanged?.Invoke(CurrentAmmo, ReserveAmmo);
    }
}