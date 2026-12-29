#if !YAM_VROID
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Yam
{
    /// VRoid Hub par le serveur de YAM World : même chemin sur le Web, Android, iPhone et iPad.
    /// Le serveur garde le secret et les jetons. L'appareil ne reçoit que des fiches et une adresse temporaire, puis télécharge le modèle chez pixiv.
    /// Le modèle reste en mémoire : pixiv interdit de l'enregistrer nous-mêmes.
    public class HubServeur : IHub
    {
        const string Back = "yamworld://vroidhub";
        ILien _link; // liaison pour laquelle l'état a été demandé
        Task _ready;
        string _name = "", _url = "";
        TaskCompletionSource<string> _answer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start()
        {
            var me = new HubServeur();
            VroidHub.Source = me;
            Application.deepLinkActivated += me.Link;
        }

        static bool Online => Compte.Has && !Partie.Offline && Partie.Link != null;
        bool Fresh => Online && _link == Partie.Link;

        bool _open, _saved;
        public bool Configured => Fresh && _open;
        public bool Saved => Fresh && _saved;
        public bool Manual => true;
        public bool Keeps => false;
        public string Name => Saved ? _name : "";
        public string Choice { get; private set; } = "";
        public string Missing => !Online && Compte.Server != "" ? "VRoid Hub demande un compte YAM World en ligne. Ouvrez Réglages, Compte, puis « Jouer en ligne »." : "";

        /// Demande au serveur si VRoid Hub est ouvert et si ce compte est déjà relié. Une fois par liaison.
        public Task Prepare()
        {
            if (!Online) return Task.CompletedTask;
            if (_link == Partie.Link && _ready != null && !(_ready.IsCompleted && !_known)) return _ready;
            _link = Partie.Link;
            _open = _saved = _known = false;
            return _ready = State();
        }

        bool _known;
        async Task State()
        {
            var link = _link;
            var r = await Compte.Ask("vroid/etat");
            if (link != _link || !r.B("ok")) return;
            (_known, _open, _saved, _name, Choice) = (true, r.B("ouvert"), r.B("lie"), r.S("nom"), r.S("choix"));
            // Android a pu fermer le jeu pendant la connexion : la réponse est alors dans le lien qui l'a rouvert.
            if (_open && !_saved && !Fond.Web && Split(Application.absoluteURL, out var code, out var state) && _cold != state)
            {
                _cold = state;
                await Finish(code, state);
            }
        }
        string _cold = "";

        // --- Compte ----------------------------------------------------------------------------------------

        async Task<Obj> Ask(string what, Obj body = null)
        {
            if (!Online) throw new HubErreur("VRoid Hub demande un compte YAM World en ligne.");
            var r = await Compte.Ask("vroid/" + what, body);
            if (r.B("ok")) return r;
            if (r.B("expire")) _saved = false;
            throw new HubErreur(r.S("erreur", "VRoid Hub ne répond pas. Réessayez plus tard."), r.B("expire"));
        }

        public async Task<string> Login()
        {
            await Prepare();
            if (Saved) return _name;
            _answer?.TrySetCanceled();
            var job = _answer = new TaskCompletionSource<string>();
            if (Fond.Web) Navigateur.HubAnswer(); // commence l'écoute, oublie une ancienne réponse
            _url = (await Ask("depart", new Obj { ["app"] = !Fond.Web })).S("url");
            Reopen();
            if (Fond.Web) Listen(job);
            string got;
            try { got = await job.Task; }
            catch (OperationCanceledException) { throw new HubErreur("Connexion annulée."); }
            finally { _url = ""; }
            int dot = got.IndexOf('.');
            if (dot < 1) throw new HubErreur("Ce code n'est pas valable. Recommencez.");
            await Finish(got.Substring(dot + 1), got.Substring(0, dot));
            if (!Saved) throw new HubErreur("La connexion à VRoid Hub n'a pas abouti. Recommencez.");
            return _name;
        }

        async Task Finish(string code, string state)
        {
            var r = await Compte.Ask("vroid/retour", new Obj { ["code"] = code, ["etat"] = state });
            if (!r.B("ok")) { if (_answer != null) throw new HubErreur(r.S("erreur", "La connexion à VRoid Hub n'a pas abouti. Recommencez.")); return; }
            (_saved, _name, Choice) = (true, r.S("nom"), r.S("choix"));
        }

        /// La page de retour, dans un autre onglet du même site, remet la réponse au jeu.
        static async void Listen(TaskCompletionSource<string> job)
        {
            while (!job.Task.IsCompleted)
            {
                var got = Navigateur.HubAnswer();
                if (got != "") job.TrySetResult(got);
                await Awaitable.WaitForSecondsAsync(0.25f);
            }
        }

        static bool Split(string url, out string code, out string state)
        {
            code = state = "";
            int q = (url ?? "").IndexOf("state=", StringComparison.Ordinal);
            if (q < 0) return false;
            state = Uri.UnescapeDataString(url.Substring(q + 6).Split('&', '#')[0]);
            code = VroidHub.CodeFrom(url, Back, state);
            return code != "";
        }

        public void Link(string url) { if (Split(url, out var code, out var state)) { _cold = state; _answer?.TrySetResult(state + "." + code); } }
        public void Code(string code) => _answer?.TrySetResult(code.Trim());
        public void Reopen() { if (_url.StartsWith("http", StringComparison.Ordinal)) Navigateur.Open(_url); }

        public async void Logout()
        {
            _answer?.TrySetCanceled();
            _saved = false;
            _name = Choice = "";
            if (Online) await Compte.Ask("vroid/quitter");
        }

        // --- Avatars -------------------------------------------------------------------------------------------

        static ModeleHub Read(Obj m)
        {
            var h = new ModeleHub
            {
                Id = m.S("id"), Name = m.S("nom"), Author = m.S("auteur"), Format = m.S("format"), Thumb = m.S("image"), AsAvatar = m.S("avatar"),
                Mine = m.B("mien"), Adult = m.B("adulte"), Shared = m.B("partage"), Credit = m.B("credit"), Weight = (long)m.F("poids"), Triangles = m.I("triangles"),
            };
            if (m.S("page").StartsWith("https://hub.vroid.com/", StringComparison.Ordinal)) h.Page = m.S("page");
            foreach (var c in m.L("conditions") ?? new List<object>()) if (c is List<object> l && l.Count == 2) h.Terms.Add((l[0] as string ?? "", l[1] as string ?? ""));
            return h;
        }

        public async Task<(List<ModeleHub> Models, object Next)> List(string which, object next)
        {
            var r = await Ask("liste", new Obj { ["liste"] = which, ["suite"] = next as string ?? "" });
            return ((r.L("modeles") ?? new List<object>()).OfType<Obj>().Select(Read).ToList(), r.S("suite") == "" ? null : r.S("suite"));
        }

        public async Task<ModeleHub> Find(string id) => Read((await Ask("modele", new Obj { ["id"] = id })).O("modele"));

        public async Task<byte[]> Bytes(ModeleHub m, Action<float> progress)
        {
            if (m.Weight > Modele.MaxBytes) throw new HubErreur("Cet avatar est trop lourd (150 Mo maximum).");
            var url = (await Ask("telecharger", new Obj { ["id"] = m.Id })).S("url");
            bool ours = Compte.Server.StartsWith("http://localhost", StringComparison.Ordinal) && url.StartsWith("http://localhost", StringComparison.Ordinal); // essais
            if (!ours && !url.StartsWith("https://", StringComparison.Ordinal)) throw new HubErreur("VRoid Hub ne répond pas. Réessayez plus tard.");
            using var web = UnityWebRequest.Get(url);
            web.disposeDownloadHandlerOnDispose = true;
            var job = web.SendWebRequest();
            while (!job.isDone)
            {
                progress(web.downloadProgress);
                if (web.downloadedBytes > Modele.MaxBytes) { web.Abort(); throw new HubErreur("Cet avatar est trop lourd (150 Mo maximum)."); }
                await Awaitable.NextFrameAsync();
            }
            if (web.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("VRoid Hub : téléchargement, réponse " + web.responseCode); // jamais l'adresse : elle donne accès au fichier
                throw new HubErreur(Application.internetReachability == NetworkReachability.NotReachable ? "Pas de connexion Internet." : "Le téléchargement de l'avatar a échoué. Réessayez.");
            }
            return Open(web.downloadHandler.data);
        }

        /// Le fichier peut arriver compressé (gzip) sans que la réponse le dise.
        static byte[] Open(byte[] b)
        {
            if (b == null || b.Length < 2 || b[0] != 0x1f || b[1] != 0x8b) return b;
            try
            {
                using var from = new GZipStream(new MemoryStream(b), CompressionMode.Decompress);
                using var to = new MemoryStream(b.Length * 2);
                var part = new byte[1 << 16];
                for (int n; (n = from.Read(part, 0, part.Length)) > 0; to.Write(part, 0, n))
                    if (to.Length > Modele.MaxBytes) throw new HubErreur("Cet avatar est trop lourd (150 Mo maximum).");
                return to.ToArray();
            }
            catch (InvalidDataException) { throw new HubErreur("Le téléchargement de l'avatar a échoué. Réessayez."); }
        }

        public Task Choose(string id) { Choice = id; return Compte.Ask("vroid/choisir", new Obj { ["id"] = id }); }

        /// Dans un navigateur, pixiv ne laisse pas une page lire ses images : le serveur les transmet sans les garder.
        public UnityWebRequest Picture(string url)
        {
            if (!url.StartsWith("http", StringComparison.Ordinal)) return null;
            if (!Fond.Web) return UnityWebRequestTexture.GetTexture(url, true);
            var web = UnityWebRequestTexture.GetTexture(Compte.Server + "/api/vroid/image?u=" + Uri.EscapeDataString(url), true);
            web.SetRequestHeader("Authorization", "Bearer " + Compte.Token);
            return web;
        }

        public void Clear() { } // rien n'est gardé sur l'appareil
        public void Repair() { }
    }
}
#endif
