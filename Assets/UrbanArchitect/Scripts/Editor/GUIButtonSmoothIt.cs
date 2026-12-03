using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Szuszi;
namespace RickysSoftware
{
    [CustomEditor(typeof(Smoothit))]
    public class GUIButtonSmoothIt : Editor
    {
        public override void OnInspectorGUI()
        {
            Smoothit Smooth = (Smoothit)target;
            DrawDefaultInspector();

            if (GUILayout.Button("Smooth Changes In Terrain"))
            {

               
               Smooth.GetEditsOnTerrain();
            Smooth.FinallySmoothIt();
            }
           
            if (GUILayout.Button("Restore Terrain"))
            {
                



            }



        }
    }
}