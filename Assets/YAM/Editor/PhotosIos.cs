#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace Yam.EditorTools
{
    /// iPhone et iPad : phrase montrée quand YAM Camera demande à ajouter une photo. Le jeu ne lit jamais la photothèque.
    static class PhotosIos
    {
        [PostProcessBuild(5)]
        static void Add(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            var file = Path.Combine(path, "Info.plist");
            var d = new PlistDocument();
            d.ReadFromFile(file);
            d.root.SetString("NSPhotoLibraryAddUsageDescription", "YAM World enregistre dans vos photos les images prises avec YAM Camera, seulement quand vous le demandez.");
            d.WriteToFile(file);
        }
    }
}
#endif
