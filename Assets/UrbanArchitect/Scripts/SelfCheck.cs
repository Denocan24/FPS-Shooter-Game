using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace RickysSoftware
{
    [ExecuteAlways]
    public class SelfCheck : MonoBehaviour
    {
        public UrbanArchitectGenerator generator;




        public List<Collider> cols = new List<Collider>();
        public List<Collider> colliders(Transform trans, Vector3 size, Quaternion rotation)
        {

            List<Collider> result = new List<Collider>();

            RaycastHit[] hits = Physics.BoxCastAll(trans.position, size / 1.88f, Vector3.down, rotation);


            foreach (RaycastHit hit in hits)
            {
                Collider collider = hit.collider;

                if (result.Contains(collider))
                    continue;
                if (collider == trans.GetComponent<Collider>())
                    continue;

                // Skip Terrains
                Terrain terrain = collider.GetComponent<Terrain>();
                if (terrain != null)
                    continue;
                // If hit road
                UrbanArchitectRoad Road = collider.GetComponent<UrbanArchitectRoad>();

                if (Road != null)
                {
                    result.Add(trans.GetComponent<Collider>());
                    continue;
                }
                if (hit.collider.gameObject.GetComponent<BuildingType>() == null)
                {

                    continue;



                }







                result.Add(trans.GetComponent<Collider>());




            }


            return result;
        }

        public void Check()
        {
            if (generator == null)
            {
                generator = (UrbanArchitectGenerator)GameObject.FindAnyObjectByType(typeof(UrbanArchitectGenerator));
            }

            foreach (BuildingType building in UnityEngine.Object.FindObjectsByType(typeof(BuildingType), FindObjectsSortMode.None))
            {
                if (building != null)
                {


                    cols = colliders(building.transform, building.size, building.transform.rotation);

                }
                if (cols.Count > 0)
                {
                    for (int i = 0; i < cols.Count; i++)
                    {
                        if (cols[i] != null)
                        {
                            DestroyImmediate(cols[i].transform.gameObject);
                        }


                    }
                }

            }

        }




    }
}



