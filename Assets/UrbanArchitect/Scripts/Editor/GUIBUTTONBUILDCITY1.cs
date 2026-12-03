using GraphModel;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Szuszi;
using UnityEditor;
using UnityEngine;
using static PlasticPipe.PlasticProtocol.Messages.Serialization.ItemHandlerMessagesSerialization;

namespace RickysSoftware
{
    [CustomEditor(typeof(UrbanArchitectGenerator))]

    public class GUIBUTTONBUILDCITY1 : Editor
    {
        public float size;
        public bool roadsPlaced;
        public bool DataGenerated;
        
        public override void OnInspectorGUI()
        {

            UrbanArchitectGenerator CityGen = (UrbanArchitectGenerator)target;
            CityGen.cityGenerator = CityGen.GetComponent<CityGenerator>();
            DrawDefaultInspector();

            // *** SECTION: Road Building ***
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Road Building", EditorStyles.boldLabel);
            if (ActionButton("Build Roads", "Build the current graph into roads, sidewalks, intersections, and road decals."))
            {//look for terrain
                if (Terrain.activeTerrain == null)
                {
                    //make sealevel = -999
                    CityGen.Sealevel = -999;

                }
                GraphNodeEditor.CleanUpDuplicateNodes();
                ClearRoadsOnly(CityGen);
                CityGen.finished = false;
                FindAnyObjectByType<Smoothit>();

                CityGen.BuildACity(true);
                CityGen.cityGenerator.GenBlocks();
                GraphNodeEditor.ResetSelectedNode();
            }
            if (ActionButton("Generate Road Segments", "Generate a new road graph, then build its road meshes."))
            {//look for terrain
                GraphNodeEditor.BeginGraphUndo("Generate Road Segments");
                if (Terrain.activeTerrain == null)
                {
                    //make sealevel = -999
                    CityGen.Sealevel = -999;

                }
                CityGen.UpdateNodeDrawMode();
                GraphNodeEditor.CleanUpDuplicateNodes();

                CityGen.finished = false;
                FindAnyObjectByType<Smoothit>();
                CityGen.GenerateMapOverExisting();
                CityGen.GenerateMapOverExisting();

                CityGen.UpdateNodeDrawMode();
                GraphNodeEditor.CleanUpDuplicateNodes();
                CityGen.UpdateNodeDrawMode();
                GraphNodeEditor.CleanUpDuplicateNodes();
                //GraphNodeEditor.UpdateGraph();
                CityGen.cityGenerator.roadGraph.SaveGraph(CityGen.cityGenerator.roadGraph);
                GraphNodeEditor.CommitGraphUndo();
                CityGen.UpdateNodeDrawMode();
                GraphNodeEditor.CleanUpDuplicateNodes();
                ClearRoadsOnly(CityGen);
                CityGen.cityGenerator.roadGraph.LoadGraph();
                CityGen.finished = false;

                CityGen.BuildACity(true);




            }
            if (ActionButton("Create / Refresh Movement Paths", "Create editable vehicle and pedestrian paths from the current roads and sidewalks."))
            {
                UAPathNetwork pathNetwork = CityGen.GetComponent<UAPathNetwork>();
                if (pathNetwork == null)
                    pathNetwork = Undo.AddComponent<UAPathNetwork>(CityGen.gameObject);

                Undo.RecordObject(pathNetwork, "Generate Movement Paths");
                pathNetwork.RebuildFromGenerator(CityGen);
                EditorUtility.SetDirty(pathNetwork);
                Selection.activeObject = pathNetwork;
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Generate a city instantly.", EditorStyles.boldLabel);

            EditorGUILayout.LabelField("Tip:Generate Segments or place nodes first", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            bool useGeneratedBuildings = EditorGUILayout.Toggle(
                new GUIContent("Use Generated Buildings", "Use procedural generated buildings instead of building prefabs for Instant City."),
                CityGen.instantCityUseGeneratedBuildings);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(CityGen, "Change Instant City Building Mode");
                CityGen.instantCityUseGeneratedBuildings = useGeneratedBuildings;
                EditorUtility.SetDirty(CityGen);
            }

            if (ActionButton("Instant City", "Generate roads, buildings, signs, side objects, and terrain carving in one pass."))
            {
                bool hasActiveTerrain = Terrain.activeTerrain != null;
                //look for terrain
                if (!hasActiveTerrain)
                {
                    //make sealevel = -999
                    CityGen.Sealevel = -999;

                }
                //remember city size
                Vector3 citySizeTemp = CityGen.cityGenerator.Size;
                //remember world size
                Vector3 worldSizeTemp = CityGen.cityGenerator.WorldSize;
                //set world size
                CityGen.cityGenerator.WorldSize = citySizeTemp * CityGen.cityGenerator.generationSizeMultiplier;
            

                if (CityGen.cityGenerator.roadGraph == null || CityGen.cityGenerator.roadGraph.MajorEdges.Count< 1 && CityGen.cityGenerator.roadGraph.MinorEdges.Count < 1)
                {
                   
                    CityGen.UpdateNodeDrawMode();
                    GraphNodeEditor.CleanUpDuplicateNodes();

                    CityGen.finished = false;
                    FindAnyObjectByType<Smoothit>();
                    CityGen.GenerateMapOverExisting();
                    CityGen.GenerateMapOverExisting();
                    CityGen.UpdateNodeDrawMode();
                    GraphNodeEditor.CleanUpDuplicateNodes();
                    CityGen.UpdateNodeDrawMode();
                    GraphNodeEditor.CleanUpDuplicateNodes();
                    //GraphNodeEditor.UpdateGraph();
                    CityGen.cityGenerator.roadGraph.SaveGraph(CityGen.cityGenerator.roadGraph);
                    CityGen.UpdateNodeDrawMode();
                    GraphNodeEditor.CleanUpDuplicateNodes();
                    ClearRoadsOnly(CityGen);
                    CityGen.cityGenerator.roadGraph.LoadGraph();
                    CityGen.finished = false;
                }

                CityGen.UpdateNodeDrawMode();
                GraphNodeEditor.CleanUpDuplicateNodes();

                CityGen.cityGenerator.roadGraph.SaveGraph(CityGen.cityGenerator.roadGraph);
                CityGen.UpdateNodeDrawMode();
                GraphNodeEditor.CleanUpDuplicateNodes();
                ClearRoadsOnly(CityGen);
                CityGen.ClearBuildings();
                CityGen.ClearSigns();
                CityGen.ClearSideObjects();
                CityGen.cityGenerator.roadGraph.LoadGraph();
                //build roads
                CityGen.finished = false;
                
                CityGen.BuildACity(true);
                // Lot generation is independent of terrain carving. Pro still performs its
                // terrain pass below, while terrain-free scenes can build footprint lots now.
                CityGen.cityGenerator.GenBlocks();
                GraphNodeEditor.ResetSelectedNode();

                // Generate the initial buildings once. A terrain rebuild needs this pass
                // to collect footprint data; terrain-free cities need no second pass.
                CityGen.LockedCurves.Clear();
                if (CityGen.instantCityUseGeneratedBuildings)
                    CityGen.GenerateProceduralBuildingsOnly();
                else
                    CityGen.GenerateGOs();
                
                //place signs
                for (int jjk = 0; jjk < CityGen.BuildingDensity; jjk++)
                {
                    CityGen.LockedCurves.Clear();
                    CityGen.PlaceSigns();
                }

                //place sideobjects
                for (int jjk = 0; jjk < CityGen.BuildingDensity; jjk++)
                {
                    CityGen.LockedCurves.Clear();
                    CityGen.PlaceSideObjects();
                }

                //restore the city size to the original value
                CityGen.cityGenerator.Size = citySizeTemp;
                //restore the world size to the original value
                CityGen.cityGenerator.WorldSize = worldSizeTemp;

                if (CityGen.instantCityUseGeneratedBuildings)
                    CityGen.RemovePrefabBuildingsFromGeneratedCity();
                GraphNodeEditor.ResetSelectedNode();


            }
            EditorGUILayout.Space();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("New test feature(not fully implemented yet)", EditorStyles.boldLabel);


            if (ActionButton("Test Procedural building", "Create a test procedural building footprint for previewing the building mesh pipeline."))
            {
                List<Vector3> buildingPoints = new()
{
    new(-5f, 0f, -3f),
    new( 5f, 0f, -3f),
    new( 5f, 0f,  0.5f),
    new( 2.5f, 0f,  0.5f),
    new( 2.5f, 0f,  3f),
    new(-5f, 0f,  3f),
};

                GameObject go =  CityGen.GenerateBuildingFootprint(buildingPoints, Vector3.zero, 25, true);
                CityGen.ExtrudeBuildingMesh(go, 10, 0, CityGen.BuildingWallMat);

            }
            EditorGUILayout.Space();





            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Save and Load your Graph", EditorStyles.boldLabel);

            if (ActionButton("Save Graph", "Save the current road graph."))
            {
                CityGen.UpdateNodeDrawMode();
                GraphNodeEditor.CleanUpDuplicateNodes();
                
                if (CityGen.cityGenerator.roadGraph == null)
                {
                    CityGen.cityGenerator.roadGraph = CityGen.GetComponent<Graph>();
                }

                CityGen.cityGenerator.roadGraph.SaveGraph(CityGen.cityGenerator.roadGraph);
            }
            if (ActionButton("Load Graph", "Load the saved road graph and refresh node visuals."))
            {
                if (CityGen.cityGenerator.roadGraph == null)
                {
                    CityGen.cityGenerator.roadGraph = CityGen.GetComponent<Graph>();
                }

                CityGen.cityGenerator.roadGraph.LoadGraph();
                CityGen.UpdateNodeDrawMode();
                GraphNodeEditor.CleanUpDuplicateNodes();

            }





            // *** SECTION: Buildings ***
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Buildings", EditorStyles.boldLabel);

            if (ActionButton("Generate Blocks", "Generate block and lot geometry from the current road graph without placing buildings."))
            {
                CityGen.cityGenerator.GenBlocks();
            }

            if (ActionButton("Place Buildings", "Fill existing lots with building prefabs, or use roadside placement when no lots exist."))
            {//look for terrain
                if (Terrain.activeTerrain == null)
                {
                    //make sealevel = -999
                    CityGen.Sealevel = -999;

                }
                for (int jjk = 0; jjk < CityGen.BuildingDensity; jjk++)
                {
                    CityGen.LockedCurves.Clear();
                    CityGen.GenerateGOs();
                }
                //CityGen.CarveBuildingFootprints();
                //CityGen.AdjustTerrain();
                CityGen.GetNewHeightForBuilding();

            }

            if (ActionButton("Place Generated Buildings Only", "Spawn only rectangular Vector3 footprint buildings, without using building prefabs."))
            {
                CityGen.GenerateProceduralBuildingsOnly();
                CityGen.GetNewHeightForBuilding();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Spawned Building Adjustments", EditorStyles.boldLabel);
            CityGen.applyBuildingAdjustmentsToPrefabs = EditorGUILayout.Toggle(
                "Also Apply To Prefabs", CityGen.applyBuildingAdjustmentsToPrefabs);
            CityGen.allBuildingsRotationOffset = EditorGUILayout.Slider(
                "All Buildings Rotation Offset", CityGen.allBuildingsRotationOffset, 0f, 360f);
            CityGen.allBuildingsHeightOffset = EditorGUILayout.FloatField(
                "All Buildings Height Offset", CityGen.allBuildingsHeightOffset);
            CityGen.allBuildingsDistanceFromRoad = EditorGUILayout.FloatField(
                "All Buildings Distance From Road", CityGen.allBuildingsDistanceFromRoad);
            EditorGUILayout.HelpBox("These actions affect spawned buildings. Enable Apply Building Adjustments To Prefabs in the inspector to also update matching prefab assets.", MessageType.Info);

            if (ActionButton("Apply Rotation To All Buildings", "Apply the rotation offset to all spawned buildings."))
            {
                CityGen.ApplyRotationOffsetToAllBuildings();
            }

            if (ActionButton("Apply Height To All Buildings", "Apply the height offset to all spawned buildings."))
            {
                CityGen.ApplyHeightOffsetToAllBuildings();
            }

            if (ActionButton("Apply Distance To All Buildings", "Move all spawned buildings to the configured distance from their roads."))
            {
                CityGen.ApplyDistanceFromRoadToAllBuildings();
            }

            if (ActionButton("Generate Buildings from Lots", "Generate scaled building prefabs to fill the current lot layout."))
            {
                CityGen.cityGenerator.GenBlocks();
                CityGen.GenerateGOs();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Roadside Objects", EditorStyles.boldLabel);

            if (ActionButton("Place Signs", "Spawn sign prefabs along regular road sidewalks."))
            {//look for terrain
                if (Terrain.activeTerrain == null)
                {
                    //make sealevel = -999
                    CityGen.Sealevel = -999;

                }
                for (int jjk = 0; jjk < CityGen.BuildingDensity; jjk++)
                {
                    CityGen.LockedCurves.Clear();
                    CityGen.PlaceSigns();
                }
               CityGen.GetNewHeightForBuilding();
            }

            if (ActionButton("Place SideObjects", "Spawn side-object prefabs along regular road sidewalks."))
            {//look for terrain
                if (Terrain.activeTerrain == null)
                {
                    //make sealevel = -999
                    CityGen.Sealevel = -999;

                }
                for (int jjk = 0; jjk < CityGen.BuildingDensity; jjk++)
                {
                    CityGen.LockedCurves.Clear();
                    CityGen.PlaceSideObjects();
                }
                CityGen.GetNewHeightForBuilding();
            }

            if (ActionButton("Clear Signs", "Delete generated sign objects only."))
            {
                CityGen.ClearSigns();
            }

            if (ActionButton("Clear SideObjects", "Delete generated side objects only."))
            {
                CityGen.ClearSideObjects();
            }

            // *** SECTION: Reset and Clear ***
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Reset & Clear", EditorStyles.boldLabel);

            // *** CHANGE: Enhanced Reset button with comprehensive cleanup ***
            if (ActionButton("Reset (Clear Everything)", "Delete all generated city objects and restore the generation state."))
            {
                // Show confirmation dialog
                if (EditorUtility.DisplayDialog("Reset City",
                    "This will clear ALL data including:\n" +
                    "- All nodes (manual and generated)\n" +
                    "- All road meshes\n" +
                    "- All blocks and buildings\n" +
                    "- Graph data\n\n" +
                    "Are you sure?", "Yes, Reset", "Cancel"))
                {
                    PerformFullReset(CityGen);
                }
            }

            // *** NEW: Clear just roads, keep buildings ***
            if (ActionButton("Clear Roads Only", "Delete generated roads, sidewalks, intersections, and road decals."))
            {
                ClearRoadsOnly(CityGen);
            }

            if (ActionButton("Clear Buildings", "Delete generated buildings while keeping signs and side objects."))
            {
                CityGen.ClearBuildings();
            }
            
            // *** SECTION: Finalize and Backup ***
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Finalize & Backup", EditorStyles.boldLabel);
            
            if (ActionButton("Finalize City", "Run final cleanup and terrain/building conformance for the generated city."))
            {//look for terrain
                if (Terrain.activeTerrain != null)
                {
                    CityGen.FinalizeCity();

                }
                
            }

            if (ActionButton("Backup Terrains (Highly Recommended!)", "Create a backup of active terrain heightmaps before editing."))
            {
                if (Terrain.activeTerrain != null)
                {
                  CityGen.TerrainBackup(); 
                }
            }
            if (ActionButton("Restore Terrain Only", "Restore terrain heightmaps from the saved backup."))
            {
                if (Terrain.activeTerrain != null)
                {

                    CityGen.TerrainRestore();
                }
                
            }
        }

        /// <summary>
        /// *** NEW: Comprehensive reset that clears ALL data ***
        /// This ensures a completely clean slate for new generation
        /// </summary>
        private void PerformFullReset(UrbanArchitectGenerator CityGen)
        {
            
            CityGenerator generator = CityGen.cityGenerator; if (generator == null) generator = CityGen.GetComponent<CityGenerator>();
            
            // 1. Reset runtime state (clears graph data, blocks, etc.)
            if (generator != null)
            {
                generator.ResetRuntimeState(true, true);

                // Clear blocks explicitly
                generator.blocks?.Clear();
                generator.blockNodes?.Clear();
            }

            // 2. Clear the graph completely
            if (CityGen.TryGetComponent(out Graph roadGraph))
            {
                roadGraph.ClearGraphData();
                EditorUtility.SetDirty(roadGraph);
            }

            if (CityGen.TryGetComponent(out UAPathNetwork pathNetwork))
            {
                pathNetwork.ClearPaths();
                EditorUtility.SetDirty(pathNetwork);
            }

            // 3. Handle DirtRoadGraph
            if (CityGen.dirtRoadGraph != null)
            {
                DestroyImmediate(CityGen.GetComponent<DirtRoadGraph>());
                CityGen.gameObject.AddComponent<DirtRoadGraph>();
            }

            // 4. Clear buildings and roadside objects
            CityGen.ClearBuildings();
            CityGen.ClearSigns();
            CityGen.ClearSideObjects();

            // 5. Destroy road mesh objects
            DestroyImmediate(GameObject.Find("Spline - Roads"));
            DestroyImmediate(GameObject.Find("roads_P"));
            DestroyImmediate(GameObject.Find("Blocks_P"));

            // 6. Clear all tracking lists
            CityGen.positionsOfNodes.Clear();
            CityGen.NormalListOfNodes.Clear();
            CityGen.nodes.Clear();
            CityGen.activeNodes.Clear();
            CityGen.roadSpots.Clear();
            CityGen.addedNodesToRoads.Clear();
            CityGen.nodesV3sList.Clear();
            CityGen.rbHistory.Clear();
            CityGen.iData.Clear();
            
            // 7. Clear bounds history
            if (generator != null)
            {
                generator.boundsHistory.Clear();
                generator.boundsHistory2.Clear();
            }

            // 8. Clear traffic lights and stop signs
            CityGen.traffic_lights_count = 0;
            CityGen.traffic_lights_list.Clear();
            CityGen.stop_signs_count = 0;
            CityGen.stop_signs_list.Clear();

            // 9. Restore terrain
            CityGen.TerrainRestore();

            // 10. Reset GraphNodeEditor state (clears manual node tracking)
            GraphNodeEditor.ResetSelectedNode();

            // 11. Delete saved graph file to ensure fresh start
            string graphFilePath = Path.Combine(Application.persistentDataPath, "graphData.json");
            if (File.Exists(graphFilePath))
            {
                File.Delete(graphFilePath);
            }

        }

        /// <summary>
        /// *** NEW: Clear only roads, keeping buildings ***
        /// Useful for regenerating roads while keeping placed buildings
        /// </summary>
        private void ClearRoadsOnly(UrbanArchitectGenerator CityGen)
        {
            
            // Destroy road mesh objects
            DestroyImmediate(GameObject.Find("Spline - Roads"));
            DestroyImmediate(GameObject.Find("roads_P"));
            DestroyImmediate(GameObject.Find("Blocks_P"));

            // Clear road tracking data
            CityGen.positionsOfNodes.Clear();
            CityGen.NormalListOfNodes.Clear();
            CityGen.nodes.Clear();
            CityGen.activeNodes.Clear();
            CityGen.roadSpots.Clear();
            CityGen.addedNodesToRoads.Clear();
            CityGen.nodesV3sList.Clear();

            // Reset GraphNodeEditor state
            GraphNodeEditor.ResetSelectedNode();

        }

        private void OnSceneGUI()
        {

            UrbanArchitectGenerator CityGen = (UrbanArchitectGenerator)target;
            CityGenerator CityGen2 = CityGen.GetComponent<CityGenerator>();
            if (CityGen2.genReady) 
            {
                CityGen.UpdateNodeDrawMode();
                GraphNodeEditor.CleanUpDuplicateNodes();

                //GraphNodeEditor.UpdateGraph();
                CityGen.cityGenerator.roadGraph.SaveGraph(CityGen.cityGenerator.roadGraph);
                CityGen.cityGenerator.roadGraph.LoadGraph();
                CityGen2.genReady = false;
                CityGen2.genDone = false;
                CityGen.UpdateNodeDrawMode();
                GraphNodeEditor.CleanUpDuplicateNodes();

            }
            UrbanArchitectGenerator gizmoMover = (UrbanArchitectGenerator)target;

            // Use Handles.PositionHandle to make the gizmo movable
            EditorGUI.BeginChangeCheck();
            Vector3 newPosition = Handles.PositionHandle(gizmoMover.gizmoPosition + gizmoMover.transform.position, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(gizmoMover, "Move Gizmo");
                gizmoMover.gizmoPosition = newPosition - gizmoMover.transform.position;
            }

            // Draw lines or shapes if needed
            Handles.color = UnityEngine.Color.green;
            Handles.DrawLine(gizmoMover.transform.position, gizmoMover.gizmoPosition + gizmoMover.transform.position);

            Vector3 mousePosition = Event.current.mousePosition;
            mousePosition.y = SceneView.currentDrawingSceneView.camera.pixelHeight - mousePosition.y;
            mousePosition = SceneView.currentDrawingSceneView.camera.ScreenToWorldPoint(mousePosition);
            mousePosition.y = 0;
            
            float i = 1;
            float j = 1;
            if (Event.current.keyCode == KeyCode.Plus || Event.current.keyCode == KeyCode.KeypadPlus)
            {
                if (Event.current.type == EventType.KeyUp)
                {
                    i++;
                    size += 50 * i;
                    CityGen2.Size = new Vector3(Mathf.Clamp(size, 100, 16000), Mathf.Clamp(size, 100, 16000), Mathf.Clamp(size, 100, 16000));
                }
            }
            if (Event.current.keyCode == KeyCode.Minus || Event.current.keyCode == KeyCode.KeypadMinus)
            {
                if (Event.current.type == EventType.KeyUp)
                {
                    j++;
                    size -= 50 * j;
                    CityGen2.Size = new Vector3(Mathf.Clamp(size, 100, 16000), Mathf.Clamp(size, 100, 16000), Mathf.Clamp(size, 100, 16000));
                }
            }
            if (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
            {
                if (Event.current.type == EventType.KeyUp)
                {

                    Smoothit smooth = FindAnyObjectByType<Smoothit>();
                    smooth.grabAllTerrains();
               
                if (Terrain.activeTerrain == null)
                        {
                            //make sealevel = -999
                            CityGen.Sealevel = -999;

                        }
                    //remember city size
                    Vector3 citySizeTemp = CityGen.cityGenerator.Size;
                    //remember world size
                    Vector3 worldSizeTemp = CityGen.cityGenerator.WorldSize;
                    //set world size
                    CityGen.cityGenerator.WorldSize = citySizeTemp * CityGen.cityGenerator.generationSizeMultiplier;

                    if (CityGen.cityGenerator.roadGraph == null || CityGen.cityGenerator.roadGraph.MajorEdges.Count < 1 && CityGen.cityGenerator.roadGraph.MinorEdges.Count < 1)
                    {
               
                        CityGen.UpdateNodeDrawMode();
                        GraphNodeEditor.CleanUpDuplicateNodes();

                        CityGen.finished = false;
                        CityGen.GenerateMapOverExisting();

                        CityGen.UpdateNodeDrawMode();
                        GraphNodeEditor.CleanUpDuplicateNodes();
                        CityGen.UpdateNodeDrawMode();
                        GraphNodeEditor.CleanUpDuplicateNodes();
                        //GraphNodeEditor.UpdateGraph();
                        CityGen.cityGenerator.roadGraph.SaveGraph(CityGen.cityGenerator.roadGraph);
                        CityGen.UpdateNodeDrawMode();
                        GraphNodeEditor.CleanUpDuplicateNodes();
                        ClearRoadsOnly(CityGen);
                        CityGen.cityGenerator.roadGraph.LoadGraph();
                        CityGen.finished = false;
                    }

                    CityGen.UpdateNodeDrawMode();
                    GraphNodeEditor.CleanUpDuplicateNodes();

                    CityGen.cityGenerator.roadGraph.SaveGraph(CityGen.cityGenerator.roadGraph);
                    CityGen.UpdateNodeDrawMode();
                    GraphNodeEditor.CleanUpDuplicateNodes();
                    ClearRoadsOnly(CityGen);
                    CityGen.cityGenerator.roadGraph.LoadGraph();
                    //build roads
                    CityGen.finished = false;
                    CityGen.BuildACity(true);
                    //GraphNodeEditor.UpdateGraph();
                    //CityGen.cityGenerator.GenBlocks();
                    GraphNodeEditor.ResetSelectedNode();

                    //generate buildings
                    for (int jjk = 0; jjk < 2; jjk++)
                    {
                        CityGen.LockedCurves.Clear();
                        CityGen.GenerateGOs();
                    }

                    //place signs
                    for (int jjk = 0; jjk < CityGen.BuildingDensity; jjk++)
                    {
                        CityGen.LockedCurves.Clear();
                        CityGen.PlaceSigns();
                    }

                    //place sideobjects
                    for (int jjk = 0; jjk < CityGen.BuildingDensity; jjk++)
                    {
                        CityGen.LockedCurves.Clear();
                        CityGen.PlaceSideObjects();
                    }

                    //CityGen.CarveBuildingFootprints();
                    //CityGen.GetNewHeightForBuilding();

                    //restore the city size to the original value
                    CityGen.cityGenerator.Size = citySizeTemp;
                    //restore the world size to the original value
                    CityGen.cityGenerator.WorldSize = worldSizeTemp;
                    //done
                }
            }

            if (Event.current.keyCode == KeyCode.B)
            {
                {
                    if (Event.current.type == EventType.KeyUp)
                    {
                        for (int jjk = 0; jjk < CityGen.BuildingDensity; jjk++)
                        {
                            CityGen.GenerateGOs();
                        }
                        CityGen.CarveBuildingFootprints();
                        CityGen.GetNewHeightForBuilding();


                    }
                }

            }


        }

        private static bool ActionButton(string label, string tooltip)
        {
            return GUILayout.Button(new GUIContent(label, tooltip));
        }

        public void LoadTerrainData(string filePath, string texturesPath, Terrain terrain)
        {
            TerrainData terrainData = terrain.terrainData;

            // Load Heights
            float[,] heights;
            int heightMapResolution;

            if (File.Exists(filePath))
            {
                using (BinaryReader reader = new(File.Open(filePath, FileMode.Open)))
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

                using (BinaryReader reader = new(File.Open(texturesPath, FileMode.Open)))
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
    }
}
