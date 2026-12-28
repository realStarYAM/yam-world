using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Yam
{
    /// Ce qui change selon l'appareil : téléphone, tablette ou ordinateur.
    /// `--mobile=densité` et `--encoche=gauche,droite,haut,bas` imitent un téléphone sur ordinateur, pour les essais.
    public static class Appareil
    {
        static bool? _mobile;
        /// Mémoire comptée : téléphone, tablette ou navigateur.
        public static bool Leger => Mobile || Fond.Web;
        public static bool Mobile => _mobile ??= Application.isMobilePlatform || Options.Has("mobile");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { _mobile = null; _data = ""; }

        public static float Dpi => float.TryParse(Options.Get("mobile"), out var d) && d > 50 ? d : Screen.dpi > 50 ? Screen.dpi : 160;

        /// Partie de l'écran sans encoche ni barre système : gauche, droite, haut, bas, en pixels.
        public static (float l, float r, float t, float b) Bords
        {
            get
            {
                if (!Mobile) return default;
                var o = Options.Get("encoche").Split(',');
                if (o.Length == 4) return (float.Parse(o[0]), float.Parse(o[1]), float.Parse(o[2]), float.Parse(o[3]));
                var s = Screen.safeArea;
                return (s.xMin, Mathf.Max(0, Screen.width - s.xMax), Mathf.Max(0, Screen.height - s.yMax), s.yMin);
            }
        }

        /// Endroit touché ou pointé en dernier, null s'il n'y a ni souris ni écran tactile.
        public static Vector2? Pointeur => Touchscreen.current is Touchscreen t && (t.primaryTouch.press.isPressed || t.primaryTouch.press.wasReleasedThisFrame) ? t.primaryTouch.position.ReadValue()
            : Mouse.current != null ? Mouse.current.position.ReadValue() : (Vector2?)null;

        /// Téléphone en silencieux ou en vibreur. Sur iPhone et iPad, le système coupe lui-même le son du jeu.
        public static bool Silencieux
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var act = player.GetStatic<AndroidJavaObject>("currentActivity");
                    using var audio = act.Call<AndroidJavaObject>("getSystemService", "audio");
                    return audio.Call<int>("getRingerMode") != 2; // RINGER_MODE_NORMAL
                }
                catch (AndroidJavaException) { return false; }
#else
                return Options.Has("silencieux"); // essai sur ordinateur
#endif
            }
        }

        static float _keys, _keysNext;

        /// Hauteur en pixels recouverte par le clavier du système et sa barre de saisie, 0 s'il est fermé.
        public static float Clavier
        {
            get
            {
                if (float.TryParse(Options.Get("clavier"), out var part)) return part / 100 * Screen.height; // essai sur ordinateur
                if (!Application.isMobilePlatform) return 0;
                if (Time.unscaledTime < _keysNext) return _keys;
                _keysNext = Time.unscaledTime + 0.1f;
                float h = TouchScreenKeyboard.visible ? TouchScreenKeyboard.area.height : 0;
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var act = player.GetStatic<AndroidJavaObject>("currentActivity");
                    using var java = new AndroidJavaClass("com.yamworld.fichiers.Clavier");
                    h = Mathf.Max(h, java.CallStatic<int>("hauteur", act));
                }
                catch (AndroidJavaException e) { Debug.LogWarning(e.Message); }
#endif
                // Sur iPhone et iPad, la barre de saisie du système s'ajoute au-dessus du clavier.
                return _keys = h > 0 ? h + (Application.platform == RuntimePlatform.IPhonePlayer ? 52 * Dpi / 160 : 0) : 0;
            }
        }

        // --- Données du jeu -------------------------------------------------------------------------

        /// Dossier lisible des données livrées. Android les enferme dans l'APK : elles sont copiées au premier lancement.
        public static string Donnees { get => _data != "" ? _data : Path.Combine(Application.streamingAssetsPath, "yam"); private set => _data = value; }
        static string _data = "";

        /// Prépare l'indispensable tout de suite, puis le reste sans bloquer l'introduction.
        public static Task Preparer()
        {
            if (Fond.Web) { Donnees = Fichiers.Root; return Fichiers.Start(); }
            Donnees = Path.Combine(Application.streamingAssetsPath, "yam");
            if (Application.platform != RuntimePlatform.Android) return Task.CompletedTask;
            string root = Path.Combine(Application.persistentDataPath, "donnees"), apk = Application.dataPath;
            Donnees = Path.Combine(root, "yam");
            string mark = Path.Combine(root, "complet.txt"), build = Application.version + " " + Application.buildGUID;
            if (File.Exists(mark) && File.ReadAllText(mark) == build) return Task.CompletedTask;
            if (File.Exists(mark)) File.Delete(mark);
            Unpack(apk, root, true);
            return Task.Run(() =>
            {
                Unpack(apk, root, false);
                File.WriteAllText(mark, build);
            });
        }

        static void Unpack(string apk, string root, bool first)
        {
            const string from = "assets/yam/";
            int n = 0;
            using var zip = ZipFile.OpenRead(apk);
            foreach (var e in zip.Entries)
            {
                if (!e.FullName.StartsWith(from) || e.Name == "") continue;
                bool early = e.Name.EndsWith(".svg") || e.Name.EndsWith(".json");
                if (early != first) continue;
                var to = Path.Combine(root, "yam", e.FullName.Substring(from.Length));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                e.ExtractToFile(to, true);
                n++;
            }
            if (n == 0) throw new IOException("Données du jeu absentes de l'APK.");
        }

        /// Retrouve un fichier du jeu ou de la bibliothèque dont le dossier a changé de place
        /// (iOS déplace celui des applications à chaque mise à jour).
        public static string Retrouver(string path)
        {
            if (path == "" || File.Exists(path)) return path;
            var p = path.Replace('\\', '/');
            int i = Mathf.Max(p.LastIndexOf("/avatars/", StringComparison.Ordinal), p.LastIndexOf("/vehicules/", StringComparison.Ordinal));
            if (i < 0) return path;
            var tail = p.Substring(i + 1).Split('/');
            return new[] { Reglages.Folder, Donnees }.Select(r => Path.Combine(new[] { r }.Concat(tail).ToArray())).FirstOrDefault(File.Exists) ?? path;
        }

        // --- Système ----------------------------------------------------------------------------------

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void YamChoisir(string folder);
        [DllImport("__Internal")] static extern IntPtr YamResultat();
        [DllImport("__Internal")] static extern bool YamSombre();
#endif

        /// Thème sombre du système.
        public static bool Sombre
        {
            get
            {
                try
                {
#if UNITY_WEBGL && !UNITY_EDITOR
                    return Navigateur.Dark;
#elif UNITY_IOS && !UNITY_EDITOR
                    return YamSombre();
#elif UNITY_ANDROID && !UNITY_EDITOR
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var act = player.GetStatic<AndroidJavaObject>("currentActivity");
                    using var res = act.Call<AndroidJavaObject>("getResources");
                    using var conf = res.Call<AndroidJavaObject>("getConfiguration");
                    return (conf.Get<int>("uiMode") & 0x30) == 0x20;
#else
                    return false;
#endif
                }
                catch (Exception) { return false; }
            }
        }

        // --- Photos gardées par la personne ---

        /// Phrase montrée une fois la photo enregistrée.
        public static string Lieu => Fond.Web ? "Photo enregistrée par votre navigateur." : Application.isMobilePlatform ? "Photo enregistrée dans votre galerie, au format PNG." : "Photo enregistrée dans Images, dossier YAM World.";

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void YamPhoto(byte[] data, int size);
        [DllImport("__Internal")] static extern int YamPhotoEtat();
#endif

        /// Enregistre une photo PNG là où l'appareil range les siennes. Rend "" ou la phrase à montrer.
        public static async Task<string> Garder(string name, byte[] png)
        {
            const string bad = "La photo n'a pas pu être enregistrée sur cet appareil.";
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                await Fond.Pause();
                Navigateur.Download(name, png);
                return "";
#elif UNITY_IOS && !UNITY_EDITOR
                YamPhoto(png, png.Length);
                int s;
                while ((s = YamPhotoEtat()) == 0) await Awaitable.NextFrameAsync();
                return s == 1 ? "" : s == 2 ? "Autorisez YAM World à ajouter des photos dans Réglages, puis réessayez." : bad;
#elif UNITY_ANDROID && !UNITY_EDITOR
                await Fond.Pause();
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var act = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var java = new AndroidJavaClass("com.yamworld.fichiers.Galerie");
                return java.CallStatic<bool>("garder", act, name, (sbyte[])(Array)png) ? "" : bad;
#else
                // Les essais gardent leurs photos avec leur partie.
                var dir = Options.Has("save") ? Path.Combine(Reglages.Folder, "images") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "YAM World");
                Directory.CreateDirectory(dir);
                await File.WriteAllBytesAsync(Path.Combine(dir, name), png);
                return "";
#endif
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is AndroidJavaException) { Debug.LogWarning(e.Message); return bad; }
        }

        static bool _picking;

        /// Vrai si le système a son propre choix de fichiers, le seul autorisé sur téléphone, sur tablette et dans un navigateur.
        public static bool Choisit => Application.isMobilePlatform || Fond.Web;

        /// Ouvre le choix de fichiers du système. Le fichier choisi est copié dans le dossier temporaire du jeu.
        public static async void Choisir(string[] ext, Action<string> picked)
        {
            if (_picking) return;
            _picking = true;
            try
            {
                var dir = Path.Combine(Application.temporaryCachePath, "import");
                Dossier.Wipe(dir);
                Directory.CreateDirectory(dir);
                string got = "";
#if UNITY_WEBGL && !UNITY_EDITOR
                Navigateur.Choose(dir, string.Join(",", ext));
                while ((got = Navigateur.Chosen) == "") await Awaitable.NextFrameAsync();
#elif UNITY_IOS && !UNITY_EDITOR
                YamChoisir(dir);
                while ((got = Marshal.PtrToStringUTF8(YamResultat()) ?? "") == "") await Awaitable.NextFrameAsync();
#elif UNITY_ANDROID && !UNITY_EDITOR
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var act = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var c = new AndroidJavaClass("com.yamworld.fichiers.ChoixFichier"))
                {
                    c.CallStatic("ouvrir", act, dir);
                    while ((got = c.CallStatic<string>("resultat")) == "") await Awaitable.NextFrameAsync();
                }
#else
                await Task.CompletedTask;
#endif
                if (got == "" || got == "annule") return;
                if (got == "lourd") Partie.Say("Ce fichier dépasse 150 Mo.", "error");
                else if (got == "erreur") Partie.Say("Ce fichier n'a pas pu être lu.", "error");
                else if (!ext.Contains(Path.GetExtension(got).ToLowerInvariant())) Partie.Say("Choisissez un fichier " + string.Join(", ", ext) + ".", "error");
                else picked(got);
            }
            finally { _picking = false; }
        }
    }
}
