using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Yam
{
    /// Avatar présenté par VRoid Hub, avec les conditions fixées par son auteur.
    public class ModeleHub
    {
        public string Id = "", Name = "", Author = "", Format = "", Thumb = "", Page = "https://hub.vroid.com/en";
        /// Peut-on l'utiliser comme avatar ? "ok", "ng" (non) ou "" (l'auteur ne l'a pas dit).
        public string AsAvatar = "";
        /// Adult : modèle limité par l'âge. Shared : l'auteur le laisse aux applications. Credit : son nom doit être affiché.
        public bool Mine, Adult, Shared, Credit;
        /// Taille annoncée du fichier et nombre de triangles, 0 si inconnus.
        public long Weight;
        public int Triangles;
        /// Lourd pour un téléphone ou un navigateur.
        public bool Heavy => Appareil.Leger && (Weight > 40L << 20 || Triangles > 100000);
        public List<(string, string)> Terms = new List<(string, string)>();
        public object Raw; // objet du SDK

        /// "" si le joueur peut le porter, sinon la raison.
        public string Refusal =>
            Adult ? "Cet avatar est réservé à un public plus âgé. YAM World ne l'utilise pas." :
            Mine ? "" :
            !Shared ? "Son auteur ne le partage pas avec les applications." :
            AsAvatar != "ok" ? "Son auteur n'autorise pas les autres personnes à le porter comme avatar." : "";
    }

    public class HubErreur : Exception
    {
        public readonly bool Expired; // il faut se reconnecter
        public readonly bool Local; // la copie gardée sur l'appareil est illisible, VRoid Hub n'y est pour rien
        public HubErreur(string text, bool expired = false, bool local = false) : base(text) { Expired = expired; Local = local; }
    }

    /// Ce que YAM World attend de VRoid Hub. HubServeur passe par notre serveur (versions publiques), VroidSdkPont par le SDK de pixiv (version privée sur ordinateur).
    public interface IHub
    {
        /// Les identifiants de l'application sont présents.
        bool Configured { get; }
        /// Jette les copies gardées sur l'appareil quand elles sont illisibles.
        void Repair();
        /// Un compte est déjà enregistré sur cet appareil.
        bool Saved { get; }
        /// Ce système demande de recopier un code depuis le navigateur.
        bool Manual { get; }
        /// Ouvre le navigateur si aucun compte n'est enregistré. Rend le nom du compte.
        Task<string> Login();
        void Code(string code);
        void Logout();
        /// "miens" ou "aimes", vingt à la fois. Next : à redonner pour la suite, null à la fin.
        Task<(List<ModeleHub> Models, object Next)> List(string which, object next);
        Task<ModeleHub> Find(string id);
        /// Le fichier passe du SDK à la mémoire du jeu. YAM World ne l'écrit jamais lui-même.
        Task<byte[]> Bytes(ModeleHub m, Action<float> progress);
        /// Vide le cache chiffré du SDK.
        void Clear();

        /// Attend que la source sache si elle est ouverte et si un compte est relié.
        Task Prepare() => Task.CompletedTask;
        /// Des copies chiffrées restent sur l'appareil.
        bool Keeps => true;
        /// Nom du compte déjà relié, "" sinon.
        string Name => "";
        /// Avatar choisi sur un autre appareil. null : cette source ne le retient pas.
        string Choice => null;
        Task Choose(string id) => Task.CompletedTask;
        /// Pourquoi VRoid Hub n'est pas disponible maintenant, "" si cette version ne le propose pas.
        string Missing => "";
        /// Rouvre la page de connexion.
        void Reopen() { }
        UnityWebRequest Picture(string url) => url.StartsWith("https://", StringComparison.Ordinal) ? UnityWebRequestTexture.GetTexture(url, true) : null;
    }

    /// Avatars portés directement depuis VRoid Hub. Leur chemin est « vroidhub:identifiant » : ce n'est pas un fichier.
    public static class VroidHub
    {
        public const string Prefix = "vroidhub:", Terms = "Conditions d'utilisation des données du modèle";
        public static event Action Changed;
        public static IHub Source;
        public static string Account { get; private set; } = "";
        public static bool Waiting { get; private set; }
        /// Téléchargement en cours, de 0 à 1. -1 : aucun.
        public static float Progress { get; private set; } = -1;
        public static bool Connected => Account != "";
        /// Avatars gardés chiffrés par le SDK. Les plus anciens laissent leur place.
        public static uint Kept => Appareil.Leger ? 3u : 6u;

        static readonly Dictionary<string, ModeleHub> Known = new Dictionary<string, ModeleHub>();
        static readonly Dictionary<string, Texture2D> Thumbs = new Dictionary<string, Texture2D>();
        static readonly List<string> Order = new List<string>();
        static Task<string> _opening;
        static int _try;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Source = null;
            Account = "";
            Waiting = false;
            Progress = -1;
            _opening = null;
            Changed = null;
            Known.Clear();
            Thumbs.Clear();
            Order.Clear();
        }

        public static bool Is(string path) => path != null && path.StartsWith(Prefix, StringComparison.Ordinal);
        public static string PathOf(ModeleHub m) => Prefix + m.Id;
        public static ModeleHub Get(string path) => Is(path) && Known.TryGetValue(path.Substring(Prefix.Length), out var m) ? m : null;
        static void Learn(ModeleHub m) => Known[m.Id] = m;

        // --- Compte ------------------------------------------------------------------------------------

        /// Renvoie "" ou un message.
        public static async Task<string> Login()
        {
            if (Source == null || !Source.Configured) return "VRoid Hub n'est pas configuré dans cette version de YAM World.";
            if (Connected) return "";
            int mine = ++_try;
            Waiting = true;
            Changed?.Invoke();
            var bad = "";
            try
            {
                // La réponse à une demande précédente, abandonnée puis relancée, reste valable.
                var name = await (_opening != null && !_opening.IsCompleted && Source.Saved ? _opening : _opening = Source.Login());
                if (mine != _try) return "";
                Account = name != "" ? name : "Compte pixiv";
                Worn(Reglages.S("model")); // reconnexion : l'avatar encore porté ici reste le choix du compte
            }
            catch (Exception e) { bad = Text(e); }
            if (mine != _try) return "";
            Waiting = false;
            Changed?.Invoke();
            return bad;
        }

        /// La liaison avec le serveur vient de s'ouvrir : retrouve le compte VRoid Hub et l'avatar choisi sur un autre appareil.
        public static async void Wake()
        {
            if (Source == null) return;
            var s = Source;
            await s.Prepare();
            if (s != Source) return;
            Account = s.Configured && s.Name != "" ? s.Name : Connected && s.Choice == null ? Account : "";
            if (s.Choice != null && s.Configured && Connected)
            {
                // Un fichier importé n'existe que sur cet appareil : il reste porté ici.
                var worn = Reglages.S("model");
                var want = s.Choice != "" ? Prefix + s.Choice : "";
                if ((worn == "" || Is(worn)) && worn != want) Reglages.Put("model", want);
            }
            Changed?.Invoke();
        }

        /// Avatar porté : le serveur retient son numéro pour les autres appareils. Un fichier importé reste propre à cet appareil.
        public static void Worn(string path)
        {
            if (Source?.Choice == null || !Connected || path != "" && !Is(path)) return;
            var id = path == "" ? "" : path.Substring(Prefix.Length);
            if (id != Source.Choice) _ = Source.Choose(id);
        }

        /// N'attend plus le navigateur.
        public static void StopWaiting()
        {
            _try++;
            Waiting = false;
            Changed?.Invoke();
        }

        /// Déconnecte le compte et efface de l'appareil les avatars gardés par le SDK.
        public static void Logout()
        {
            _try++;
            _opening = null;
            Waiting = false;
            Account = "";
            Known.Clear();
            if (Source != null) { Source.Clear(); Source.Logout(); }
            if (Is(Reglages.S("model"))) Reglages.Put("model", "");
            Modele.Forget();
            Changed?.Invoke();
        }

        public static void Clear() { Source?.Clear(); Modele.Forget(); }

        static string Text(Exception e)
        {
            if (e is HubErreur h)
            {
                if (h.Expired) Account = "";
                return h.Message;
            }
            Debug.LogWarning("VRoid Hub : " + e.GetType().Name);
            return Application.internetReachability == NetworkReachability.NotReachable ? "Pas de connexion Internet." : "VRoid Hub ne répond pas. Réessayez plus tard.";
        }

        /// Code contenu dans le lien de retour, si ce lien répond bien à notre demande. "" sinon.
        public static string CodeFrom(string url, string back, string state)
        {
            int q = (url ?? "").IndexOf('?');
            if (q < 0 || string.IsNullOrEmpty(back) || string.IsNullOrEmpty(state) || url.Substring(0, q).TrimEnd('/') != back.TrimEnd('/')) return "";
            string code = "", got = "";
            foreach (var part in url.Substring(q + 1).Split('#')[0].Split('&'))
            {
                int e = part.IndexOf('=');
                if (e < 0) continue;
                var v = Uri.UnescapeDataString(part.Substring(e + 1));
                if (part.Substring(0, e) == "code") code = v;
                else if (part.Substring(0, e) == "state") got = v;
            }
            return got == state ? code : "";
        }

        /// Valeur d'une condition, en français.
        public static string Value(string v, bool credit = false) =>
            v == "ok" || v == "profit" ? "Autorisé" : v == "ng" ? "Interdit" : v == "nonprofit" ? "Autorisé sans but lucratif seulement" : v == "need" ? "Obligatoire" : v == "noneed" ? "Facultatif" : credit ? "Non précisé (affichée par YAM World)" : "Non précisé";

        // --- Avatars -------------------------------------------------------------------------------------

        /// Les avatars que YAM World n'a pas le droit d'utiliser sont retirés, comme le demande pixiv.
        public static async Task<(List<ModeleHub> Models, int Hidden, object Next, string Error)> List(string which, object next)
        {
            try
            {
                var (all, more) = await Source.List(which, next);
                var ok = all.Where(m => m.Refusal == "").ToList();
                foreach (var m in ok) Learn(m);
                return (ok, all.Count - ok.Count, more, "");
            }
            catch (Exception e) { return (new List<ModeleHub>(), 0, null, Text(e)); }
        }

        /// Contenu d'un avatar. Les droits sont relus à chaque lancement : un auteur peut les avoir changés.
        public static async Task<(byte[] Data, string Error)> Bytes(string path)
        {
            if (Source != null) await Source.Prepare();
            if (Source == null || !Source.Configured) return (null, Source != null && Source.Missing != "" ? "Cet avatar vient de VRoid Hub. Il revient quand vous jouez en ligne." : "Cet avatar vient de VRoid Hub, absent de cette version de YAM World.");
            if (!Connected && Source.Name != "") Account = Source.Name;
            if (!Connected)
            {
                if (!Source.Saved) return (null, "Connectez-vous à VRoid Hub pour retrouver votre avatar.");
                var bad = await Login();
                if (!Connected) return (null, bad != "" ? bad : "Connectez-vous à VRoid Hub pour retrouver votre avatar.");
            }
            try
            {
                var m = Get(path);
                if (m == null) Learn(m = await Source.Find(path.Substring(Prefix.Length)));
                if (m.Refusal != "") return (null, m.Refusal);
                Progress = 0;
                Changed?.Invoke();
                try { return (await Source.Bytes(m, p => Progress = Mathf.Clamp01(p)), ""); }
                catch (HubErreur e) when (e.Local)
                {
                    // Copie abîmée, ou chiffrée avec une autre clé : on la jette et on retélécharge, une seule fois.
                    Debug.Log("VRoid Hub : copie locale illisible, nouveau téléchargement");
                    Source.Repair();
                    return (await Source.Bytes(m, p => Progress = Mathf.Clamp01(p)), "");
                }
            }
            catch (Exception e) { return (null, Text(e)); }
            finally
            {
                Progress = -1;
                Changed?.Invoke();
            }
        }

        // --- Vignettes --------------------------------------------------------------------------------------

        /// Image de présentation, gardée en mémoire seulement.
        public static async Task<Texture2D> Thumb(string url)
        {
            if (Thumbs.TryGetValue(url, out var t) && t != null) return t;
            if (Source is IVignettes own) return own.Thumb(url);
            using var web = Source?.Picture(url);
            if (web == null) return null;
            web.timeout = 20;
            await web.SendWebRequest();
            if (web.result != UnityWebRequest.Result.Success) return null;
            t = DownloadHandlerTexture.GetContent(web);
            t.wrapMode = TextureWrapMode.Clamp;
            Thumbs[url] = t;
            Order.Add(url);
            if (Order.Count > 80)
            {
                if (Thumbs.Remove(Order[0], out var old) && old != null) UnityEngine.Object.Destroy(old);
                Order.RemoveAt(0);
            }
            return t;
        }
    }

    /// Source d'essai qui fournit ses propres images.
    public interface IVignettes { Texture2D Thumb(string url); }
}
