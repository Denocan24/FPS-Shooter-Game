using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace RickysSoftware
{
    public class UrbanArchitectRoad : MonoBehaviour
    {
        public Material roadMaterial;
        public Material sidewalkMaterial;
        public float roadWidth = 10f;
        public int roadLanes = 2;
        private Roader roader;
        public List<Vector3> roadNodes = new List<Vector3>();
        public bool intersection;
        public bool roundabout;
        public Vector3 Center;
        public UrbanArchitectRoad previous;
        public UrbanArchitectRoad next;
        public GameObject road;



        public void SetRoadMaterial(Material material)
        {
            roadMaterial = material;
            GetComponent<MeshRenderer>().materials[0] = roadMaterial;
        }

        public void SetSidewalkMaterial(Material material)
        {
            sidewalkMaterial = material;
            GetComponent<MeshRenderer>().materials[1] = sidewalkMaterial;
        }

        public void SetRoadWidth(float width)
        {
            roader.roadWidth = width;
        }

        public void CreateRoad()
        {
            if(roader == null)
            {
                FindRoader();
                return;
            }
            //convert the vector3 list to a list of Center Bool Pairs
            List<CenterBoolPair> pairs = new List<CenterBoolPair>();
            for (int i = 0; i < roadNodes.Count; i++)
            {
                //create the centerboolpair
                CenterBoolPair pair = new CenterBoolPair();
                pair.Center = roadNodes[i];
                
                pairs.Add(pair);
            }
            roader.roadMaterial = roadMaterial;
            

        }

        public void FindRoader()
        {
            roader = GameObject.Find("Urban Architect").GetComponent<Roader>();
            if(roader == null)
            {
                Debug.LogError("Urban Architect not found in scene");
            }
        }

        public void createIntersection()
        {
            if (roader == null)
            {
                FindRoader();
                return;
            }
            //convert the vector3 list to a list of Center Bool Pairs
            List<CenterBoolPair> pairs = new List<CenterBoolPair>();
            for (int i = 0; i < roadNodes.Count; i++)
            {
                //create the centerboolpair
                CenterBoolPair pair = new CenterBoolPair();
                pair.Center = roadNodes[i];
                pairs.Add(pair);
            }
            roader.IntersectionMaterial = roadMaterial;
            roader.GenerateRoadIntersection(roadNodes, Center);
            
        }

        public void createRoundabout()
        {
            if (roader == null)
            {
                FindRoader();
                return;
            }
            //convert the vector3 list to a list of Center Bool Pairs
            List<CenterBoolPair> pairs = new List<CenterBoolPair>();
            for (int i = 0; i < 9; i++)
            {
                //create the centerboolpairs for the roundabout in the form of a circle around the center
                CenterBoolPair pair = new CenterBoolPair();
                pair.Center = new Vector3(Center.x + Mathf.Cos(i * 40 * Mathf.Deg2Rad) * roadWidth, Center.y, Center.z + Mathf.Sin(i * 40 * Mathf.Deg2Rad) * roadWidth);
                pairs.Add(pair);

            }
            roader.roadMaterial = roadMaterial;
            
        }

        //method to edit the road
        public void EditRoad()
        {
            //remove the current road mesh
            if (Application.isPlaying) Destroy(road); else DestroyImmediate(road);
            //create a new road
            CreateRoad();

            if (roader == null)
            {
                FindRoader();
                return;
            }
            //convert the vector3 list to a list of Center Bool Pairs
            List<CenterBoolPair> pairs = new List<CenterBoolPair>();
            for (int i = 0; i < roadNodes.Count; i++)
            {
                //create the centerboolpair
                CenterBoolPair pair = new CenterBoolPair();
                pair.Center = roadNodes[i];
                pairs.Add(pair);
            }
            roader.roadMaterial = roadMaterial;
           
        }



    }
}
