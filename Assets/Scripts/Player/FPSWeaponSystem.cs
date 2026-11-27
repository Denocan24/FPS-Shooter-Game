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

    // ---- Public Durum Bilgileri ----
    public int CurrentAmmo { get; private set; }
    public int ReserveAmmo { get; private set; }
    public int MagazineSize => magazineSize;
    public bool IsReloading { get; private set; }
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

    // ---- Dahili Değişkenler ----
    private float _nextFireTime;
    private Coroutine _reloadCoroutine;

    private void Start()
    {
        CurrentAmmo = magazineSize;
        ReserveAmmo = maxReserveAmmo;
        OnAmmoChanged?.Invoke(CurrentAmmo, ReserveAmmo);
    }

    private void Update()
    {
        HandleInput();
    }

    private void HandleInput()
    {
        // Ateş girdisi
        bool shootInput = isAutomatic ? Input.GetButton("Fire1") : Input.GetButtonDown("Fire1");

        if (shootInput)
        {
            if (CanShoot)
            {
                Shoot();
            }
            else if (!IsReloading && CurrentAmmo <= 0 && Input.GetButtonDown("Fire1"))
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

    private void Shoot()
    {
        _nextFireTime = Time.time + (1f / fireRate);
        CurrentAmmo--;

        OnShoot?.Invoke(CurrentAmmo, ReserveAmmo, crosshairSpreadAmount);
        OnAmmoChanged?.Invoke(CurrentAmmo, ReserveAmmo);

        // Raycast / Mermi fırlatma veya namlu alevi efekti buraya entegre edilebilir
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