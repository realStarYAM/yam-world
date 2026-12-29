using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yam.EditorTools
{
    /// Prépare la scène et les réglages, puis construit le jeu pour chaque système.
    public static class Projet
    {
        const string Scene = "Assets/YAM/YAM World.unity";

        /// Icônes d'Android, d'iPhone et d'iPad, faites par Outils/icones/faire.py. Le Y seul sert aux très petites tailles.
        static void Icones()
        {
            Texture2D T(string name)
            {
                var path = $"Assets/YAM/Icones/{name}.png";
                if (AssetImporter.GetAtPath(path) is TextureImporter i && (i.textureCompression != TextureImporterCompression.Uncompressed || i.npotScale != TextureImporterNPOTScale.None || i.mipmapEnabled))
                {
                    (i.textureCompression, i.npotScale, i.mipmapEnabled, i.alphaIsTransparency) = (TextureImporterCompression.Uncompressed, TextureImporterNPOTScale.None, false, name == "IconeRonde" || name == "IconeMono");
                    i.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            foreach (var t in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS })
                foreach (var kind in PlayerSettings.GetSupportedIconKinds(t))
                {
                    var all = PlayerSettings.GetPlatformIcons(t, kind);
                    foreach (var i in all)
                        if (i.minLayerCount > 1) i.SetTextures(new[] { T("IconeFond"), T("IconeAdaptative"), T("IconeMono") }.Take(i.maxLayerCount).ToArray()); // fond, dessin, silhouette
                        else i.SetTextures(T(t == NamedBuildTarget.Android && kind.ToString().Contains("Round") ? "IconeRonde" : i.width <= (t == NamedBuildTarget.iOS ? 87 : 36) ? "IconePetite" : "Icone"));
                    PlayerSettings.SetPlatformIcons(t, kind, all);
                }
        }

        [MenuItem("YAM World/Préparer le projet")]
        public static void Preparer()
        {
            if (!File.Exists(Scene))
            {
                var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Jeu").AddComponent<Jeu>();
                EditorSceneManager.SaveScene(s, Scene);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            PlayerSettings.productName = "YAM World";
            PlayerSettings.companyName = "YAMWORLD";
            PlayerSettings.bundleVersion = "0.7.1";
            Police();
            Themes();
            Icones();
            PlayerSettings.Android.bundleVersionCode = Mathf.Max(PlayerSettings.Android.bundleVersionCode, 71);
            PlayerSettings.Android.forceInternetPermission = true; // musiques lues sur Internet, à la demande
            // L'introduction du jeu montre déjà le logo Unity : l'écran automatique ferait doublon.
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color32(11, 11, 20, 255);
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.yamworld.yamworld");
            // Téléphones et tablettes : paysage seulement, dans les deux sens.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            foreach (var t in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS })
            {
                PlayerSettings.SetApplicationIdentifier(t, "com.yamworld.yamworld");
                PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetManagedStrippingLevel(t, ManagedStrippingLevel.Low);
            }
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.androidIsGame = true; // sur grand écran, Android ne respecte le paysage imposé que pour les jeux
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.iOS.hideHomeButton = false;
            // Relevé à la première compilation sur Mac : équipe, signature automatique et numéro de construction.
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            PlayerSettings.iOS.appleDeveloperTeamID = "5R6NU5XNFU";
            if (PlayerSettings.iOS.buildNumber == "0" || PlayerSettings.iOS.buildNumber == "1") PlayerSettings.iOS.buildNumber = "60";
            // Le sélecteur de fichiers utilise UTTypeItem et YAM Camera la photothèque : leurs frameworks doivent être liés.
            if (AssetImporter.GetAtPath("Assets/Plugins/iOS/YamFichiers.mm") is PluginImporter native && native.GetPlatformData(BuildTarget.iOS, "FrameworkDependencies") != "UniformTypeIdentifiers;Photos;")
            {
                native.SetCompatibleWithAnyPlatform(false);
                native.SetCompatibleWithPlatform(BuildTarget.iOS, true);
                native.SetPlatformData(BuildTarget.iOS, "FrameworkDependencies", "UniformTypeIdentifiers;Photos;");
                native.SaveAndReimport();
            }
            PlayerSettings.muteOtherAudioSources = false; // iPhone et iPad : le bouton silencieux coupe le son du jeu
            // Jingle : décompressé d'avance, pour partir exactement avec l'animation. Musiques : lues au fil de l'eau, presque sans mémoire.
            foreach (var (file, load, quality) in new[] { ("Ouverture", AudioClipLoadType.DecompressOnLoad, 0.9f), ("MusiqueJour", AudioClipLoadType.Streaming, 0.7f), ("MusiqueNuit", AudioClipLoadType.Streaming, 0.7f) })
            {
                if (!(AssetImporter.GetAtPath($"Assets/YAM/Resources/Sons/{file}.wav") is AudioImporter sound)) continue;
                var w = sound.defaultSampleSettings;
                if (w.loadType == load && Mathf.Abs(w.quality - quality) < 0.01f) continue;
                (w.loadType, w.compressionFormat, w.quality) = (load, AudioCompressionFormat.Vorbis, quality);
                w.preloadAudioData = load != AudioClipLoadType.Streaming;
                sound.defaultSampleSettings = w;
                sound.SaveAndReimport();
            }
            // Réactions vocales : courtes, prêtes à jouer et lisibles en mémoire pour égaliser leur niveau.
            foreach (var file in System.IO.Directory.GetFiles("Assets/YAM/Resources/Sons", "Voix*.mp3").Concat(new[] { "Assets/YAM/Resources/Sons/CollisionVoiture.wav", "Assets/YAM/Resources/Sons/Boom.wav" }))
            {
                if (!(AssetImporter.GetAtPath(file.Replace('\\', '/')) is AudioImporter voice)) continue;
                var w = voice.defaultSampleSettings;
                if (voice.forceToMono && w.loadType == AudioClipLoadType.DecompressOnLoad && Mathf.Abs(w.quality - 0.8f) < 0.01f) continue;
                (w.loadType, w.compressionFormat, w.quality, w.preloadAudioData) = (AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.Vorbis, 0.8f, true);
                voice.forceToMono = true;
                voice.defaultSampleSettings = w;
                voice.SaveAndReimport();
            }
            void Api(BuildTarget t, GraphicsDeviceType a) { PlayerSettings.SetUseDefaultGraphicsAPIs(t, false); PlayerSettings.SetGraphicsAPIs(t, new[] { a }); }
            Api(BuildTarget.StandaloneWindows64, GraphicsDeviceType.Direct3D12);
            Api(BuildTarget.StandaloneLinux64, GraphicsDeviceType.Vulkan);
            Api(BuildTarget.StandaloneOSX, GraphicsDeviceType.Metal);
            Api(BuildTarget.Android, GraphicsDeviceType.Vulkan);
            Api(BuildTarget.iOS, GraphicsDeviceType.Metal);
            const string panel = "Assets/YAM/Resources/Interface/Panneau.asset";
            if (!File.Exists(panel))
            {
                var p = ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
                p.themeStyleSheet = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>("Assets/YAM/Resources/Interface/Theme.tss");
                p.scaleMode = UnityEngine.UIElements.PanelScaleMode.ConstantPixelSize;
                AssetDatabase.CreateAsset(p, panel);
            }
            AssetDatabase.SaveAssets();
        }

        /// Feuille de style des thèmes, écrite à partir de Themes.cs.
        static void Themes()
        {
            const string path = "Assets/YAM/Resources/Interface/Themes.uss";
            var text = Theme.Sheet();
            if (File.Exists(path) && File.ReadAllText(path) == text) return;
            File.WriteAllText(path, text);
            AssetDatabase.ImportAsset(path);
            AssetDatabase.ImportAsset("Assets/YAM/Resources/Interface/Theme.tss", ImportAssetOptions.ForceUpdate);
        }

        /// Noto Sans (licence libre OFL), livrée avec le jeu : même texte sur les trois systèmes.
        /// Les polices lues sur l'ordinateur (Segoe UI...) perdaient parfois tout leur texte à l'ouverture.
        static void Police()
        {
            const string path = "Assets/YAM/Resources/Interface/Police.asset";
            if (File.Exists(path)) return;
            var ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/YAM/Resources/Interface/NotoSans-Regular.ttf");
            var f = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(ttf, 56, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
            f.name = "Police";
            f.isMultiAtlasTexturesEnabled = true;
            f.boldStyleSpacing = 1; // le gras calculé écarte trop les lettres
            AssetDatabase.CreateAsset(f, path);
            f.material.name = "Police matière";
            f.atlasTexture.name = "Police image";
            AssetDatabase.AddObjectToAsset(f.material, f);
            AssetDatabase.AddObjectToAsset(f.atlasTexture, f);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("YAM World/Construire pour Windows")]
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/YAM World.exe");
        /// Suspendu depuis le 28 décembre 2026 : le code reste, mais Linux n'est plus dans le menu ni dans les versions publiées.
        public static void Linux() => Build(BuildTarget.StandaloneLinux64, "Builds/Linux/YAM World.x86_64");
        [MenuItem("YAM World/Construire pour macOS")]
        public static void Mac() => Build(BuildTarget.StandaloneOSX, "Builds/macOS/YAM World.app");

        /// Android : signature de test. Pour publier, choisir sa propre clé dans Project Settings > Player > Publishing Settings.
        [MenuItem("YAM World/Construire pour Android (APK)")]
        public static void Apk() { EditorUserBuildSettings.buildAppBundle = false; Build(BuildTarget.Android, "Builds/Android/YAM World.apk"); }
        [MenuItem("YAM World/Construire pour Android (AAB)")]
        public static void Aab() { EditorUserBuildSettings.buildAppBundle = true; Build(BuildTarget.Android, "Builds/Android/YAM World.aab"); }
        /// iPhone et iPad : prépare le projet, à compiler et signer sur un Mac avec Xcode.
        [MenuItem("YAM World/Préparer le projet Xcode (iOS et iPadOS)")]
        public static void Xcode() => Build(BuildTarget.iOS, "Builds/iOS");

        /// Navigateurs : le jeu seul. Outils/web/preparer.mjs ajoute ensuite les données, la page et la PWA.
        [MenuItem("YAM World/Construire pour le Web")]
        public static void Web() => Build(BuildTarget.WebGL, "Builds/Web/jeu");

        const string Apart = "Assets/YAM/Sons hors Web";

        /// Les deux longues musiques sont lues à part sur le Web : elles quittent le jeu le temps de la compilation.
        static void Musiques(bool away)
        {
            if (away && !AssetDatabase.IsValidFolder(Apart)) AssetDatabase.CreateFolder("Assets/YAM", "Sons hors Web");
            foreach (var f in new[] { "MusiqueJour.wav", "MusiqueNuit.wav" })
            {
                string home = "Assets/YAM/Resources/Sons/" + f, apart = Apart + "/" + f;
                if (File.Exists(away ? home : apart)) AssetDatabase.MoveAsset(away ? home : apart, away ? apart : home);
            }
            if (!away && AssetDatabase.IsValidFolder(Apart)) AssetDatabase.DeleteAsset(Apart);
        }

        /// Réglages du navigateur : petit téléchargement d'abord.
        static void ReglerWeb()
        {
            var t = NamedBuildTarget.WebGL;
            PlayerSettings.SetIl2CppCodeGeneration(t, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetManagedStrippingLevel(t, ManagedStrippingLevel.Medium);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; // preparer.mjs compresse tout au même endroit
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly; // le jeu rattrape les fichiers illisibles
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.WebGL.maximumMemorySize = 2048;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.template = "APPLICATION:Minimal";
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 }); // WebGL 2 : tous les navigateurs actuels
        }

        static void Build(BuildTarget target, string path)
        {
            // Les versions publiques ne contiennent ni le SDK VRoid Hub ni ses identifiants : les versions qui les contiennent sont rangées à part.
            if (SdkVroid.Installed != SdkVroid.Active)
            {
                Debug.LogError("ÉCHEC : le SDK VRoid Hub vient d'être installé ou retiré. Laissez Unity recompiler, puis recommencez.");
                if (Application.isBatchMode) EditorApplication.Exit(4);
                return;
            }
            if (SdkVroid.Active) path = path.Replace("Builds/", "Builds/Prive/");
            // -essai : à côté de la version jouée, qui peut être ouverte.
            if (System.Environment.GetCommandLineArgs().Contains("-essai")) path = path.Replace("Builds/", "Builds/Essai/");
            if (SdkVroid.Active && target == BuildTarget.WebGL)
            {
                Debug.LogError("ÉCHEC : une version Web est publique. Retirez d'abord le SDK VRoid Hub.");
                if (Application.isBatchMode) EditorApplication.Exit(4);
                return;
            }
            Musiques(false); // au cas où une compilation Web aurait été interrompue
            Preparer();
            if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target))
            {
                Debug.LogError($"ÉCHEC : le module Unity pour {target} n'est pas installé.");
                if (Application.isBatchMode) EditorApplication.Exit(3);
                return;
            }
            // Les réglages graphiques livrés dépendent de la plateforme active : sans ce passage, l'occlusion ambiante manque sur PC après un build mobile.
            if (EditorUserBuildSettings.activeBuildTarget != target) EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(target), target);
            // L'organisation Unity du développeur n'a rien à faire dans le jeu : absente le temps de la compilation.
            var org = Organisation("");
            UnityEditor.Build.Reporting.BuildReport r;
            if (SdkVroid.Active) SdkVroid.Embed();
            if (target == BuildTarget.WebGL) { ReglerWeb(); Musiques(true); }
            try { r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, target = target, locationPathName = path }); }
            finally { Organisation(org); SdkVroid.Withdraw(); if (target == BuildTarget.WebGL) Musiques(false); }
            bool ok = r.summary.result == BuildResult.Succeeded;
            if (ok) Nettoyer(target == BuildTarget.iOS || target == BuildTarget.WebGL ? path : Path.GetDirectoryName(path));
            Debug.Log($"YAM construction {target}{(SdkVroid.Active ? " (version privée, à ne pas publier)" : "")} : {(ok ? "réussie" : "ÉCHEC")}, {r.summary.totalSize / 1048576} Mo, {r.summary.totalTime.TotalSeconds:0} s, {r.summary.totalErrors} erreur(s)");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        /// Change l'organisation enregistrée dans le projet et rend la précédente.
        static string Organisation(string id)
        {
            var o = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var p = o.FindProperty("organizationId");
            if (p == null) return "";
            var was = p.stringValue;
            p.stringValue = id;
            o.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return was;
        }

        /// Retire le nom de session de l'ordinateur des chemins laissés par la compilation. Même longueur : les fichiers restent valides.
        static void Nettoyer(string folder)
        {
            var user = System.Environment.UserName;
            foreach (var f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                if (f.Contains("BackUpThisFolder") || !new[] { ".dll", ".a", ".cpp", ".json", ".txt", ".dat" }.Contains(Path.GetExtension(f))) continue;
                var b = File.ReadAllBytes(f);
                bool hit = false;
                foreach (var sep in new[] { "\\", "/", "\\\\" })
                {
                    var find = System.Text.Encoding.UTF8.GetBytes("Users" + sep + user);
                    int skip = 5 + sep.Length;
                    for (int i = System.MemoryExtensions.IndexOf(new System.ReadOnlySpan<byte>(b), find), at = 0; i >= 0;)
                    {
                        at += i;
                        for (int k = skip; k < find.Length; k++) b[at + k] = (byte)'-';
                        hit = true;
                        i = System.MemoryExtensions.IndexOf(new System.ReadOnlySpan<byte>(b, at, b.Length - at), find);
                    }
                }
                if (hit) File.WriteAllBytes(f, b);
            }
        }
    }
}
