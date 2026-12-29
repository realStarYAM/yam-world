using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Yam
{
    /// Travail en arrière-plan. Un navigateur n'a pas de fil séparé pour le C# : le travail s'y fait par étapes, entre deux images.
    public static class Fond
    {
        /// Mesures : nombre de travaux, temps total et le plus long, en secondes.
        public static int Jobs { get; private set; }
        public static float Took { get; private set; }
        public static float Longest { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        public const bool Web = true;
        const float Share = 0.012f; // temps donné à ces travaux dans chaque image
        static int _last, _now, _frame;
        static float _spent;

        /// Chacun son tour. Plusieurs petits travaux passent dans la même image, un gros y reste seul.
        static async Task Turn()
        {
            int mine = _last++;
            while (true)
            {
                await Awaitable.NextFrameAsync();
                if (_frame != Time.frameCount) (_frame, _spent) = (Time.frameCount, 0);
                if (_now == mine && _spent < Share) return;
            }
        }

        static T Timed<T>(Func<T> work)
        {
            float t = Time.realtimeSinceStartup;
            try { return work(); }
            finally
            {
                t = Time.realtimeSinceStartup - t;
                _spent += t;
                _now++;
                (Jobs, Took, Longest) = (Jobs + 1, Took + t, Mathf.Max(Longest, t));
            }
        }

        public static async Task Pause() => await Awaitable.NextFrameAsync();
        public static async Task<T> Run<T>(Func<T> work) { await Turn(); return Timed(work); }
        public static async Task Run(Action work) { await Turn(); Timed(() => { work(); return 0; }); }
        public static async Task<T> Run<T>(Func<Task<T>> work) { await Pause(); return await work(); }
        public static async Task Run(Func<Task> work) { await Pause(); await work(); }
#else
        public const bool Web = false;
        public static Task Pause() => Task.CompletedTask;
        public static Task<T> Run<T>(Func<T> work) => Task.Run(work);
        public static Task<T> Run<T>(Func<Task<T>> work) => Task.Run(work);
        public static Task Run(Func<Task> work) => Task.Run(work);
        public static Task Run(Action work) => Task.Run(work);
#endif
    }

    /// Fichiers du jeu dans un navigateur : téléchargés au moment où ils servent, puis oubliés une fois lus.
    /// Ailleurs, ils sont déjà sur l'appareil et tout ceci ne fait rien.
    public static class Fichiers
    {
        public const string Root = "/yam";
        static readonly Dictionary<string, string> Names = new Dictionary<string, string>(); // fichier -> nom publié
        static readonly Dictionary<string, Task<bool>> Coming = new Dictionary<string, Task<bool>>();
        static readonly Dictionary<string, Task<bool>> Packs = new Dictionary<string, Task<bool>>();
        static Obj _list;
        /// Octets reçus, pour les mesures.
        public static long Received { get; private set; }

        static string Home => Application.absoluteURL.Split('?', '#')[0] is string u ? u.Substring(0, u.LastIndexOf('/') + 1) + "donnees/" : "";

        /// Liste des fichiers publiés, puis le nécessaire pour démarrer.
        public static async Task Start()
        {
            for (int n = 0; _list == null; n++)
            {
                var b = await Get(Home + "liste.json", true);
                if (b != null) _list = Json.Parse(System.Text.Encoding.UTF8.GetString(b)) as Obj;
                else await Awaitable.WaitForSecondsAsync(Mathf.Min(8, 1 << n));
            }
            foreach (var f in _list.O("fichiers"))
            {
                Names[f.Key] = (string)f.Value;
                var at = Path.Combine(Root, f.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(at));
                // Un fichier vide tient la place : il existe, mais n'est pas encore reçu.
                if (!File.Exists(at)) File.WriteAllBytes(at, new byte[0]);
            }
            for (int n = 0; !await Pack("socle"); n++) await Awaitable.WaitForSecondsAsync(Mathf.Min(8, 1 << n));
        }

        /// Adresse publiée d'une musique ou d'un autre fichier lu directement par le navigateur.
        public static string Url(string rel) => Home + (_list?.O("directs")?.S(rel) ?? rel);

        /// Lot de petits fichiers réunis.
        public static Task<bool> Pack(string name)
        {
            if (!Fond.Web) return Task.FromResult(true);
            if (Packs.TryGetValue(name, out var t) && !(t.IsCompleted && !t.Result)) return t;
            return Packs[name] = Unpack(name);
        }

        static async Task<bool> Unpack(string name)
        {
            var b = await Get(Home + _list.O("lots").S(name));
            if (b == null) return false;
            using var r = new BinaryReader(new MemoryStream(b));
            if (r.ReadInt32() != 0x4c4d4159) return false; // YAML : lot YAM
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                var to = Path.Combine(Root, System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16())));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.WriteAllBytes(to, r.ReadBytes(r.ReadInt32()));
            }
            return true;
        }

        static string Rel(string path) => path.StartsWith(Root + "/") ? path.Substring(Root.Length + 1).Replace('\\', '/') : "";

        /// Reçoit un fichier du jeu s'il manque encore. Faux si la connexion a échoué : on peut redemander.
        public static Task<bool> Need(string path)
        {
            var rel = Fond.Web ? Rel(path) : "";
            if (rel == "" || !Names.ContainsKey(rel) || new FileInfo(path).Length > 0) return Task.FromResult(true);
            if (Coming.TryGetValue(rel, out var t)) return t;
            Coming[rel] = t = Bring(path, rel);
            return t;
        }

        static async Task<bool> Bring(string path, string rel)
        {
            byte[] b = null;
            for (int n = 0; b == null && n < 3; n++)
            {
                if (n > 0) await Awaitable.WaitForSecondsAsync(n);
                b = await Get(Home + Names[rel]);
            }
            if (b != null) File.WriteAllBytes(path, b);
            await Task.Yield();
            Coming.Remove(rel);
            return b != null;
        }

        /// Le contenu est lu et gardé sous une autre forme : la copie du fichier rend sa mémoire.
        public static void Done(string path)
        {
            if (Fond.Web && Names.ContainsKey(Rel(path))) File.WriteAllBytes(path, new byte[0]);
        }

        static async Task<byte[]> Get(string url, bool fresh = false)
        {
            using var web = UnityWebRequest.Get(url);
            if (fresh) web.SetRequestHeader("Cache-Control", "no-cache");
            await web.SendWebRequest();
            if (web.result != UnityWebRequest.Result.Success) { Debug.LogWarning($"YAM téléchargement : {url.Substring(url.LastIndexOf('/') + 1)}, {web.error}"); return null; }
            Received += (long)web.downloadedBytes;
            return web.downloadHandler.data;
        }
    }

    /// Appels au navigateur. Sans effet ailleurs.
    public static class Navigateur
    {
        /// Essais : reçoit l'adresse à la place du navigateur, sauf sur le Web.
        public static Action<string> Opening;
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int YamEntree();
        [DllImport("__Internal")] static extern void YamPret();
        [DllImport("__Internal")] static extern int YamSombre();
        [DllImport("__Internal")] static extern int YamCalme();
        [DllImport("__Internal")] static extern float YamMemoire();
        [DllImport("__Internal")] static extern void YamGarder();
        [DllImport("__Internal")] static extern void YamDurable();
        [DllImport("__Internal")] static extern void YamGuetter();
        [DllImport("__Internal")] static extern void YamChoisir(string dir, string types);
        [DllImport("__Internal")] static extern string YamResultat();
        [DllImport("__Internal")] static extern void YamOuvrir(string url);
        [DllImport("__Internal")] static extern void YamCopier(string text);
        [DllImport("__Internal")] static extern string YamHub();
        [DllImport("__Internal")] static extern string YamLangue();
        [DllImport("__Internal")] static extern void YamParler(string id);

        [DllImport("__Internal")] static extern void YamTelecharger(string name, byte[] data, int size);

        /// Donne un fichier à la personne : téléchargement, ou partage du système sur iPhone et iPad.
        public static void Download(string name, byte[] data) => YamTelecharger(name, data, data.Length);
        public static bool Enter => YamEntree() != 0;
        public static void Ready() => YamPret();
        public static bool Dark => YamSombre() != 0;
        public static bool Calm => YamCalme() != 0;
        /// Mémoire annoncée en Go, 0 si le navigateur ne la donne pas.
        public static float Memory => YamMemoire();
        static bool _asked;
        static float _at;

        /// Écrit la sauvegarde dans le navigateur, au plus une fois par seconde. Les demandes suivantes attendent leur tour.
        public static async void Keep()
        {
            if (_asked) return;
            _asked = true;
            while (Time.realtimeSinceStartup - _at < 1) await Awaitable.NextFrameAsync();
            KeepNow();
        }

        public static void KeepNow() { _asked = false; _at = Time.realtimeSinceStartup; YamGarder(); }
        public static void Watch() { YamDurable(); YamGuetter(); }
        public static void Choose(string dir, string types) => YamChoisir(dir, types);
        public static string Chosen => YamResultat();
        public static void Open(string url) => YamOuvrir(url);
        public static void Copy(string text) => YamCopier(text);
        /// Réponse remise par la page de retour de VRoid Hub, "" sinon. Le premier appel commence l'écoute.
        public static string HubAnswer() => YamHub();
        /// Langue de la page, partagée avec le jeu.
        public static string Language => YamLangue();
        public static void Speak(string id) => YamParler(id);
#else
        public static bool Enter => true;
        public static void Ready() { }
        public static bool Dark => false;
        public static bool Calm => false;
        public static float Memory => 0;
        public static void Keep() { }
        public static void KeepNow() { }
        public static void Watch() { }
        public static void Open(string url) { if (Opening != null) Opening(url); else Application.OpenURL(url); }
        public static void Copy(string text) => GUIUtility.systemCopyBuffer = text;
        public static string HubAnswer() => "";
        public static string Language => "";
        public static void Speak(string id) { }
#endif
    }

    /// Musique lue par le navigateur, au fil de l'eau. N'existe que sur le Web.
    public class SonWeb
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void YamSon(int id, string url);
        [DllImport("__Internal")] static extern void YamSonJouer(int id);
        [DllImport("__Internal")] static extern void YamSonPause(int id);
        [DllImport("__Internal")] static extern void YamSonVolume(int id, float v);
        [DllImport("__Internal")] static extern float YamSonTemps(int id);
        [DllImport("__Internal")] static extern float YamSonDuree(int id);
        [DllImport("__Internal")] static extern void YamSonAller(int id, float t);
        [DllImport("__Internal")] static extern int YamSonEtat(int id);
        [DllImport("__Internal")] static extern void YamSonFin(int id);
#else
        static void YamSon(int id, string url) { }
        static void YamSonJouer(int id) { }
        static void YamSonPause(int id) { }
        static void YamSonVolume(int id, float v) { }
        static float YamSonTemps(int id) => 0;
        static float YamSonDuree(int id) => 0;
        static void YamSonAller(int id, float t) { }
        static int YamSonEtat(int id) => 4;
        static void YamSonFin(int id) { }
#endif
        static int _next;
        readonly int _id = ++_next;
        float _volume = -1;

        public SonWeb(string url) => YamSon(_id, url);
        public void Play() => YamSonJouer(_id);
        public void Pause() => YamSonPause(_id);
        public float Volume { set { if (Mathf.Abs(value - _volume) > 0.004f || value == 0 && _volume != 0) YamSonVolume(_id, _volume = value); } }
        public float Time { get => YamSonTemps(_id); set => YamSonAller(_id, value); }
        /// Durée en secondes, très grande tant qu'elle est inconnue.
        public float Length => YamSonDuree(_id);
        public bool Ready => YamSonEtat(_id) is int e && e >= 1 && e <= 3;
        public bool Plays => YamSonEtat(_id) == 2;
        public bool Ended => YamSonEtat(_id) == 3;
        public bool Broken => YamSonEtat(_id) == 4;
        public void Free() => YamSonFin(_id);
    }
}
