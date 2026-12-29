using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace Yam
{
    /// Lien avec l'autorité : dans ce processus hors ligne, sur le serveur en ligne.
    public interface ILien
    {
        event Action<string, Obj> Event;
        Task<Obj> Request(string action, Obj payload);
        void Tick(float delta);
        void Close();
    }

    /// Mode hors ligne : la même autorité que le serveur, avec des habitants automatiques.
    public class LienLocal : ILien
    {
        const string Pid = "local";
        public event Action<string, Obj> Event;
        public readonly Monde Core;
        readonly Habitants _bots;
        public Habitants Bots => _bots;

        public LienLocal(string root)
        {
            Core = new Monde(new Reserve(root));
            _bots = new Habitants(Core);
            Core.Outbound += (pid, ev, d) => { if (pid == Pid) Event?.Invoke(ev, d.Copy()); };
            Core.Connect(Pid);
        }

        public Task<Obj> Request(string action, Obj payload)
        {
            // Copie : l'interface ne doit jamais partager une référence avec l'autorité.
            var res = Core.Execute(Pid, action, payload.Copy()).Copy();
            if ((action == "shake" || action == "duo") && res.B("ok")) _bots.Offered(payload.S("id"), Pid, payload.S("kind", "main"));
            if (action == "aide" && res.B("ok")) _bots.Offered(payload.S("id"), Pid, "aide");
            if (action == "emote" && res.B("ok")) _bots.React(Core.Sessions[Pid].Room, payload.S("id"));
            return Task.FromResult(res);
        }

        public void Tick(float delta) { Core.Tick(delta); _bots.Tick(delta); }
        public void Close() => Core.SaveAll();
    }

    /// État du client : profil, salle, et envoi des intentions. Aucune règle de jeu ici.
    public static class Partie
    {
        public static event Action<string, Obj> Event;
        public static event Action ProfileChanged, RoomChanged;
        public static event Action<string, string> Toast;
        public static Obj Profile = new Obj(), Room = new Obj(), WorldEvent = new Obj();
        public static ILien Link { get; private set; }
        static double _offset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Event = null;
            ProfileChanged = RoomChanged = null;
            Toast = null;
            Profile = new Obj();
            Room = new Obj();
            Link = null;
            _wait = null;
        }

        static double Clock => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;
        public static double Now => Clock + _offset;
        public static string Me => Profile.S("id");

        public static void Attach(ILien link)
        {
            if (Link != null) { Link.Event -= OnEvent; Link.Close(); }
            _wait = null;
            Link = link;
            link.Event += OnEvent;
        }

        public static void StartLocal()
        {
            var root = Path.Combine(Reglages.Folder, "offline");
            if (Reglages.MayAdopt) Reserve.Adopt(Path.Combine(Reglages.OldFolder, "offline"), root);
            Attach(new LienLocal(root));
        }

        public static bool Offline => Link is LienLocal;

        /// Tranche d'âge calculée par le serveur : "" inconnue, "enfant", "ado" ou "adulte". Elle ne sert ici qu'à montrer les bons boutons : le serveur revérifie tout.
        public static string Age => Offline ? "" : Profile.S("age");
        /// Avant 16 ans, ou âge inconnu : ni tchat, ni messages privés, ni texte.
        public static bool Quiet => !Offline && Age != "ado" && Age != "adulte";
        /// Interactions romantiques : entre adultes, en ligne.
        public static bool Tender => Age == "adulte" && Profile.I("duos", 2) > 1;

        /// Rejoint le serveur avec le compte de cet appareil. Faux si la personne doit d'abord choisir quoi faire.
        public static async Task<bool> GoOnline()
        {
            Stop();
            var link = new LienEnLigne(Compte.Server, Compte.Token);
            Attach(link);
            Compte.Away = false;
            bool known = false;
            var done = new TaskCompletionSource<bool>();
            link.Turned += async state =>
            {
                if (Link != link) { done.TrySetResult(false); return; }
                if (state != "ouvert") { if (known || state != "coupé") Jeu.Ecran?.OnLink(state); if (state != "coupé") done.TrySetResult(false); return; }
                // À chaque retour, tout est relu : le serveur a pu avancer sans nous.
                bool ok = (await Act("hello", new Obj { ["lang"] = Langue.Id }, true)).B("ok");
                if (known && ok) Say("Connexion rétablie.");
                known |= ok;
                if (ok) { VroidHub.Wake(); done.TrySetResult(true); }
            };
            return await done.Task;
        }

        /// Revient à la partie de cet appareil.
        public static async Task GoLocal()
        {
            Stop();
            Compte.Away = true;
            StartLocal();
            await Act("hello", new Obj { ["lang"] = Langue.Id });
            VroidHub.Wake();
        }

        static void Stop() => (Link as LienEnLigne)?.Stop();

        /// Monde où l'on se trouve. Dans une maison : celui de départ.
        public static string World => Catalogue.World(Room.S("id")) is var w && w != "" ? w : Profile.S("world") != "" ? Profile.S("world") : Catalogue.Worlds.Contains(Langue.Id) ? Langue.Id : "fr";
        public static string Square => Catalogue.Local(Profile.S("world") != "" ? Profile.S("world") : Langue.Id, "plaza");

        /// Nom affiché du lieu actuel.
        public static string RoomName => Room.S("name", Catalogue.Rooms.O(Room.S("id"))?.S("name") ?? "");
        public static bool AtHome => Room.S("owner") == Me && Me != "";

        public static void Say(string text, string kind = "info") => Toast?.Invoke(text, kind);

        /// Demande une action. Une erreur s'écrit toujours au journal, même si personne n'attend la réponse.
        public static async Task<Obj> Act(string action, Obj payload = null, bool quiet = false)
        {
            try { return await Ask(action, payload, quiet); }
            catch (Exception e) { UnityEngine.Debug.LogException(e); throw; }
        }

        static async Task<Obj> Ask(string action, Obj payload, bool quiet)
        {
            var res = await Link.Request(action, payload ?? new Obj());
            if (!res.B("ok"))
            {
                var e = res.S("error");
                if (!quiet && e != "already_there" && e != "nothing") Say(Catalogue.Texts.O("errors").S(e, "Action impossible."), "error");
                return res;
            }
            var d = res.O("data");
            if (d.ContainsKey("profile"))
            {
                Profile = d.O("profile");
                WorldEvent = d.O("event");
                _offset = d.F("now") - Clock;
                ProfileChanged?.Invoke();
            }
            if (d.O("room") is Obj r && r.Count > 0)
            {
                await Move(r);
            }
            if (d.I("gain") > 0) Gain(d);
            if (d.S("notice") != "") Event?.Invoke("notice", d);
            return res;
        }

        static List<(string, Obj)> _wait; // nouvelles reçues pendant l'arrivée d'un décor

        /// Change de lieu. Sur le Web, le décor est d'abord reçu : les nouvelles du lieu attendent leur tour.
        static async Task Move(Obj room)
        {
            if (Fond.Web)
            {
                var mine = _wait = new List<(string, Obj)>();
                await Formes.Ahead(Lieu.Files(room));
                if (_wait != mine) return; // un autre lieu a été demandé entre-temps
                _wait = null;
                Room = room;
                RoomChanged?.Invoke();
                foreach (var (ev, d) in mine) OnEvent(ev, d);
                return;
            }
            Room = room;
            RoomChanged?.Invoke();
        }

        static bool _ready;

        /// Maison transformée : sur le Web, le nouveau sol et les nouveaux murs sont reçus avant d'être posés.
        static async Task Restyle(Obj d)
        {
            var mine = _wait = new List<(string, Obj)>();
            await Formes.Ahead(Lieu.Files(d));
            if (_wait != mine) return;
            _wait = null;
            _ready = true;
            try { OnEvent("home", d); } finally { _ready = false; }
            foreach (var (ev, e) in mine) OnEvent(ev, e);
        }

        static void Gain(Obj d) => Say($"+{d.I("gain")} {(d.S("cur") == "iams" ? "IAMS" : "YAMS")}", d.S("cur") == "iams" ? "iams" : "coin");

        static void OnEvent(string ev, Obj d)
        {
            if (_wait != null && ev != "room" && ev != "profile") { _wait.Add((ev, d)); return; }
            if (Fond.Web && ev == "home" && !_ready) { _ = Restyle(d); return; }
            switch (ev)
            {
                case "profile":
                    Profile = d;
                    ProfileChanged?.Invoke();
                    break;
                case "room":
                    if (d.O("room").S("id") != Room.S("id")) Say("Vous êtes de retour sur la place.");
                    _ = Move(d.O("room"));
                    break;
                case "event":
                    WorldEvent = d.O("event");
                    Say("Nouvel événement : " + WorldEvent.S("name"));
                    break;
                case "gain": Gain(d); break;
                case "missions":
                    if (Profile.O("missions") is Obj m) m["active"] = d.L("active");
                    break;
            }
            Event?.Invoke(ev, d);
        }
    }
}
