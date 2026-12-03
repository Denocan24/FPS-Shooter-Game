using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

using System.IO;
using UnityEngine.TerrainUtils;
using System;
using Szuszi;

namespace RickysSoftware
{
    [ExecuteAlways]
    public class Smoothit : MonoBehaviour
    {
        public List<Terrain> terrains = new List<Terrain>();
        public List<float[,]> splatmap0 = new List<float[,]>();
        public List<float[,]> heights0 = new List<float[,]>();
        private List<float[,]> heightsEdited0 = new List<float[,]>();
        public bool getAllTerrains;
        [HideInInspector]
        public bool GrabTerrainHeights;
        [HideInInspector]
        public bool GrabEditsOnTerrain;
        [HideInInspector]
        public bool Smooth;
        [HideInInspector]
        public float sum;
        [HideInInspector]
        public int Div;
        [HideInInspector]
        public float BigSum;
        [HideInInspector]
        public int BigDiv;
        [HideInInspector]
        public int xminT;
        [HideInInspector]
        public int xmaxT;
        [HideInInspector]
        public int yminT;
        [HideInInspector]
        public int ymaxT;
    
        public float iterations;
        private CityGenerator Generator;





        // Start is called before the first frame update
        void Start()
        {
            Generator = GetComponent<CityGenerator>();
        }
        private class TerrainNeighborInfo
        {
            public TerrainData terrainData;
            public Texture texture;
            public float offset;
        }



        public void putTogether()
        {
            foreach (Terrain terrain in terrains)
            {
                foreach (Terrain terrain2 in terrains)
                {
                    if (terrain2.transform.position == terrain.transform.position + new Vector3(terrain.terrainData.size.x, 0, 0))
                    {
                        float[,] heights1 = terrain.terrainData.GetHeights(0, 0, terrain.terrainData.heightmapResolution, terrain.terrainData.heightmapResolution);
                        float[,] heights2 = terrain2.terrainData.GetHeights(0, 0, terrain2.terrainData.heightmapResolution, terrain2.terrainData.heightmapResolution);
                        for (int x = 0; x < heights1.GetLength(1) - 1; x++)
                        {
                            heights1[x, terrain.terrainData.heightmapResolution - 1] = heights2[x, 0];
                            for (int y = 0; y < 1; y++)
                            {
                                heights1[x, terrain.terrainData.heightmapResolution - 1 - y] = heights2[x, 0];
                            }
                        }
                        terrain.terrainData.SetHeights(0, 0, heights1);
                    }
                    if (terrain2.transform.position == terrain.transform.position + new Vector3(0, 0, terrain.terrainData.size.z))
                    {
                        float[,] heights1 = terrain.terrainData.GetHeights(0, 0, terrain.terrainData.heightmapResolution, terrain.terrainData.heightmapResolution);
                        float[,] heights2 = terrain2.terrainData.GetHeights(0, 0, terrain2.terrainData.heightmapResolution, terrain2.terrainData.heightmapResolution);
                        for (int y = 0; y < heights1.GetLength(0) - 1; y++)
                        {
                            heights1[terrain.terrainData.heightmapResolution - 1, y] = heights2[0, y];
                            for (int x = 0; x < 1; x++)
                            {
                                heights1[terrain.terrainData.heightmapResolution - 1 - x, y] = heights2[0, y];
                            }

                        }
                        terrain.terrainData.SetHeights(0, 0, heights1);
                    }
                }
            }
        }


        public void grabAllTerrains()
        {
            terrains.Clear();
            heights0.Clear();
            heightsEdited0.Clear();
            splatmap0.Clear();

            foreach (Terrain terrain in UnityEngine.Object.FindObjectsByType(typeof(Terrain), FindObjectsSortMode.None))
            {
                terrains.Add(terrain);
            }

            // Sample heightmap data separately for each terrain
            foreach (Terrain terrain in terrains)
            {
                GetHeightsOnTerrain(terrain);

            }
           
        }

        public void setTextureData()
        {
            for (int i = 0; i < terrains.Count; i++)
            {
                Terrain terrain = terrains[i];
                TerrainData terrainData = terrain.terrainData;

                int textureIndex = 0; // This is the index of the texture you want to set. Adjust as needed.

                float[,,] currentSplatmapData = terrainData.GetAlphamaps(0, 0, terrainData.alphamapWidth, terrainData.alphamapHeight);

                for (int y = 0; y < terrainData.alphamapHeight; y++)
                {
                    for (int x = 0; x < terrainData.alphamapWidth; x++)
                    {
                        currentSplatmapData[x, y, textureIndex] = splatmap0[i][x, y];
                    }
                }

                terrainData.SetAlphamaps(0, 0, currentSplatmapData);
            }
        }

        float[,] GetTextureData(Terrain terrain)
        {
            TerrainData terrainData = terrain.terrainData;
            int alphaMapWidth = terrainData.alphamapWidth;
            int alphaMapHeight = terrainData.alphamapHeight;

            // Get the splat data (this is a 3D array, where the third dimension is the texture index)
            float[,,] splatmapData = terrainData.GetAlphamaps(0, 0, alphaMapWidth, alphaMapHeight);

            // For this example, let's just get the data for the first texture
            float[,] textureData = new float[alphaMapWidth, alphaMapHeight];
            for (int y = 0; y < alphaMapHeight; y++)
            {
                for (int x = 0; x < alphaMapWidth; x++)
                {
                    textureData[x, y] = splatmapData[x, y, 0];
                }
            }

            return textureData;
        }

        public void GetHeightsOnTerrain(Terrain terrain)
        {
            if (terrain.terrainData != null)
            {
                int resolution = terrain.terrainData.heightmapResolution;
                float[,] heightmapData = terrain.terrainData.GetHeights(0, 0, resolution, resolution);
                heights0.Add(heightmapData);
            }
        }

        public void GetEditsOnTerrain()
        {
            heightsEdited0.Clear();

            foreach (Terrain terrain in terrains)
            {
                int resolution = terrain.terrainData.heightmapResolution;
                float[,] heightmapData = terrain.terrainData.GetHeights(0, 0, resolution, resolution);
                heightsEdited0.Add(heightmapData);
            }
        }



        public void SaveTerrainData(string filePath, string texturesPath, Terrain terrain)
        {
            TerrainData terrainData = terrain.terrainData;

            // Save Heights
            float[,] heights = terrainData.GetHeights(0, 0, terrainData.heightmapResolution, terrainData.heightmapResolution);
            int heightMapResolution = terrainData.heightmapResolution;
            string heightsPath = filePath;
            using (BinaryWriter writer = new BinaryWriter(File.Open(heightsPath, FileMode.Create)))
            {
                writer.Write(heightMapResolution);
                for (int i = 0; i < heightMapResolution; i++)
                {
                    for (int j = 0; j < heightMapResolution; j++)
                    {
                        writer.Write(heights[i, j]);
                    }
                }
            }

            // Save Textures
            int alphamapResolution = terrainData.alphamapResolution;
            int numTextures = terrainData.alphamapLayers;
            float[,,] alphamaps = terrainData.GetAlphamaps(0, 0, alphamapResolution, alphamapResolution);
            
            using (BinaryWriter writer = new BinaryWriter(File.Open(texturesPath, FileMode.Create)))
            {
                writer.Write(alphamapResolution);
                writer.Write(numTextures);
                for (int i = 0; i < alphamapResolution; i++)
                {
                    for (int j = 0; j < alphamapResolution; j++)
                    {
                        for (int k = 0; k < numTextures; k++)
                        {
                            writer.Write(alphamaps[i, j, k]);
                        }
                    }
                }
            }
        }
        public void LoadTerrainData(string filePath, string texturesPath, Terrain terrain)
        {
            TerrainData terrainData = terrain.terrainData;

            // Load Heights
            float[,] heights;
            int heightMapResolution;

            if (File.Exists(filePath))
            {
                using (BinaryReader reader = new BinaryReader(File.Open(filePath, FileMode.Open)))
                {
                    heightMapResolution = reader.ReadInt32();
                    heights = new float[heightMapResolution, heightMapResolution];
                    for (int i = 0; i < heightMapResolution; i++)
                    {
                        for (int j = 0; j < heightMapResolution; j++)
                        {
                            heights[i, j] = reader.ReadSingle();
                        }
                    }
                }


                // Apply Heights
                terrainData.heightmapResolution = heightMapResolution;
                terrainData.SetHeights(0, 0, heights);

                // Load Textures
                int alphamapResolution;
                int numTextures;
                float[,,] alphamaps;

                using (BinaryReader reader = new BinaryReader(File.Open(texturesPath, FileMode.Open)))
                {
                    alphamapResolution = reader.ReadInt32();
                    numTextures = reader.ReadInt32();
                    alphamaps = new float[alphamapResolution, alphamapResolution, numTextures];
                    for (int i = 0; i < alphamapResolution; i++)
                    {
                        for (int j = 0; j < alphamapResolution; j++)
                        {
                            for (int k = 0; k < numTextures; k++)
                            {
                                alphamaps[i, j, k] = reader.ReadSingle();
                            }
                        }
                    }
                }

                // Apply Textures
                terrainData.alphamapResolution = alphamapResolution;
                terrainData.SetAlphamaps(0, 0, alphamaps);
            }
        }



        public static Terrain GetTerrain(Vector3 Position, int i, int j)
        {
            RaycastHit hit;
            Physics.Raycast(new Vector3(Position.x + i, 6000, Position.z + j), Vector3.down, out hit, Mathf.Infinity, ~LayerMask.NameToLayer("Terrain"));
            Terrain TheTerrain = null;
            TheTerrain = hit.collider.GetComponent<Terrain>();




            return TheTerrain;


        }
       
        // Update is called once per frame
        void Update()
        {
            if (Generator == null)
            {
                Generator = GetComponent<CityGenerator>();

            }

            if (terrains.Count > 0)
            {
                if (terrains[0] == null)
                {
                    getAllTerrains = true;

                }
            }
            if (heights0.Count < 1)
            {
                grabAllTerrains();
            }

            if (getAllTerrains)
            {
                getAllTerrains = false;
                grabAllTerrains();
            }

            if (GrabEditsOnTerrain)
            {
                GrabEditsOnTerrain = false;
                GetEditsOnTerrain();
            }
            if (GrabTerrainHeights)
            {
                GrabTerrainHeights = false;
                foreach (Terrain terrain in Terrain.activeTerrains)
                {
                    GetHeightsOnTerrain(terrain);
                }
            }

            if (Smooth)
            {
                Smooth = false;


                FinallySmoothIt();
                // ApplyBlur(terrain);
                //i0++;


            }
            if (UnityEngine.Object.FindObjectsByType(typeof(Terrain), FindObjectsSortMode.None).Length != terrains.Count)
            {
                getAllTerrains = true;
            }



        }


        public float[,] ResizeHeightArray(float[,] originalArray, int newResolution)
        {
            int originalResolutionX = originalArray.GetLength(0);
            int originalResolutionZ = originalArray.GetLength(1);

            float[,] resizedArray = new float[newResolution, newResolution];

            for (int i = 0; i < newResolution; i++)
            {
                for (int j = 0; j < newResolution; j++)
                {
                    float normalizedX = (float)i / (newResolution - 1) * (originalResolutionX - 1);
                    float normalizedZ = (float)j / (newResolution - 1) * (originalResolutionZ - 1);

                    int x0 = Mathf.FloorToInt(normalizedX);
                    int z0 = Mathf.FloorToInt(normalizedZ);
                    int x1 = Mathf.CeilToInt(normalizedX);
                    int z1 = Mathf.CeilToInt(normalizedZ);

                    float fx = normalizedX - x0;
                    float fz = normalizedZ - z0;

                    float height00 = originalArray[x0, z0];
                    float height01 = originalArray[x0, z1];
                    float height10 = originalArray[x1, z0];
                    float height11 = originalArray[x1, z1];

                    float interpolatedHeight = Mathf.Lerp(Mathf.Lerp(height00, height01, fz), Mathf.Lerp(height10, height11, fz), fx);

                    resizedArray[i, j] = interpolatedHeight;
                }
            }

            return resizedArray;
        }

        public void FinallySmoothIt()
        {
            float result = 0;
            int iii = 0;

            for (int ppp = 0; ppp < terrains.Count; ppp++)
            {
                Terrain terrain = terrains[iii];
                float[,] newHeights0 = heights0[iii];
                float[,] newHeightsEdited0 = heightsEdited0[iii];
      

                if (heights0[iii] != heightsEdited0[iii] && !IsTerrainUnchanged(heightsEdited0[iii], iii))
                {
                    // Detect the changed area in the heightmap
                    int minX = 0;
                    int minZ = 0;
                    int maxX = 0;
                    int maxZ = 0;


                    // Smooth only the changed area in the terrain
                    for (int i = 0; i < newHeights0.GetLength(0); i++)
                    {
                        for (int j = 0; j < newHeights0.GetLength(1); j++)
                        {
                            if (newHeights0[i, j] != newHeightsEdited0[i, j])
                            {
                                minX = Mathf.Min(minX, i);
                                minZ = Mathf.Min(minZ, j);
                                maxX = Mathf.Max(maxX, i);
                                maxZ = Mathf.Max(maxZ, j);
                            }
                        }
                    }



                    // Clamp the bounds to stay within the heightmap resolution plus and minus a margin of 5
                    maxX = Mathf.Clamp(maxX, minX, newHeightsEdited0.GetLength(0) - 6);
                    maxZ = Mathf.Clamp(maxZ, minZ, newHeightsEdited0.GetLength(1) - 6);
                    minX += 5;
                    minZ += 5;

                    for (int x = 0; x < iterations; x++)
                    {

                        // Smooth the heightmap in the changed area
                        for (int i = minX; i <= maxX; i++)
                        {
                            for (int j = minZ; j <= maxZ; j++)
                            {
                                // Check if the height value at this point has changed
                                if (newHeights0[i, j] != newHeightsEdited0[i, j])
                                {
                                    sum = 0;
                                    Div = 0;

                                    // Calculate the average height of neighboring points
                                    for (int ni = i - 1; ni <= i + 1; ni++)
                                    {
                                        for (int nj = j - 1; nj <= j + 1; nj++)
                                        {
                                            if (ni >= 0 && ni < newHeights0.GetLength(0) && nj >= 0 && nj < newHeights0.GetLength(1))
                                            {
                                                sum += newHeightsEdited0[ni, nj];
                                                Div++;
                                            }
                                        }
                                    }

                                    // Calculate the smoothed height
                                    result = sum / Div;
                                    newHeightsEdited0[i, j] = result;

                                    BigSum += sum;
                                    BigDiv += Div;
                                }
                            }
                        }


                    }

                }
                terrain.terrainData.SetHeightsDelayLOD(0, 0,newHeightsEdited0);
                iii++;


            }



            
        }


        private bool IsTerrainUnchanged(float[,] heights, int iii)
        {
            int resolutionX = heights.GetLength(0);
            int resolutionZ = heights.GetLength(1);

            for (int i = 0; i < resolutionX; i++)
            {
                for (int j = 0; j < resolutionZ; j++)
                {
                    if (heights[i, j] != heights0[iii][i, j])
                    {
                        return false; // Changes detected, terrain is not unchanged
                    }
                }
            }

            return true; // No changes detected, terrain is unchanged
        }






















     

















    }
}
