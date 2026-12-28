using System;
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
            if (action == "shake" && res.B("ok")) _bots.Offered(payload.S("id"), Pid);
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
        }

        static double Clock => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;
        public static double Now => Clock + _offset;
        public static string Me => Profile.S("id");

        public static void Attach(ILien link)
        {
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
                Room = r;
                RoomChanged?.Invoke();
            }
            if (d.I("gain") > 0) Gain(d.I("gain"));
            return res;
        }

        static void Gain(int n) => Say($"+{n} yams", "coin");

        static void OnEvent(string ev, Obj d)
        {
            switch (ev)
            {
                case "profile":
                    Profile = d;
                    ProfileChanged?.Invoke();
                    break;
                case "room":
                    Room = d.O("room");
                    Say("Vous êtes de retour sur la place.");
                    RoomChanged?.Invoke();
                    break;
                case "event":
                    WorldEvent = d.O("event");
                    Say("Nouvel événement : " + WorldEvent.S("name"));
                    break;
                case "gain": Gain(d.I("gain")); break;
            }
            Event?.Invoke(ev, d);
        }
    }
}
