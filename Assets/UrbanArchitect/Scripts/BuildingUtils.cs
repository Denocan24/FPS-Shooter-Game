using UnityEngine;
namespace RickysSoftware
{
    public static class BuildingUtils
    {

        public static float FindFrontRotation(GameObject building)
        {
            //Check if the root transform has a a mesh filter
            MeshFilter meshFilter = building.GetComponent<MeshFilter>();
            //if it does, get the mesh
            Mesh mesh = null;
            Vector3[] vertices = null;
            int[] triangles = null;
            if (meshFilter != null)
            {
                mesh = meshFilter?.sharedMesh;
                vertices = mesh?.vertices;
                triangles = mesh?.triangles;
            }

            if (vertices == null || triangles == null)
            {
                foreach (Transform child in building.transform)
                {
                    float childRotation = FindFrontRotation(child.gameObject);
                    if (childRotation != 0f)
                    {
                        return childRotation;
                    }
                }
                return 0f;
            }

            int largestFaceIndex = -1;
            float largestArea = -1f;

            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 v1 = vertices[triangles[i]];
                Vector3 v2 = vertices[triangles[i + 1]];
                Vector3 v3 = vertices[triangles[i + 2]];

                float area = Vector3.Cross(v2 - v1, v3 - v1).magnitude / 2f;

                if (area > largestArea)
                {
                    largestArea = area;
                    largestFaceIndex = i;
                }
            }

            if (largestFaceIndex < 0)
            {
                return 0f;
            }

            Vector3 v1l = building.transform.TransformPoint(vertices[triangles[largestFaceIndex]]);
            Vector3 v2l = building.transform.TransformPoint(vertices[triangles[largestFaceIndex + 1]]);
            Vector3 v3l = building.transform.TransformPoint(vertices[triangles[largestFaceIndex + 2]]);

            Vector3 normal = Vector3.Cross(v2l - v1l, v3l - v1l).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(Vector3.forward, normal).normalized;

            float YRoT = Quaternion.FromToRotation(Vector3.forward, forward).eulerAngles.y;
            //use a switch statement to return the correct rotation based on the Y rotation and 90 degree increments
            switch (YRoT)
            {
                case < 45:
                    return 0;
                case < 135:
                    return 90;
                case < 225:
                    return 180;
                case < 315:
                    return 270;
                default:
                    return 0;

            }
        }

    }
}
