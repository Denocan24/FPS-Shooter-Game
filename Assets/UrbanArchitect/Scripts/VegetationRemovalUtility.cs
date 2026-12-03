using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif
namespace RickysSoftware
{
    public static class VegetationRemovalUtility
    {
        /// <summary>
        /// Removes terrain details, terrain trees, and mesh-filter GameObjects inside a world-space bounds.
        /// Works in runtime and editor.
        /// </summary>
        /// <param name="bounds">World-space bounds to clear.</param>
        /// <param name="detailLayers">
        /// Terrain detail prototype indices to clear.
        /// Example: new[] { 0, 2, 4 }.
        /// Pass null or empty to clear all terrain detail layers as a fallback.
        /// </param>
        /// <param name="meshLayerMask">
        /// Layer mask for mesh GameObjects to remove.
        /// Use this to avoid deleting non-vegetation meshes.
        /// </param>
        /// <param name="removeTerrainTrees">Whether to remove Unity Terrain trees.</param>
        /// <param name="removeMeshObjects">Whether to remove MeshFilter GameObjects.</param>
        /// <param name="meshSearchRoot">
        /// Optional root transform to search under for mesh vegetation.
        /// If null, scans the scene.
        /// </param>
        public static void RemoveVegetationInBounds(
            Bounds bounds,
            IReadOnlyList<int> detailLayers,
            LayerMask meshLayerMask,
            bool removeTerrainTrees = true,
            bool removeMeshObjects = true,
            Transform meshSearchRoot = null)
        {
            Terrain[] terrains = Terrain.activeTerrains;

            RemoveTerrainDetailsInBounds(bounds, terrains, detailLayers);

            if (removeTerrainTrees)
            {
                RemoveTerrainTreesInBounds(bounds, terrains);
            }

            if (removeMeshObjects)
            {
                RemoveMeshObjectsInBounds(bounds, meshLayerMask, meshSearchRoot);
            }
        }

        private static void RemoveTerrainDetailsInBounds(
            Bounds bounds,
            Terrain[] terrains,
            IReadOnlyList<int> detailLayers)
        {
            foreach (Terrain terrain in terrains)
            {
                if (terrain == null || terrain.terrainData == null)
                    continue;

                TerrainData terrainData = terrain.terrainData;
#if UNITY_EDITOR
                if (!Application.isPlaying)
                    Undo.RegisterCompleteObjectUndo(terrainData, "Remove Terrain Vegetation");
#endif
                Vector3 terrainPos = terrain.transform.position;
                Vector3 terrainSize = terrainData.size;

                Bounds terrainBounds = new Bounds(
                    terrainPos + terrainSize * 0.5f,
                    terrainSize);

                if (!terrainBounds.Intersects(bounds))
                    continue;

                int detailWidth = terrainData.detailWidth;
                int detailHeight = terrainData.detailHeight;

                float normalizedMinX = Mathf.Clamp01((bounds.min.x - terrainPos.x) / terrainSize.x);
                float normalizedMaxX = Mathf.Clamp01((bounds.max.x - terrainPos.x) / terrainSize.x);
                float normalizedMinZ = Mathf.Clamp01((bounds.min.z - terrainPos.z) / terrainSize.z);
                float normalizedMaxZ = Mathf.Clamp01((bounds.max.z - terrainPos.z) / terrainSize.z);

                int startX = Mathf.Clamp(Mathf.FloorToInt(normalizedMinX * detailWidth), 0, detailWidth - 1);
                int endX = Mathf.Clamp(Mathf.CeilToInt(normalizedMaxX * detailWidth), 0, detailWidth);

                int startY = Mathf.Clamp(Mathf.FloorToInt(normalizedMinZ * detailHeight), 0, detailHeight - 1);
                int endY = Mathf.Clamp(Mathf.CeilToInt(normalizedMaxZ * detailHeight), 0, detailHeight);

                int width = endX - startX;
                int height = endY - startY;

                if (width <= 0 || height <= 0)
                    continue;

                int prototypeCount = terrainData.detailPrototypes.Length;
                bool useAllDetailLayers = detailLayers == null || detailLayers.Count == 0;
                int layerIterationCount = useAllDetailLayers ? prototypeCount : detailLayers.Count;

                for (int layerIndex = 0; layerIndex < layerIterationCount; layerIndex++)
                {
                    int layer = useAllDetailLayers ? layerIndex : detailLayers[layerIndex];

                    if (layer < 0 || layer >= prototypeCount)
                        continue;

                    int[,] detailLayer = terrainData.GetDetailLayer(
                        startX,
                        startY,
                        width,
                        height,
                        layer);

                    int total = width * height;

                    NativeArray<int> detailValues = new NativeArray<int>(
                        total,
                        Allocator.TempJob,
                        NativeArrayOptions.UninitializedMemory);

                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            detailValues[y * width + x] = detailLayer[y, x];
                        }
                    }

                    ClearDetailsJob clearJob = new ClearDetailsJob
                    {
                        Details = detailValues
                    };

                    JobHandle handle = clearJob.Schedule(total, 128);
                    handle.Complete();

                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            detailLayer[y, x] = detailValues[y * width + x];
                        }
                    }

                    detailValues.Dispose();

                    terrainData.SetDetailLayer(
                        startX,
                        startY,
                        layer,
                        detailLayer);
                }
            }
        }

        private static void RemoveTerrainTreesInBounds(
            Bounds bounds,
            Terrain[] terrains)
        {
            foreach (Terrain terrain in terrains)
            {
                if (terrain == null || terrain.terrainData == null)
                    continue;

                TerrainData terrainData = terrain.terrainData;
#if UNITY_EDITOR
                if (!Application.isPlaying)
                    Undo.RegisterCompleteObjectUndo(terrainData, "Remove Terrain Vegetation");
#endif
                TreeInstance[] trees = terrainData.treeInstances;

                if (trees == null || trees.Length == 0)
                    continue;

                Vector3 terrainPos = terrain.transform.position;
                Vector3 terrainSize = terrainData.size;

                Bounds terrainBounds = new Bounds(
                    terrainPos + terrainSize * 0.5f,
                    terrainSize);

                if (!terrainBounds.Intersects(bounds))
                    continue;

                NativeArray<TreeInstance> inputTrees = new NativeArray<TreeInstance>(
                    trees,
                    Allocator.TempJob);

                NativeList<TreeInstance> remainingTrees = new NativeList<TreeInstance>(
                    trees.Length,
                    Allocator.TempJob);

                FilterTreesJob filterJob = new FilterTreesJob
                {
                    Trees = inputTrees,
                    RemainingTrees = remainingTrees.AsParallelWriter(),
                    TerrainPosition = terrainPos,
                    TerrainSize = terrainSize,
                    BoundsMin = bounds.min,
                    BoundsMax = bounds.max
                };

                JobHandle handle = filterJob.Schedule(trees.Length, 128);
                handle.Complete();

                TreeInstance[] outputTrees = remainingTrees.AsArray().ToArray();

                inputTrees.Dispose();
                remainingTrees.Dispose();

                terrainData.treeInstances = outputTrees;
            }
        }

        private static void RemoveMeshObjectsInBounds(
        Bounds bounds,
        LayerMask meshLayerMask,
        Transform meshSearchRoot)
        {
            Renderer[] renderers;

            if (meshSearchRoot != null)
            {
                renderers = meshSearchRoot.GetComponentsInChildren<Renderer>(true);
            }
            else
            {
#if UNITY_2023_1_OR_NEWER
                renderers = Object.FindObjectsByType<Renderer>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None);
#else
        renderers = Object.FindObjectsOfType<Renderer>();
#endif
            }

            if (renderers == null || renderers.Length == 0)
                return;

            List<GameObject> candidateObjects = new List<GameObject>(renderers.Length);
            List<Bounds> rendererBounds = new List<Bounds>(renderers.Length);
            HashSet<GameObject> seenObjects = new HashSet<GameObject>();

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];

                if (renderer == null)
                    continue;

                GameObject rendererObject = renderer.gameObject;

                if (!rendererObject.activeInHierarchy)
                    continue;

                if ((meshLayerMask.value & (1 << rendererObject.layer)) == 0)
                    continue;

                // Ignore non-mesh visual things like ParticleSystemRenderer, LineRenderer, TrailRenderer, etc.
                // For vegetation, we only want real mesh-based objects.
                MeshFilter meshFilter = rendererObject.GetComponent<MeshFilter>();
                SkinnedMeshRenderer skinnedMeshRenderer = renderer as SkinnedMeshRenderer;

                if (meshFilter == null && skinnedMeshRenderer == null)
                    continue;

                // Get the object to actually destroy.
                // This prevents deleting just a leaf/branch child from a larger vegetation prefab.
                GameObject destroyTarget = GetDestroyTargetForRenderer(rendererObject, meshSearchRoot);

                if (destroyTarget == null)
                    continue;

                // Do not remove empty script-holder objects.
                // The destroy target itself, or one of its children, must contain renderable mesh content.
                if (!HasRenderableMeshContent(destroyTarget))
                    continue;

                if (seenObjects.Contains(destroyTarget))
                    continue;

                seenObjects.Add(destroyTarget);
                candidateObjects.Add(destroyTarget);
                rendererBounds.Add(renderer.bounds);
            }

            int count = candidateObjects.Count;

            if (count == 0)
                return;

            NativeArray<AabbData> boundsData = new NativeArray<AabbData>(
                count,
                Allocator.TempJob,
                NativeArrayOptions.UninitializedMemory);

            NativeArray<byte> removeFlags = new NativeArray<byte>(
                count,
                Allocator.TempJob,
                NativeArrayOptions.UninitializedMemory);

            for (int i = 0; i < count; i++)
            {
                Bounds b = rendererBounds[i];

                boundsData[i] = new AabbData
                {
                    Min = b.min,
                    Max = b.max
                };
            }

            BoundsIntersectJob intersectJob = new BoundsIntersectJob
            {
                ObjectBounds = boundsData,
                RemoveFlags = removeFlags,
                TargetMin = bounds.min,
                TargetMax = bounds.max
            };

            JobHandle handle = intersectJob.Schedule(count, 128);
            handle.Complete();

            for (int i = 0; i < count; i++)
            {
                if (removeFlags[i] == 0)
                    continue;

                GameObject target = candidateObjects[i];

                if (target == null)
                    continue;

                DestroyObject(target);
            }

            boundsData.Dispose();
            removeFlags.Dispose();
        }
        private static GameObject GetDestroyTargetForRenderer(
        GameObject rendererObject,
        Transform meshSearchRoot)
        {
            if (rendererObject == null)
                return null;

            if (meshSearchRoot == null)
                return rendererObject;

            Transform current = rendererObject.transform;
            Transform best = current;

            while (current.parent != null && current.parent != meshSearchRoot)
            {
                current = current.parent;
                best = current;
            }

            return best != null ? best.gameObject : rendererObject;
        }

        private static bool HasRenderableMeshContent(GameObject go)
        {
            if (go == null)
                return false;

            MeshFilter[] meshFilters = go.GetComponentsInChildren<MeshFilter>(true);

            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter meshFilter = meshFilters[i];

                if (meshFilter == null)
                    continue;

                if (meshFilter.sharedMesh == null)
                    continue;

                Renderer renderer = meshFilter.GetComponent<Renderer>();

                if (renderer == null)
                    continue;

                return true;
            }

            SkinnedMeshRenderer[] skinnedMeshRenderers =
                go.GetComponentsInChildren<SkinnedMeshRenderer>(true);

            for (int i = 0; i < skinnedMeshRenderers.Length; i++)
            {
                SkinnedMeshRenderer renderer = skinnedMeshRenderers[i];

                if (renderer == null)
                    continue;

                if (renderer.sharedMesh == null)
                    continue;

                return true;
            }

            return false;
        }

        private static void DestroyObject(GameObject go)
        {
            if (go == null)
                return;

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                Undo.DestroyObjectImmediate(go);
                return;
            }
#endif

            Object.Destroy(go);
        }

        [BurstCompile]
        private struct ClearDetailsJob : IJobParallelFor
        {
            public NativeArray<int> Details;

            public void Execute(int index)
            {
                Details[index] = 0;
            }
        }

        [BurstCompile]
        private struct FilterTreesJob : IJobParallelFor
        {
            [ReadOnly]
            public NativeArray<TreeInstance> Trees;

            public NativeList<TreeInstance>.ParallelWriter RemainingTrees;

            public Vector3 TerrainPosition;
            public Vector3 TerrainSize;

            public Vector3 BoundsMin;
            public Vector3 BoundsMax;

            public void Execute(int index)
            {
                TreeInstance tree = Trees[index];

                Vector3 worldPosition = new Vector3(
                    TerrainPosition.x + tree.position.x * TerrainSize.x,
                    TerrainPosition.y + tree.position.y * TerrainSize.y,
                    TerrainPosition.z + tree.position.z * TerrainSize.z);

                bool inside =
                    worldPosition.x >= BoundsMin.x &&
                    worldPosition.x <= BoundsMax.x &&
                    worldPosition.y >= BoundsMin.y &&
                    worldPosition.y <= BoundsMax.y &&
                    worldPosition.z >= BoundsMin.z &&
                    worldPosition.z <= BoundsMax.z;

                if (!inside)
                {
                    RemainingTrees.AddNoResize(tree);
                }
            }
        }

        [BurstCompile]
        private struct BoundsIntersectJob : IJobParallelFor
        {
            [ReadOnly]
            public NativeArray<AabbData> ObjectBounds;

            public NativeArray<byte> RemoveFlags;

            public Vector3 TargetMin;
            public Vector3 TargetMax;

            public void Execute(int index)
            {
                AabbData b = ObjectBounds[index];

                bool intersects =
                    b.Min.x <= TargetMax.x &&
                    b.Max.x >= TargetMin.x &&
                    b.Min.y <= TargetMax.y &&
                    b.Max.y >= TargetMin.y &&
                    b.Min.z <= TargetMax.z &&
                    b.Max.z >= TargetMin.z;

                RemoveFlags[index] = intersects ? (byte)1 : (byte)0;
            }
        }

        private struct AabbData
        {
            public Vector3 Min;
            public Vector3 Max;
        }
    }
}
