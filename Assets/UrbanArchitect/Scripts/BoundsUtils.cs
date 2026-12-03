using UnityEngine;

namespace RickysSoftware
{
    public static class BoundsUtils
    {
        public static Bounds CalculateBounds(GameObject obj)
        {
            Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                // Return some default bounds if there are no renderers
                return new Bounds(obj.transform.position, Vector3.zero);
            }

            Bounds bounds = new Bounds(renderers[0].bounds.center, Vector3.zero);

            foreach (Renderer renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }

        public static Vector3 CalculateSize(GameObject obj)
        {
            return CalculateBounds(obj).size;
        }

        public static Vector3 CalculateCenter(GameObject obj)
        {
            return CalculateBounds(obj).center;
        }
    }
}
