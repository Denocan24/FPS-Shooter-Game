using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

/// <summary>
/// Ateş edildiğinde merminin temas ettiği ilk nesne üzerinde basit ve temiz bir mermi izi (decal) bırakır.
/// Havuzlama (object pooling) ve yumuşak kaybolma (fade-out) ile performanslı çalışır.
/// </summary>
public class FPSBulletImpact : MonoBehaviour
{
    [Header("=== Referanslar ===")]
    [SerializeField] private FPSWeaponSystem weaponSystem;

    [Header("=== Mermi İzi Ayarları ===")]
    [Tooltip("Ekranda aynı anda bulunabilecek maksimum mermi izi sayısı")]
    [SerializeField] private int maxBulletHoles = 60;

    [Tooltip("Mermi izinin yüzeyde kalma süresi (saniye)")]
    [SerializeField] private float decalLifetime = 15f;

    [Tooltip("Kaybolmadan önceki son solma süresi (saniye)")]
    [SerializeField] private float fadeDuration = 2f;

    [Tooltip("Minimum ve maksimum iz boyutu (metre)")]
    [SerializeField] private float minDecalSize = 0.09f;
    [SerializeField] private float maxDecalSize = 0.14f;

    [Tooltip("Z-fighting önlemek için yüzeyden dışarı taşma mesafesi")]
    [SerializeField] private float surfaceOffset = 0.006f;

    private class BulletHoleInstance
    {
        public GameObject GameObject;
        public Transform Transform;
        public MeshRenderer Renderer;
        public MaterialPropertyBlock PropBlock;
        public float SpawnTime;
        public Transform TargetTransform;
        public Vector3 LocalOffset;
        public Quaternion LocalRotation;
        public bool TrackTarget;
    }

    private readonly List<BulletHoleInstance> _decals = new List<BulletHoleInstance>();

    private Transform _poolContainer;
    private Material _decalMaterial;
    private Texture2D _proceduralFallbackTexture;
    private int _colorPropertyId;

    private void Awake()
    {
        if (weaponSystem == null)
            weaponSystem = GetComponent<FPSWeaponSystem>();

        CreatePoolContainer();
        CreateDecalMaterial();
    }

    private void OnEnable()
    {
        if (weaponSystem != null)
            weaponSystem.OnBulletHit += HandleBulletHit;
    }

    private void OnDisable()
    {
        if (weaponSystem != null)
            weaponSystem.OnBulletHit -= HandleBulletHit;
    }

    private void OnDestroy()
    {
        if (_decalMaterial != null)
            Destroy(_decalMaterial);
        if (_proceduralFallbackTexture != null)
            Destroy(_proceduralFallbackTexture);
        if (_poolContainer != null)
            Destroy(_poolContainer.gameObject);
    }

    private void Update()
    {
        UpdateActiveDecals();
    }

    private void CreatePoolContainer()
    {
        GameObject containerGO = new GameObject("BulletHoles_Pool");
        _poolContainer = containerGO.transform;
    }

    private void CreateDecalMaterial()
    {
        Texture2D tex = Resources.Load<Texture2D>("Textures/BulletHole");
        if (tex == null)
        {
            tex = CreateFallbackTexture();
        }

        Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (urpUnlit != null)
        {
            _decalMaterial = new Material(urpUnlit);
            _decalMaterial.SetTexture("_BaseMap", tex);
            _decalMaterial.SetColor("_BaseColor", Color.white);
            _decalMaterial.SetFloat("_Surface", 1f);
            _decalMaterial.SetFloat("_Blend", 0f);
            _decalMaterial.SetFloat("_AlphaClip", 0f);
            _decalMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _decalMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _decalMaterial.SetInt("_ZWrite", 0);
            _decalMaterial.SetOverrideTag("RenderType", "Transparent");
            _decalMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _decalMaterial.renderQueue = (int)RenderQueue.Transparent;
            _colorPropertyId = Shader.PropertyToID("_BaseColor");
        }
        else
        {
            Shader fallback = Shader.Find("Sprites/Default");
            _decalMaterial = new Material(fallback);
            _decalMaterial.mainTexture = tex;
            _colorPropertyId = Shader.PropertyToID("_Color");
        }
    }

    private Texture2D CreateFallbackTexture()
    {
        const int size = 64;
        float half = (size - 1) * 0.5f;
        _proceduralFallbackTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);

                byte alpha = 0;
                if (r < 0.35f)
                    alpha = 240;
                else if (r < 0.85f)
                    alpha = (byte)(240f * Mathf.Pow(1f - (r - 0.35f) / 0.50f, 2f));

                pixels[y * size + x] = new Color32(20, 18, 18, alpha);
            }
        }

        _proceduralFallbackTexture.SetPixels32(pixels);
        _proceduralFallbackTexture.Apply();
        return _proceduralFallbackTexture;
    }

    private void HandleBulletHit(RaycastHit hit)
    {
        BulletHoleInstance decal = GetOrCreateDecal();

        Vector3 spawnPos = hit.point + hit.normal * surfaceOffset;
        Quaternion spawnRot = Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        float size = Random.Range(minDecalSize, maxDecalSize);

        decal.Transform.SetPositionAndRotation(spawnPos, spawnRot);
        decal.Transform.localScale = new Vector3(size, size, size);
        decal.SpawnTime = Time.time;

        decal.TargetTransform = hit.collider.transform;
        decal.TrackTarget = decal.TargetTransform != null && !decal.TargetTransform.gameObject.isStatic;
        if (decal.TrackTarget)
        {
            decal.LocalOffset = decal.TargetTransform.InverseTransformPoint(spawnPos);
            decal.LocalRotation = Quaternion.Inverse(decal.TargetTransform.rotation) * spawnRot;
        }

        SetDecalAlpha(decal, 1f);
        decal.GameObject.SetActive(true);
    }

    private BulletHoleInstance GetOrCreateDecal()
    {
        // Havuzda pasif hale gelmiş iz varsa onu kullan
        for (int i = 0; i < _decals.Count; i++)
        {
            if (!_decals[i].GameObject.activeSelf)
                return _decals[i];
        }

        // Havuz kapasitesi dolduysa en eski izi yeniden kullan
        if (_decals.Count >= maxBulletHoles)
        {
            BulletHoleInstance oldest = _decals[0];
            for (int i = 1; i < _decals.Count; i++)
            {
                if (_decals[i].SpawnTime < oldest.SpawnTime)
                    oldest = _decals[i];
            }
            return oldest;
        }

        // Yeni quad oluştur (collider olmadan)
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = $"BulletHole_{_decals.Count + 1}";
        quad.transform.SetParent(_poolContainer, false);

        Collider col = quad.GetComponent<Collider>();
        if (col != null) Destroy(col);

        MeshRenderer mr = quad.GetComponent<MeshRenderer>();
        mr.sharedMaterial = _decalMaterial;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        BulletHoleInstance instance = new BulletHoleInstance
        {
            GameObject = quad,
            Transform = quad.transform,
            Renderer = mr,
            PropBlock = new MaterialPropertyBlock()
        };

        _decals.Add(instance);
        return instance;
    }

    private void UpdateActiveDecals()
    {
        float now = Time.time;

        for (int i = 0; i < _decals.Count; i++)
        {
            BulletHoleInstance decal = _decals[i];
            if (!decal.GameObject.activeSelf) continue;

            // Hedef nesne hareketliyse izi nesneye yapışık tut (ölçek bozulması olmadan)
            if (decal.TrackTarget)
            {
                if (decal.TargetTransform == null || !decal.TargetTransform.gameObject.activeInHierarchy)
                {
                    decal.GameObject.SetActive(false);
                    continue;
                }

                decal.Transform.position = decal.TargetTransform.TransformPoint(decal.LocalOffset);
                decal.Transform.rotation = decal.TargetTransform.rotation * decal.LocalRotation;
            }

            if (decalLifetime <= 0f) continue;

            float age = now - decal.SpawnTime;
            if (age >= decalLifetime)
            {
                decal.GameObject.SetActive(false);
            }
            else if (fadeDuration > 0f && age > decalLifetime - fadeDuration)
            {
                float alpha = Mathf.Clamp01((decalLifetime - age) / fadeDuration);
                SetDecalAlpha(decal, alpha);
            }
        }
    }

    private void SetDecalAlpha(BulletHoleInstance decal, float alpha)
    {
        decal.PropBlock.SetColor(_colorPropertyId, new Color(1f, 1f, 1f, alpha));
        decal.Renderer.SetPropertyBlock(decal.PropBlock);
    }
}
