using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEditor.Presets;
using UnityEngine.UIElements;
using Szuszi;
namespace RickysSoftware
{
    public class UrbanWindow : EditorWindow
    {
        public GameObject graphGenerator;
        public GameObject terrain;




        bool start = false;

        GameObject testObject;
        // Start is called before the first frame update
        [MenuItem("Tools/Urban Architect/Open Setup Window")]
        public static void ShowWindow()
        {
            GetWindow<UrbanWindow>("Urban Architect Setup").minSize = new Vector2(512, 512);


        }

        private void OnGUI()
        {
            graphGenerator = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UrbanArchitect/Urban Architect.prefab");
            VisualElement root = rootVisualElement;
            Rect rect2 = new Rect(new Vector2(256, 256), new Vector2(256,256));

            if (!start)
            {

                foreach (UrbanArchitectGenerator UA in FindObjectsByType(typeof(UrbanArchitectGenerator), FindObjectsSortMode.None))
                {
                    if (UA != graphGenerator)
                        DestroyImmediate(UA.gameObject);
                }
                start = true;
                GameObject GO = Instantiate(graphGenerator);
                GO.name = graphGenerator.name;


            }

            if (start)
            {
                GUILayout.BeginArea(rect2);
                if (GUILayout.Button("Create A Test Terrain?"))
                {
                    testObject = new GameObject("Terrain");
                    testObject.transform.position = new Vector3(-500, 0, -500);
                    Terrain terrain2 = testObject.AddComponent<Terrain>();
                    TerrainData TD = new TerrainData();
                    TerrainCollider TC = testObject.AddComponent<TerrainCollider>();
                    TD.size = new Vector3(1000, 600, 1000);
                    TD.heightmapResolution = 257;
                    float[,] heights = new float[257, 257];
                    TC.terrainData = TD;
                    terrain2.terrainData = TD;
                    for (int x = 0; x < heights.GetLength(0); x++)
                    {
                        for (int y = 0; y < heights.GetLength(1); y++)
                        {
                            heights[x, y] = 200 / TD.size.y;
                        }
                    }
                    TD.size = new Vector3(1000, 600, 1000);

                    TD.SetHeights(0, 0, heights);
                    Material terrainMat = new Material(Shader.Find("Nature/Terrain/Standard"));
                    terrain2.materialTemplate = terrainMat;
                    TD.size = new Vector3(1000, 600, 1000);
                }

                if (GUILayout.Button("Setup Your Own Buildings Quickly?"))
                {

                    foreach (GameObject gameO in Selection.gameObjects)
                    {
                        Vector3 size = BoundsUtils.CalculateSize(gameO);
                        BuildingType buildingType = null;

                        //check if there is already a BuildingType component on the building
                        if (gameO.GetComponent<BuildingType>() != null)
                        {
                            //skip this building
                            continue;
                        }

                        buildingType = gameO.AddComponent<BuildingType>();

                       // float YRotationOffset = BuildingUtils.FindFrontRotation(gameO);
                        buildingType.YRotationOffset = 0;
                        buildingType.size = size;
                        buildingType.distanceFromRoad = 0;
                    
                        buildingType.Center = buildingType.transform.InverseTransformPoint(BoundsUtils.CalculateBounds(buildingType.gameObject).center);




                    }
                }


 
                GUILayout.EndArea();
                EditorWindow.focusedWindow.Repaint();
              

            }

            


        }


    }
}
