using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Yam
{
    /// Compte en ligne de cet appareil. Ni e-mail, ni mot de passe : l'appareil garde un jeton secret, le serveur n'en garde que l'empreinte.
    public static class Compte
    {
        static string File_ => Path.Combine(Reglages.Folder, "compte.json");
        static Obj _v;

        static Obj V => _v ??= File.Exists(File_) && Json.Parse(File.ReadAllText(File_)) is Obj o ? o : new Obj();
        public static string Id => V.S("id");
        public static string Token => V.S("jeton");
        public static bool Has => Token != "";
        /// La personne a choisi de jouer hors ligne sur cet appareil.
        public static bool Away { get => V.B("hors_ligne"); set { V["hors_ligne"] = value; Save(); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => _v = null;

        static void Save()
        {
            Dossier.Write(File_, V);
            Navigateur.Keep();
        }

        /// Adresse du serveur, sans barre finale. Le site lui-même dans un navigateur, l'adresse publiée dans les applications. Vide : hors ligne seulement.
        public static string Server
        {
            get
            {
                var s = Options.Get("serveur");
                if (s == "" && Fond.Web) return Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var u) ? u.GetLeftPart(UriPartial.Authority) : "";
                if (s == "" && Options.Has("essai")) return ""; // un essai ne touche jamais au site public
                if (s == "") s = Resources.Load<TextAsset>("Serveur")?.text.Trim() ?? "";
                return s.TrimEnd('/');
            }
        }

        /// Le serveur répond-il ?
        public static async Task<bool> Alive()
        {
            if (Server == "") return false;
            using var web = UnityWebRequest.Get(Server + "/api/sante");
            web.timeout = 6;
            await web.SendWebRequest();
            return web.result == UnityWebRequest.Result.Success && Json.Parse(web.downloadHandler.text) is Obj o && o.B("ok");
        }

        /// Demande au serveur. En cas d'échec, `erreur` contient une phrase à montrer.
        public static async Task<Obj> Ask(string path, Obj body = null)
        {
            using var web = new UnityWebRequest(Server + "/api/" + path, "POST", new DownloadHandlerBuffer(), new UploadHandlerRaw(Encoding.UTF8.GetBytes(Json.Write(body ?? new Obj()))));
            web.SetRequestHeader("Content-Type", "application/json");
            if (Has) web.SetRequestHeader("Authorization", "Bearer " + Token);
            web.timeout = 20;
            await web.SendWebRequest();
            return Json.Parse(web.downloadHandler.text) as Obj ?? new Obj { ["ok"] = false, ["erreur"] = "Le serveur ne répond pas. Vérifiez votre connexion." };
        }

        static Obj Keep(Obj r)
        {
            if (!r.B("ok")) return r;
            _v = new Obj { ["id"] = r.S("id"), ["jeton"] = r.S("jeton") };
            Save();
            return r;
        }

        /// Moins de 10 ans déclarés sur cet appareil : l'inscription y reste fermée une journée.
        public static bool Young => DateTimeOffset.UtcNow.ToUnixTimeSeconds() < V.F("refus");

        static Obj Aged(Obj r)
        {
            if (!r.B("age")) return r;
            V["refus"] = (double)DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 86400;
            Save();
            return r;
        }

        /// `born` : aaaa-mm-jj. `kind` : garcon, fille ou autre. Ni l'un ni l'autre n'est gardé sur l'appareil.
        public static async Task<Obj> Create(string name, string kind, string born) => Keep(Aged(await Ask("compte", new Obj { ["pseudo"] = name, ["genre"] = kind, ["naissance"] = born })));
        /// Compte d'avant : l'âge se déclare une seule fois.
        public static async Task<Obj> Declare(string kind, string born) => Aged(await Ask("age", new Obj { ["genre"] = kind, ["naissance"] = born }));
        /// Compte d'essai, sur un serveur local.
        public static Task<Obj> Create() => Create("Essai", "autre", Options.Get("naissance") is var d && d != "" ? d : "1990-05-17");
        /// Relie cet appareil à un compte avec le code affiché par l'autre appareil, ou avec la clé de secours.
        public static async Task<Obj> Link(string text) => Keep(text.Replace("-", "").Replace(" ", "").Length > 12 ? await Ask("retrouver", new Obj { ["cle"] = text }) : await Ask("lier", new Obj { ["code"] = text }));

        /// Oublie le compte sur cet appareil. Il reste sur le serveur.
        public static void Forget() { _v = new Obj { ["hors_ligne"] = true, ["refus"] = V.F("refus") }; Save(); }
    }

    /// Liaison avec le serveur. Aucune règle ici : elle transporte les intentions et rend les réponses.
    public class LienEnLigne : ILien
    {
        public event Action<string, Obj> Event;
        /// Changement d'état : "ouvert", "coupé", "ailleurs", "inconnu", "banni" ou "age".
        public event Action<string> Turned;
        public string State { get; private set; } = "";
        public Obj Ban { get; private set; }

        const double Late = 15, Silence = 70, Beat = 25;
        readonly Dictionary<int, (TaskCompletionSource<Obj> job, double end)> _wait = new Dictionary<int, (TaskCompletionSource<Obj>, double)>();
        readonly string _url, _token;
        Prise _w;
        int _n, _tries;
        double _again, _heard, _beat;
        bool _over;

        static double Now => Time.realtimeSinceStartupAsDouble;
        static Obj No(string error) => new Obj { ["ok"] = false, ["error"] = error, ["data"] = new Obj() };

        public LienEnLigne(string server, string token)
        {
            _url = (server.StartsWith("https") ? "wss" : "ws") + server.Substring(server.IndexOf(':')) + "/api/lien";
            _token = token;
            Dial();
        }

        void Dial()
        {
            _w?.Close();
            _w = new Prise(_url, _token);
            _heard = _beat = Now;
        }

        void Turn(string state) { if (State == state) return; State = state; Turned?.Invoke(state); }

        public Task<Obj> Request(string action, Obj payload)
        {
            if (State != "ouvert") return Task.FromResult(No("offline"));
            var job = new TaskCompletionSource<Obj>();
            _wait[++_n] = (job, Now + Late);
            _w.Say(Json.Write(new Obj { ["i"] = _n, ["a"] = action, ["p"] = payload }));
            return job.Task;
        }

        public void Tick(float delta)
        {
            if (_over) return;
            if (_w == null) { if (Now >= _again) Dial(); return; }
            for (string t; (t = _w.Read()) != "";)
            {
                _heard = Now;
                if (t == "p" || !(Json.Parse(t) is Obj m)) continue;
                if (m.S("e") == "banni") { Ban = m.O("d"); continue; }
                if (m.ContainsKey("i")) { if (_wait.Remove(m.I("i"), out var w)) w.job.TrySetResult(m.O("r") ?? No("bad_request")); }
                else Event?.Invoke(m.S("e"), m.O("d") ?? new Obj());
                if (_over || _w == null) return;
            }
            int s = _w.State;
            if (s == 1)
            {
                if (State != "ouvert") { _tries = 0; Turn("ouvert"); }
                if (Now - _beat > Beat) { _beat = Now; _w.Say("p"); }
            }
            if (s == 2 || Now - _heard > (s == 0 ? 20 : Silence)) Lost(s == 2 ? _w.Code : 0);
            foreach (var k in new List<int>(_wait.Keys)) if (Now > _wait[k].end) { _wait.Remove(k, out var w); w.job.TrySetResult(No("timeout")); }
        }

        void Lost(int code)
        {
            _w.Close();
            _w = null;
            foreach (var w in new List<(TaskCompletionSource<Obj> job, double end)>(_wait.Values)) w.job.TrySetResult(No("offline"));
            _wait.Clear();
            _over = code == 4001 || code == 4002 || code == 4003 || code == 4004 || code == 4005;
            _again = Now + Math.Min(30, 1 << Math.Min(_tries++, 5)) * (0.7 + 0.6 * UnityEngine.Random.value);
            Turn(code == 4001 ? "ailleurs" : code == 4002 || code == 4004 ? "inconnu" : code == 4003 ? "banni" : code == 4005 ? "age" : "coupé");
        }

        /// Coupe la liaison comme le ferait une panne. Pour les essais.
        public void Cut() => _w?.Close();

        /// Tout est déjà enregistré par le serveur : rien à écrire ici.
        public void Close() { }

        public void Stop()
        {
            _over = true;
            _w?.Close();
            _w = null;
            foreach (var w in _wait.Values) w.job.TrySetResult(No("offline"));
            _wait.Clear();
        }
    }

    /// WebSocket : celui du navigateur sur le Web, celui de .NET ailleurs. État 0 ouverture, 1 ouvert, 2 fermé.
    class Prise
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void YamLien(int id, string url, string token);
        [DllImport("__Internal")] static extern int YamLienEtat(int id);
        [DllImport("__Internal")] static extern int YamLienCode(int id);
        [DllImport("__Internal")] static extern string YamLienLire(int id);
        [DllImport("__Internal")] static extern void YamLienDire(int id, string text);
        [DllImport("__Internal")] static extern void YamLienFin(int id);
        static int _next;
        readonly int _id = ++_next;

        public Prise(string url, string token) => YamLien(_id, url, token);
        public int State => YamLienEtat(_id);
        public int Code => YamLienCode(_id);
        public string Read() => YamLienLire(_id);
        public void Say(string text) => YamLienDire(_id, text);
        public void Close() => YamLienFin(_id);
#else
        readonly ClientWebSocket _w = new ClientWebSocket();
        readonly CancellationTokenSource _stop = new CancellationTokenSource();
        readonly ConcurrentQueue<string> _in = new ConcurrentQueue<string>();
        Task _last = Task.CompletedTask;
        volatile int _state;

        public Prise(string url, string token)
        {
            _w.Options.AddSubProtocol("yam1");
            _w.Options.AddSubProtocol(token);
            _ = Task.Run(() => Live(new Uri(url)));
        }

        public int State => _state == 2 && !_in.IsEmpty ? 1 : _state;
        public int Code { get; private set; }

        async Task Live(Uri url)
        {
            try
            {
                await _w.ConnectAsync(url, _stop.Token).ConfigureAwait(false);
                _state = 1;
                var part = new byte[16384];
                using var all = new MemoryStream();
                while (true)
                {
                    var r = await _w.ReceiveAsync(new ArraySegment<byte>(part), _stop.Token).ConfigureAwait(false);
                    if (r.MessageType == WebSocketMessageType.Close) { Code = (int)(r.CloseStatus ?? 0); break; }
                    all.Write(part, 0, r.Count);
                    if (all.Length > 8 << 20) break;
                    if (!r.EndOfMessage) continue;
                    _in.Enqueue(Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length));
                    all.SetLength(0);
                }
            }
            catch (Exception e) when (e is WebSocketException || e is OperationCanceledException || e is IOException || e is ObjectDisposedException || e is InvalidOperationException || e is System.Net.Sockets.SocketException) { }
            finally { _state = 2; }
        }

        public string Read() => _in.TryDequeue(out var t) ? t : "";

        public void Say(string text)
        {
            var b = new ArraySegment<byte>(Encoding.UTF8.GetBytes(text));
            _last = Send(_last, b);
        }

        /// Un seul envoi à la fois, dans l'ordre.
        async Task Send(Task before, ArraySegment<byte> b)
        {
            try
            {
                await before.ConfigureAwait(false);
                await _w.SendAsync(b, WebSocketMessageType.Text, true, _stop.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is WebSocketException || e is OperationCanceledException || e is IOException || e is ObjectDisposedException || e is InvalidOperationException) { _state = 2; }
        }

        public void Close()
        {
            _state = 2;
            _stop.Cancel();
            _w.Dispose();
        }
#endif
    }
}
