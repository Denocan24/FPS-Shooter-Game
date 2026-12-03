using System.Collections.Generic;
using UnityEngine;

namespace RickysSoftware
{
    internal static class UrbanTerrainUtility
    {
        public static Terrain GetTerrainByPos(Vector3 worldPosition) =>
            GetTerrainAtPosition(worldPosition, Terrain.activeTerrains);

        public static Terrain GetTerrainAtPosition(Vector3 worldPosition, Terrain[] terrains)
        {
            if (terrains == null) return null;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain terrain = terrains[i];
                if (terrain == null || terrain.terrainData == null) continue;
                Vector3 origin = terrain.transform.position;
                Vector3 size = terrain.terrainData.size;
                if (worldPosition.x >= origin.x && worldPosition.x <= origin.x + size.x &&
                    worldPosition.z >= origin.z && worldPosition.z <= origin.z + size.z)
                    return terrain;
            }
            return null;
        }

        public static void FlattenTerrain(Vector3 position, float strength, Vector3 size) { }

        public static void FlattenTerrainAtPositions(List<Vector3> positions, float strength, Vector3 size,
            Terrain[] terrains, float seaLevel, int blurRadius, int smoothIterations) { }

        public static void FlattenTerrainAtPositions(List<Vector3> positions, List<Vector3> sizes, float strength,
            Terrain[] terrains, float seaLevel, int blurRadius, int smoothIterations) { }
    }
}
