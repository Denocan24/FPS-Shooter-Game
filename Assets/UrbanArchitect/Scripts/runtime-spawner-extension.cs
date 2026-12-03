using UnityEngine;
using GraphModel;
using RickysSoftware;

namespace RickysSoftware
{
    public class RuntimeSpawnerUA_Extension : MonoBehaviour
    {
        // Reference to the original RuntimeSpawnerUA script
        public RuntimeSpawnerUA runtimeSpawner;
        
        // Reference to our GraphEditor script
        
        // Reference to other components
        private UrbanArchitectGenerator urbanGenerator;
        private Graph roadGraph;
        public Transform player;
        public Vector3 playerStartPosition;
        public float playerDistance = 0;

        
     
        
        private void Start()
        {
            if (runtimeSpawner == null)
            {
                runtimeSpawner = GetComponent<RuntimeSpawnerUA>();
            }

            //generate segments
            urbanGenerator = runtimeSpawner.CityGen;
            roadGraph = urbanGenerator.GetComponent<Graph>();
            urbanGenerator.finished = false;
            urbanGenerator.GenerateMapOverExisting();
            //build roads
            urbanGenerator.finished = false;
            urbanGenerator.BuildACity(true);







        }

        private void Update()
        {
            // Add keyboard shortcuts for common operations
           // if (Keyboard.current != null)
            {
                // Generate roads from graph with G key
                //if (Keyboard.current[generateRoadsKey].wasPressedThisFrame)
                //{

                //}

                // Save graph with Ctrl+S
                //if (Keyboard.current.ctrlKey.isPressed && Keyboard.current[saveGraphKey].wasPressedThisFrame)
                //{

                //}

                // Load graph with Ctrl+L
                //if (Keyboard.current.ctrlKey.isPressed && Keyboard.current[loadGraphKey].wasPressedThisFrame)
                //{

                //}

                // Toggle between major and minor node creation with T key
                // if (Keyboard.current[toggleNodeTypeKey].wasPressedThisFrame)
                //{

                //}
                //spawn city at the center of the player every 1000 meters.
                urbanGenerator.cityGenerator.Size = new Vector3(1000, 1000, 1000);

                playerDistance = Vector3.Distance(playerStartPosition, player.position);
                if (Vector3.Distance(playerStartPosition, player.position) >1000)
                {
                    //change playerStartPosition to the current player position
                    playerStartPosition = player.position;
                    //spawn the city at the player position
                    
                    urbanGenerator.finished = false;
                    urbanGenerator.GenerateMapOverExisting();
                    urbanGenerator.BuildACity(true);
                    urbanGenerator.cityGenerator.Size = new Vector3(10000, 1000, 10000);
                    urbanGenerator.GenerateGOs();
                    if (urbanGenerator.carveBuildingFootprints)
                        urbanGenerator.CarveBuildingFootprints();
                    urbanGenerator.cityGenerator.Size = new Vector3(1000, 1000, 1000);




                }


            }
        }
        
        // Simple debug UI for status and help
        private void OnGUI()
        {
           
            
            GUI.color = Color.black;
            GUI.backgroundColor = new Color(1, 1, 1, 0.8f);
            
            GUILayout.BeginArea(new Rect(10, 10, 300, 150));
            GUILayout.BeginVertical("box");
            
            GUILayout.Label("<b>Graph Editor Controls</b>");
            GUILayout.Label("Ctrl+Click on terrain to add nodes");
            GUILayout.Label("Click nodes to connect them");
            //GUILayout.Label($"Press '{toggleNodeTypeKey}' to toggle node type");
            //GUILayout.Label($"Press '{generateRoadsKey}' to generate roads");
            //GUILayout.Label($"Ctrl+{saveGraphKey} to save, Ctrl+{loadGraphKey} to load");
            
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }
    }
}
