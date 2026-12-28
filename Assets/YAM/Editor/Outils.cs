using UnityEditor;
using UnityEngine;

namespace Yam.EditorTools
{
    public static class Outils
    {
        public static void Bonjour()
        {
            Debug.Log("YAM " + Application.unityVersion + " " + PlayerSettings.colorSpace);
        }
    }
}
