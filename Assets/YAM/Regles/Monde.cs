using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

namespace Yam
{
    /// Joueur présent. Les champs `Car` et `Profile` gardent le format des messages.
    public class Seance
    {
        public string Pid, Room = "", State = "", Bus = "";
        public Obj Profile, Car;
        public bool Bot, Dirty, Altered; // Altered : sauvegarde modifiée hors du jeu, à signaler une fois
        public List<Vector2Int> Path = new List<Vector2Int>();
        public double T0;
        public float Speed = Pas.Walk;
        public Vector2Int Tile;
        public int Dir, Place = -1;
        public readonly Debit Limiter = new Debit();
        public string Game = "", Token = "", Dance = "", Hand = "", HandKind = ""; // danse choisie ; personne invitée, et à quoi
        public double HandAt;
        public Lien Aide; // aide en cours, null sinon
        public double GameT0;
        public int Counted; // cases du trajet déjà comptées pour les missions
        public bool PetOn;
        public bool? VipShown;
        // Suivi du véhicule, jamais envoyé
        public double CarAt, CarRoom, CarFast, CarFastAt;
        public readonly List<Vector2Int> CarTiles = new List<Vector2Int>();
        public Obj Look => Profile.O("look");
        public Obj Garage => Profile.O("garage");
        public string Name => Profile.S("name");
        public string CarId => Car?.S("id") ?? "";
    }

    public class Salle
    {
        public readonly List<string> Members = new List<string>();
        public readonly SortedDictionary<int, Vector2Int> Pickups = new SortedDictionary<int, Vector2Int>();
        public readonly List<Obj> Log = new List<Obj>();
        public List<object> Items = new List<object>();
        public Vector2Int Spawn;
        public Grille Grid;
    }

    /// Autorité du jeu. Hors ligne, elle tourne dans le client ; en ligne, uniquement sur le serveur.
    /// Toute intention passe par Execute(), qui valide la forme, le débit puis la règle.
    public partial class Monde
    {
        const float Reach = 1.9f;
        const int RoomCapacity = 30, HomeItemCap = 60, BusPlaces = 12;
        const double StrikeWindow = 600, MuteTime = 300;
        static readonly HashSet<string> NotDriving = Set("move run interact collect emote shake duo aide car_try car_pick car_buy bus_board");
        static readonly HashSet<string> NotRiding = Set("move run interact collect shake duo aide car_enter car_try car_buy car_home bus_board");

        /// Destinataire, événement, données.
        public event Action<string, string, Obj> Outbound;
        public readonly Reserve Store;
        public Func<double> Clock = () => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;
        public readonly Dictionary<string, Seance> Sessions = new Dictionary<string, Seance>();
        public readonly Dictionary<string, Salle> Rooms = new Dictionary<string, Salle>();

        readonly Dictionary<string, ((string key, char type)[] shape, Func<Seance, Obj, Obj> run)> _acts = new Dictionary<string, ((string, char)[], Func<Seance, Obj, Obj>)>();
        readonly System.Random _rng = new System.Random();
        Obj _event;
        int _pickupUid;
        double _tPickup, _tDance, _tSave;

        static HashSet<string> Set(string s) => new HashSet<string>(s.Split(' '));

        public Monde(Reserve store)
        {
            Catalogue.Load();
            Store = store;
            _event = Catalogue.EventAt(Now());
            // Actions autorisées et type exact de chaque champ : i entier, f nombre, s texte, b booléen, d objet.
            Act("hello", "lang:?", Hello);
            Act("set_world", "lang:s", SetWorld);
            Act("create_profile", "name:s look:d", CreateProfile);
            Act("set_look", "look:d", SetLook);
            Act("buy", "item:s", Buy);
            Act("shop_buy", "item:s cur:s price:i order:s", ShopBuy);
            Act("shop_gift", "", ShopGift);
            Act("travel", "room:s", Travel);
            Act("move", "x:i y:i", (s, p) => Go(s, p, Pas.Walk));
            Act("run", "x:i y:i", (s, p) => Go(s, p, Pas.Run));
            Act("interact", "uid:i", Interact);
            Act("collect", "uid:i", Collect);
            Act("emote", "id:s", (s, p) => Emote(s, p.S("id")));
            Act("shake", "id:s", (s, p) => Duo(s, p.S("id"), "main"));
            Act("duo", "id:s kind:s", (s, p) => Duo(s, p.S("id"), p.S("kind")));
            Act("duo_no", "id:s", (s, p) => Ok()); // hors ligne, personne n'invite
            Act("aide", "id:s", (s, p) => Help(s, p.S("id")));
            Act("aide_mode", "on:i", (s, p) => HelpMode(s, p.I("on")));
            Act("aide_stop", "", (s, p) => { EndHelp(s); return Ok(); });
            Act("set_access", "mode:i", (s, p) => { if (p.I("mode") < 0 || p.I("mode") > 3) return Err("bad_request"); s.Profile["access"] = p.I("mode"); Touch(s); return Ok(); });
            Act("set_duos", "mode:i", (s, p) => { if (p.I("mode") < 0 || p.I("mode") > 2) return Err("bad_request"); s.Profile["duos"] = p.I("mode"); Touch(s); return Ok(); });
            Act("chat", "text:s", Chat);
            Act("quick", "index:i", Quick);
            Act("home_place", "item:s x:i y:i rot:i", HomePlace);
            Act("home_move", "uid:i x:i y:i rot:i", HomeMove);
            Act("home_store", "uid:i", HomeStore);
            Act("home_style", "floor:i wall:i", HomeStyle);
            Act("home_open", "open:b", (s, p) => { HomeOf(s)["open"] = p.B("open"); Touch(s); Placed(s, Mine(s)); return Ok(); });
            Act("block", "id:s", Block);
            Act("unblock", "id:s", Unblock);
            Act("report", "id:s reason:s msg:?", Report);
            Act("set_guided", "on:b", (s, p) => { s.Profile["guided"] = p.B("on"); Touch(s); return Ok(); });
            Act("game_start", "game:s", GameStart);
            Act("game_finish", "token:s score:i", GameFinish);
            Act("fusion_finish", "token:s moves:t", FusionFinish);
            Act("car_enter", "", CarEnter);
            Act("car_lights", "beam:i blink:i", CarLights);
            Act("car_exit", "", CarExit);
            Act("car_home", "", CarHome);
            Act("car_try", "car:s", CarTry);
            Act("car_buy", "car:s", CarBuy);
            Act("car_pick", "car:s paint:i", CarPick);
            Act("car_move", "x:f y:f a:f v:f", CarMove);
            Act("car_style", "car:s light:i glow:i cloth:i", CarStyle);
            Act("car_hit", "zone:i force:f", CarHit);
            Act("car_repair", "car:s", CarRepair);
            Act("bus_door", "open:b", BusDoor);
            Act("bus_board", "id:s", BusBoard);
            Act("bus_leave", "", BusLeave);
            ModuleActs();
        }

        void Act(string name, string shape, Func<Seance, Obj, Obj> run) =>
            _acts[name] = (shape.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(f => (f.Split(':')[0], f.Split(':')[1][0])).ToArray(), run);

        public double Now() => Clock();
        void Emit(string pid, string ev, Obj d) => Outbound?.Invoke(pid, ev, d);

        // --- Connexion ---------------------------------------------------------------

        public Seance Connect(string pid, Obj botProfile = null)
        {
            if (Sessions.ContainsKey(pid)) Disconnect(pid);
            var profile = botProfile;
            if (profile == null)
            {
                var raw = Store.Load(pid);
                profile = raw == null ? Profil.Create(pid) : Profil.Sanitize(raw, pid);
            }
            var s = Sessions[pid] = new Seance { Pid = pid, Profile = profile, Bot = botProfile != null, Altered = botProfile == null && Store.Altered };
            AllPlaced(s);
            return s;
        }

        public void Disconnect(string pid)
        {
            if (!Sessions.TryGetValue(pid, out var s)) return;
            Leave(s);
            Save(s);
            foreach (var id in Rooms.Keys.Where(k => Modules.ReadPlace(k).owner == pid).ToList()) DropRoom(id);
            Sessions.Remove(pid);
        }

        public void SaveAll() { foreach (var s in Sessions.Values) Save(s); }

        // --- Point d'entrée ----------------------------------------------------------

        public Obj Execute(string pid, string action, Obj payload)
        {
            if (!Sessions.TryGetValue(pid, out var s)) return Err("no_session");
            if (action.StartsWith("admin_")) return Err("admin_only");
            if (!_acts.TryGetValue(action, out var act) || !ShapeOk(payload, act.shape)) return Err("bad_request");
            if (!s.Limiter.Allow(action, Now())) return Err("too_fast");
            if (s.Name == "" && action != "hello" && action != "create_profile") return Err("no_profile");
            if (s.State == "drive" && NotDriving.Contains(action)) return Err("driving");
            if (s.State == "bus" && (NotRiding.Contains(action) || action == "emote" && payload.S("id").StartsWith("dance"))) return Err("riding");
            if (!s.Bot && !Profil.Balanced(s.Profile))
            {
                // Le solde ne suit plus les comptes : la trace est gardée et le solde retrouve sa valeur, sans sanction.
                Store.Proof(pid, "solde", new Obj { ["coins"] = s.Profile.I("coins"), ["iams"] = s.Profile.I("iams"), ["books_coins"] = Profil.Expected(s.Profile, "coins"), ["books_iams"] = Profil.Expected(s.Profile, "iams") }, Now());
                Profil.Restore(s.Profile);
                Touch(s);
                if (action != "hello") return Err("bad_books");
            }
            Profil.RollDay(s.Profile, Now());
            VipCheck(s);
            return act.run(s, payload);
        }

        static bool ShapeOk(Obj p, (string key, char type)[] shape)
        {
            if (p.Count != shape.Count(f => f.type != '?' || p.ContainsKey(f.key))) return false;
            foreach (var f in shape)
            {
                if (!p.TryGetValue(f.key, out var v)) { if (f.type == '?') continue; return false; } // champ facultatif
                bool ok = f.type == 'i' ? v is int : f.type == 'f' ? Obj.IsNum(v) : f.type == 'b' ? v is bool
                    : f.type == 's' || f.type == '?' ? v is string t && t.Length <= 400 : f.type == 't' ? v is string l && l.Length <= Fusion.Most : v is Obj o && o.Count <= 64;
                if (!ok) return false;
            }
            return true;
        }

        /// Place du monde de cette personne : là où elle arrive et où l'on revient.
        static string Square(Seance s) => Catalogue.Local(s.Profile.S("world"), "plaza");

        Obj SetWorld(Seance s, Obj p)
        {
            if (!Catalogue.Worlds.Contains(p.S("lang"))) return Err("bad_request");
            s.Profile["world"] = p.S("lang");
            Touch(s);
            return Ok();
        }

        Obj Hello(Seance s, Obj p)
        {
            // Première connexion : le monde de départ suit la langue du jeu. Ensuite, seul « set_world » le change.
            if (s.Profile.S("world") == "" && p != null && Catalogue.Worlds.Contains(p.S("lang"))) { s.Profile["world"] = p.S("lang"); Touch(s); }
            if (s.Name != "" && s.Room == "") Enter(s, Square(s));
            var d = new Obj { ["profile"] = PrivateView(s), ["room"] = s.Room != "" ? Snapshot(s) : new Obj(), ["event"] = _event.Copy(), ["now"] = Now() };
            if (s.Altered) d["notice"] = "altered";
            s.Altered = false;
            return Ok(d);
        }

        Obj CreateProfile(Seance s, Obj p)
        {
            if (s.Name != "") return Err("already_created");
            var bad = FiltreChat.CheckName(p.S("name"));
            if (bad != "") return Err(bad);
            var look = Catalogue.CleanLook(p.O("look"), Profil.Owned(s.Profile));
            if (look == null) return Err("bad_look");
            s.Profile["name"] = FiltreChat.Clean(p.S("name"));
            s.Profile["look"] = look;
            bool gift = Profil.Gift(s.Profile, Now());
            AllPlaced(s);
            Touch(s);
            Save(s); // le cadeau et sa marque sont écrits tout de suite
            var res = Hello(s, null);
            if (gift) res.O("data")["gift"] = new Obj { ["coins"] = Catalogue.StartCoins, ["iams"] = Catalogue.StartIams };
            return res;
        }

        Obj SetLook(Seance s, Obj p)
        {
            var look = Catalogue.CleanLook(p.O("look"), Profil.Owned(s.Profile));
            if (look == null) return Err("bad_look");
            Dressed(s, s.Look, look);
            s.Profile["look"] = look;
            Touch(s);
            if (s.Room != "") Cast(s.Room, "look", new Obj { ["id"] = s.Pid, ["look"] = look }, s.Pid);
            return Ok();
        }

        /// Ancien achat, en YAMS, encore utilisé par le studio de mode.
        Obj Buy(Seance s, Obj p)
        {
            var kind = Catalogue.Kind(p.S("item"));
            return kind == "wear" || kind == "furniture" ? Purchase(s, p.S("item"), "", Catalogue.Price(p.S("item")), Guid.NewGuid().ToString("N")) : Err("not_for_sale");
        }

        Obj ShopBuy(Seance s, Obj p)
        {
            var cur = p.S("cur");
            if (cur != "" && cur != "iams" || !System.Text.RegularExpressions.Regex.IsMatch(p.S("order"), "^[a-f0-9]{32}\\z")) return Err("bad_request");
            return Purchase(s, p.S("item"), cur, p.I("price"), p.S("order"));
        }

        /// Un achat vérifie tout avant de payer. Paiement, article et reçu sont dans le même profil, écrit d'un seul bloc.
        /// `order` : numéro de la confirmation. Le même numéro ne paie et ne donne jamais deux fois.
        Obj Purchase(Seance s, string item, string cur, int price, string order)
        {
            var done = Profil.Receipt(s.Profile, order);
            if (done != null) return done.S("item") == item && done.S("cur") == cur ? Ok(new Obj { ["again"] = true }) : Err("bad_request");
            var kind = Catalogue.Kind(item);
            int cost = Catalogue.Price(item, cur);
            if (kind == "" || cost <= 0) return Err("not_for_sale");
            if (Modules.VipItem(item) && !VipOn(s)) return Err("vip_only");
            if (price != cost) return Err("price_changed");
            int had = Profil.Count(s.Profile, item);
            if (kind != "furniture" && had > 0) return Err("already_owned");
            if (had >= 999) return Err("too_many");
            if (!Profil.Pay(s.Profile, -cost, "Achat : " + Catalogue.Article(item).S("name"), Now(), cur)) return Err(cur == "iams" ? "too_poor_iams" : "too_poor");
            switch (kind)
            {
                case "wear": s.Profile.L("wear").Add(item); break;
                case "move": s.Profile.L("moves").Add(item); break;
                case "car": s.Garage.O("cars")[item] = Voitures.All.O(item).I("paint"); break;
                default: s.Profile.O("furniture")[item] = had + 1; break;
            }
            Profil.Sign(s.Profile, order, item, cur, cost, Now());
            Touch(s);
            Save(s);
            return Ok();
        }

        Obj ShopGift(Seance s, Obj p)
        {
            if (!Profil.DayGift(s.Profile, Now())) return Err("gift_done");
            Touch(s);
            Save(s);
            return Ok(new Obj { ["gain"] = Catalogue.ShopGift });
        }

        // --- Lieux et déplacements ---------------------------------------------------

        Obj Travel(Seance s, Obj p)
        {
            var id = p.S("room");
            if (id == "home") id = "home:" + s.Pid;
            if (id == s.Room) return Err("already_there");
            if (id.StartsWith("home:"))
            {
                var (owner, n) = Modules.ReadPlace(id);
                // Un hôte déconnecté, fermé ou bloqué donne la même réponse, pour ne pas révéler un blocage.
                if (!Sessions.TryGetValue(owner, out var h) || !(Modules.LotOf(h.Profile, n) is Obj home) || owner != s.Pid && (!home.B("open") || Blocked(owner, s.Pid))) return Err("home_closed");
            }
            else if (!Catalogue.Rooms.ContainsKey(id)) return Err("bad_request");
            if (Room(id).Members.Count >= RoomCapacity) return Err("room_full");
            Enter(s, id);
            Visited(s, id);
            return Ok(new Obj { ["room"] = Snapshot(s) });
        }

        Obj Go(Seance s, Obj p, float speed)
        {
            if (s.Aide != null) return GoTogether(s, p);
            var grid = Room(s.Room).Grid;
            var goal = new Vector2Int(p.I("x"), p.I("y"));
            if (grid.Solid(goal)) return Err("no_path");
            goal = SpareTile(s, goal);
            var start = TileOf(s);
            // On quitte un siège par l'avant, jamais à travers le dossier.
            bool was = grid.Solid(start);
            var front = start + Pas.Dirs[s.Dir];
            var path = new List<Vector2Int>();
            if (was && grid.Free(front))
            {
                path = grid.Path(front, goal);
                if (path.Count > 0) path.Insert(0, start);
            }
            if (path.Count == 0)
            {
                grid.Block(start, false);
                path = grid.Path(start, goal);
                grid.Block(start, was);
            }
            if (path.Count == 0) return Err("no_path");
            Walked(s);
            s.Path = path;
            s.Counted = 0;
            s.T0 = Now();
            s.Speed = speed;
            s.State = "";
            s.Tile = goal;
            if (path.Count > 1) s.Dir = Pas.DirOf(path[path.Count - 1] - path[path.Count - 2], s.Dir);
            Cast(s.Room, "move", new Obj { ["id"] = s.Pid, ["path"] = Tiles(path), ["speed"] = (double)speed }, s.Pid);
            return Ok();
        }

        HashSet<Vector2Int> Taken(Seance s, params string[] ignored) => new HashSet<Vector2Int>(Room(s.Room).Members.Where(m => m != s.Pid && !ignored.Contains(Sessions[m].State)).Select(m => Sessions[m].Tile));

        /// Case voulue, ou la plus proche où personne ne se tient ni ne se rend.
        Vector2Int SpareTile(Seance s, Vector2Int want)
        {
            var taken = Taken(s, "sit", "drive", "bus");
            if (!taken.Contains(want)) return want;
            var grid = Room(s.Room).Grid;
            var best = want;
            float least = float.MaxValue;
            for (int x = want.x - 3; x <= want.x + 3; x++)
                for (int y = want.y - 3; y <= want.y + 3; y++)
                {
                    var t = new Vector2Int(x, y);
                    float d = (t - want).magnitude;
                    if (d < least && grid.Free(t) && !taken.Contains(t) && grid.Path(want, t).Count > 0) { best = t; least = d; }
                }
            return best;
        }

        public Vector2Int TileOf(Seance s) => s.Path.Count == 0 ? s.Tile : Pas.Along(s.Path, Now() - s.T0, s.Speed);

        Obj Interact(Seance s, Obj p)
        {
            var it = Room(s.Room).Items.Cast<Obj>().FirstOrDefault(o => o.I("uid") == p.I("uid"));
            if (it == null) return Err("gone");
            if (!Near(s, Catalogue.Area(it))) return Err("too_far");
            var def = Catalogue.Furniture.O(it.S("item"));
            if (def.B("seat")) return Sit(s, it);
            switch (def.S("use"))
            {
                case "daily": return Daily(s);
                case "dance": return Emote(s, "dance");
                case "": return Err("nothing");
                default: return Ok(new Obj { ["open"] = def.S("use") });
            }
        }

        Obj Sit(Seance s, Obj it)
        {
            var from = TileOf(s);
            Vector2Int? best = null;
            foreach (var t in Catalogue.Area(it).allPositionsWithin)
                if (!Room(s.Room).Members.Any(m => m != s.Pid && Sessions[m].State == "sit" && Sessions[m].Tile == t) && (best == null || (t - from).magnitude < (best.Value - from).magnitude))
                    best = t;
            if (best == null) return Err("seat_taken");
            EndHelp(s);
            bool chair = s.Look.S("chair") != "";
            // En fauteuil roulant, on se gare à côté du siège, tourné du même côté.
            s.Tile = chair ? SpareTile(s, from) : best.Value;
            Walked(s);
            s.Path.Clear();
            s.Dir = (it.I("rot") + 1) % 4;
            s.State = chair ? "" : "sit";
            Cast(s.Room, "state", Pose(s), s.Pid);
            return Ok();
        }

        Obj Daily(Seance s)
        {
            if (s.Profile.B("daily_done")) return Err("daily_done");
            s.Profile["daily_done"] = true;
            Profil.Pay(s.Profile, Catalogue.DailyBonus, "Vœu du jour", Now());
            Touch(s);
            return Ok(new Obj { ["gain"] = Catalogue.DailyBonus });
        }

        Obj Collect(Seance s, Obj p)
        {
            var room = Room(s.Room);
            int uid = p.I("uid");
            if (!room.Pickups.TryGetValue(uid, out var at)) return Err("gone");
            if (!Near(s, new RectInt(at, Vector2Int.one))) return Err("too_far");
            int gain = Mathf.Min(5, Catalogue.EventCap - s.Profile.I("event_today"));
            if (gain <= 0) return Err("event_cap");
            room.Pickups.Remove(uid);
            EventGain(s, gain, "Igname dorée");
            Cast(s.Room, "pickup_gone", new Obj { ["uid"] = uid });
            return Ok(new Obj { ["gain"] = gain });
        }

        Obj Emote(Seance s, string id)
        {
            if (!Catalogue.Emotes.ContainsKey(id)) return Err("bad_request");
            if (!s.Bot && Catalogue.Moves.ContainsKey(id) && !s.Profile.L("moves").Contains(id)) return Err("move_locked");
            if (id.StartsWith("dance"))
            {
                EndHelp(s);
                Walked(s);
                if (s.Path.Count > 0) s.Tile = SpareTile(s, TileOf(s));
                s.Path.Clear();
                s.State = "dance";
                s.Dance = id.Length > 6 ? id.Substring(6) : "";
                Cast(s.Room, "state", Pose(s), s.Pid);
            }
            else
            {
                if (s.State == "dance") s.State = "";
                Cast(s.Room, "emote", new Obj { ["id"] = s.Pid, ["emote"] = id }, s.Pid);
                if (id == "hello" || id == "wave" || id == "bigwave") Step(s, "greet", 1, s.Room);
            }
            return Ok();
        }

        const double HandTime = 30;
        public bool Offering(Seance s) => s.Hand != "" && Now() - s.HandAt < HandTime;

        /// Interactions à deux. Hors ligne, les habitants n'ont pas d'âge : seules les interactions amicales existent.
        public static readonly string[] Friendly = { "main", "calin", "danse" }, Tender = { "bisou", "embrasser", "amour" };

        /// Interaction à deux, seulement si les deux la proposent, debout ou en fauteuil sur deux cases voisines.
        Obj Duo(Seance s, string id, string kind)
        {
            if (Tender.Contains(kind)) return Err("duo_adult");
            if (!Friendly.Contains(kind) || id == s.Pid || !Sessions.TryGetValue(id, out var o) || o.Room != s.Room || Blocked(s.Pid, id)) return Err("bad_request");
            bool Ready(Seance q) => q.State == "" || q.State == "dance";
            if (!Ready(s) || !Ready(o)) return Err("busy");
            if (s.Profile.I("duos", 2) < 1) return Err("duo_off");
            bool again = s.Hand == id && s.HandKind == kind && Offering(s), both = o.Hand == s.Pid && o.HandKind == kind && Offering(o);
            (s.Hand, s.HandKind, s.HandAt) = (id, kind, Now());
            if (!both)
            {
                if (!again) Emit(id, kind == "main" ? "shake_ask" : "duo_ask", new Obj { ["id"] = s.Pid, ["name"] = s.Name, ["kind"] = kind });
                return Ok();
            }
            Vector2Int a = TileOf(s), b = TileOf(o);
            if (a != s.Tile || b != o.Tile || (a - b).sqrMagnitude != 1) return Ok();
            EndHelp(s);
            EndHelp(o);
            s.Hand = o.Hand = s.State = o.State = "";
            s.Dir = Pas.DirOf(b - a, s.Dir);
            o.Dir = Pas.DirOf(a - b, o.Dir);
            Cast(s.Room, kind == "main" ? "shake" : "duo", new Obj { ["a"] = o.Pid, ["b"] = s.Pid, ["kind"] = kind }, s.Pid);
            return Ok();
        }

        // --- Chat et modération ------------------------------------------------------

        Obj Chat(Seance s, Obj p)
        {
            if (s.Profile.B("guided")) return Err("guided");
            var (bad, text) = Vet(s, p.S("text"));
            if (bad != "") return Err(bad);
            Say(s, text, false);
            return Ok();
        }

        /// Contrôle un texte libre. Trois refus en dix minutes suspendent l'écriture.
        (string error, string text) Vet(Seance s, string raw)
        {
            if (Now() < s.Profile.F("muted_until")) return ("muted", "");
            var (verdict, text) = FiltreChat.Check(raw);
            if (verdict == "empty") return ("bad_request", "");
            if (verdict == "pii") return ("chat_pii", "");
            if (verdict != "refuse") return ("", text);
            var strikes = s.Profile.L("strikes").Where(t => Now() - Obj.Num(t) < StrikeWindow).Append(Now()).ToList();
            bool mute = strikes.Count >= 3;
            s.Profile["strikes"] = mute ? new List<object>() : strikes;
            if (mute) s.Profile["muted_until"] = Now() + MuteTime;
            Touch(s);
            return (mute ? "muted" : "chat_refused", "");
        }

        Obj Quick(Seance s, Obj p)
        {
            int i = p.I("index");
            if (i < 0 || i >= Catalogue.Quick.Count) return Err("bad_request");
            Say(s, Catalogue.Quick[i], true);
            return Ok();
        }

        int _spoken;
        void Say(Seance s, string text, bool safe)
        {
            var room = Room(s.Room);
            int n = ++_spoken; // numéro du message, pour le signaler lui et pas un autre
            room.Log.Add(new Obj { ["n"] = n, ["t"] = (int)Now(), ["id"] = s.Pid, ["name"] = s.Name, ["text"] = text });
            if (room.Log.Count > 40) room.Log.RemoveAt(0);
            foreach (var pid in room.Members.ToList())
                // En chat guidé, on ne reçoit pas non plus de texte libre.
                if (!Blocked(pid, s.Pid) && (safe || !Sessions[pid].Profile.B("guided")))
                    Emit(pid, "chat", new Obj { ["id"] = s.Pid, ["name"] = s.Name, ["text"] = text, ["role"] = RoleOf(s), ["n"] = n });
        }

        Obj Block(Seance s, Obj p)
        {
            var id = p.S("id");
            if (id == s.Pid || !Sessions.TryGetValue(id, out var other)) return Err("bad_request");
            if (s.Profile.O("blocked").Count >= 500) return Err("too_many");
            if (s.Aide?.Id == id) EndHelp(s);
            s.Profile.O("blocked")[id] = other.Name;
            Touch(s);
            Save(s);
            if (other.Room == s.Room)
                foreach (var (to, who) in new[] { (s.Pid, id), (id, s.Pid) })
                {
                    Emit(to, "left", new Obj { ["id"] = who });
                    Emit(to, "car_gone", new Obj { ["id"] = who });
                }
            // Un joueur bloqué ne reste pas dans la maison de celui qui le bloque.
            if (Modules.ReadPlace(other.Room).owner == s.Pid)
            {
                Enter(other, Square(other));
                Emit(id, "room", new Obj { ["room"] = Snapshot(other) });
            }
            return Ok();
        }

        Obj Unblock(Seance s, Obj p)
        {
            var id = p.S("id");
            if (!s.Profile.O("blocked").Remove(id)) return Err("bad_request");
            Touch(s);
            if (Sessions.TryGetValue(id, out var o) && o.Room == s.Room && !Blocked(id, s.Pid))
                foreach (var (to, who) in new[] { (s, o), (o, s) })
                {
                    Emit(to.Pid, "joined", PublicView(who));
                    if (who.Car?.B("out") ?? false) Emit(to.Pid, "car", CarView(who));
                }
            return Ok();
        }

        Obj Report(Seance s, Obj p)
        {
            var id = p.S("id");
            var all = s.Room == "" ? new List<Obj>() : Room(s.Room).Log;
            // msg : numéro du message visé. Son auteur peut déjà être parti : le message suffit.
            var seen = p.S("msg") == "" ? null : all.FirstOrDefault(m => m.I("n").ToString() == p.S("msg") && m.S("id") == id);
            if (id == s.Pid || !Catalogue.Reasons.ContainsKey(p.S("reason")) || (p.S("msg") == "" ? !Sessions.ContainsKey(id) : seen == null)) return Err("bad_request");
            var log = all.Where(m => m.S("id") == id || m.S("id") == s.Pid).ToList();
            log = log.Skip(Math.Max(0, log.Count - 15)).ToList();
            if (seen != null && !log.Contains(seen)) log.Insert(0, seen);
            log = log.Select(m => { if (m != seen) return m; var c = m.Copy(); c["seen"] = true; return c; }).ToList();
            Store.Report(new Obj
            {
                ["t"] = (int)Now(), ["by"] = s.Pid, ["target"] = id, ["target_name"] = seen?.S("name") ?? Sessions[id].Name, ["reason"] = p.S("reason"),
                ["room"] = s.Room, ["context"] = log.Cast<object>().ToList(), ["status"] = "open",
            });
            return Ok();
        }

        bool Blocked(string a, string b) => Sessions[a].Profile.O("blocked").ContainsKey(b) || Sessions[b].Profile.O("blocked").ContainsKey(a);

        // --- Maison ------------------------------------------------------------------

        Obj HomePlace(Seance s, Obj p)
        {
            var home = HomeOf(s);
            var stock = s.Profile.O("furniture");
            var item = p.S("item");
            if (stock.I(item) < 1) return Err("not_owned");
            if (home.L("items").Count >= HomeItemCap) return Err("too_many");
            if (!Maison.CanPlace(home, item, p.I("x"), p.I("y"), p.I("rot")) || Occupied(s, item, p)) return Err("bad_place");
            if (stock.I(item) == 1) stock.Remove(item);
            else stock[item] = stock.I(item) - 1;
            home.L("items").Add(Maison.Item(home.I("next_uid"), item, p.I("x"), p.I("y"), p.I("rot")));
            home["next_uid"] = home.I("next_uid") + 1;
            return HomeChanged(s);
        }

        static Obj Find(List<object> items, int uid) => items.Cast<Obj>().FirstOrDefault(o => o.I("uid") == uid);

        Obj HomeMove(Seance s, Obj p)
        {
            var items = HomeOf(s).L("items");
            var it = Find(items, p.I("uid"));
            if (it == null) return Err("gone");
            if (!Maison.CanPlace(HomeOf(s), it.S("item"), p.I("x"), p.I("y"), p.I("rot"), p.I("uid")) || Occupied(s, it.S("item"), p)) return Err("bad_place");
            foreach (var k in new[] { "x", "y", "rot" }) it[k] = p.I(k);
            return HomeChanged(s);
        }

        Obj HomeStore(Seance s, Obj p)
        {
            var items = HomeOf(s).L("items");
            var it = Find(items, p.I("uid"));
            if (it == null) return Err("gone");
            var stock = s.Profile.O("furniture");
            stock[it.S("item")] = stock.I(it.S("item")) + 1;
            items.Remove(it);
            return HomeChanged(s);
        }

        Obj HomeStyle(Seance s, Obj p)
        {
            int f = p.I("floor"), w = p.I("wall");
            if (f < 0 || f >= Catalogue.Floors.Count || w < 0 || w >= Catalogue.Walls.Count) return Err("bad_request");
            if ((((Obj)Catalogue.Floors[f]).B("vip") || ((Obj)Catalogue.Walls[w]).B("vip")) && !VipOn(s)) return Err("vip_only");
            HomeOf(s)["floor"] = f;
            HomeOf(s)["wall"] = w;
            return HomeChanged(s);
        }

        /// Vrai si quelqu'un se tient sous l'emplacement visé.
        bool Occupied(Seance s, string item, Obj p)
        {
            if (Catalogue.Flat(item) || !Rooms.TryGetValue(Modules.PlaceId(s.Pid, Mine(s)), out var room)) return false;
            var rect = Catalogue.Area(item, p.I("x"), p.I("y"), p.I("rot"));
            return room.Members.Any(m => rect.Contains(TileOf(Sessions[m])) || rect.Contains(Sessions[m].Tile));
        }

        Obj HomeChanged(Seance s)
        {
            Touch(s);
            var home = HomeOf(s);
            var id = Modules.PlaceId(s.Pid, Mine(s));
            Placed(s, Mine(s));
            if (!Rooms.TryGetValue(id, out var room)) return Ok();
            Rebuild(room, home);
            foreach (var pid in room.Members.ToList())
            {
                // Un siège a pu disparaître : on relève les personnes assises.
                var m = Sessions[pid];
                if (m.State != "sit") continue;
                m.State = "";
                if (room.Grid.Solid(m.Tile)) m.Tile = room.Spawn;
                Cast(id, "state", Pose(m), pid);
            }
            Cast(id, "home", new Obj { ["home"] = home });
            return Ok();
        }

        // --- Véhicules ---------------------------------------------------------------
        // La conduite est simulée par le client. L'autorité vérifie la vitesse, le terrain et les bornes avant de diffuser.

        public Obj CarView(Seance s)
        {
            var v = s.Car.Copy();
            v["car"] = s.CarId;
            v["id"] = s.Pid;
            v["name"] = s.Name;
            v["on"] = s.State == "drive";
            v["riders"] = Riders(s).Select(r => (object)new List<object> { r.Pid, r.Place }).ToList();
            return v;
        }

        /// Remet la voiture active dans le garage, où elle n'est visible que de son propriétaire.
        void GarageCar(Seance s)
        {
            DropCar(s);
            var active = s.Garage.S("active");
            NewCar(s, active, s.Garage.O("cars").I(active), Voitures.HomeSpot(active), false);
        }

        void NewCar(Seance s, string id, int paint, double[] spot, bool test)
        {
            var st = Voitures.StyleOf(s.Garage, id);
            s.Car = new Obj
            {
                ["id"] = id, ["paint"] = paint, ["x"] = spot[0], ["y"] = spot[1], ["a"] = spot[2], ["v"] = 0.0, ["test"] = test, ["out"] = test, ["beam"] = 0, ["blink"] = 0, ["door"] = false,
                ["light"] = st.I("light"), ["glow"] = st.I("glow"), ["cloth"] = st.I("cloth"), ["hurt"] = test ? Voitures.NoHurt() : st.L("hurt"), ["lost"] = test ? 0 : st.I("lost"),
            };
            s.CarAt = Now();
            s.CarRoom = 2;
            s.CarFast = 0;
            s.CarTiles.Clear();
        }

        void DropCar(Seance s)
        {
            if (s.Car == null) return;
            Unpark(s);
            foreach (var r in Riders(s).ToList()) Alight(r);
            s.Car = null;
            Cast(s.Room, "car_gone", new Obj { ["id"] = s.Pid }, s.Pid);
        }

        /// À l'arrêt et sans conducteur, la voiture occupe ses cases : les piétons la contournent.
        void Park(Seance s)
        {
            var grid = Room(s.Room).Grid;
            foreach (var t in Voitures.Tiles(s.Car).Where(grid.Free))
            {
                grid.Block(t, true);
                s.CarTiles.Add(t);
            }
        }

        void Unpark(Seance s)
        {
            foreach (var t in s.CarTiles) Room(s.Room).Grid.Block(t, false);
            s.CarTiles.Clear();
        }

        void ShowCar(Seance s, bool skipSelf = true) => Cast(s.Room, "car", CarView(s), s.Pid, skipSelf);
        void TellOwner(Seance s) => Emit(s.Pid, "car", CarView(s));

        bool NearUse(Seance s, string use) => Catalogue.Base(s.Room) == "city" && Room(s.Room).Items.Cast<Obj>().Any(it => Catalogue.Furniture.O(it.S("item")).S("use") == use && Near(s, Catalogue.Area(it)));

        Obj CarEnter(Seance s, Obj p)
        {
            if (s.Car == null || s.State == "drive") return Err("no_car");
            if (Voitures.Gap(s.Car, TileOf(s) + new Vector2(0.5f, 0.5f)) > Voitures.Reach) return Err("too_far");
            SitIn(s);
            return Ok(new Obj { ["car"] = CarView(s) });
        }

        void SitIn(Seance s)
        {
            EndHelp(s);
            Unpark(s);
            s.Path.Clear();
            s.Tile = Vector2Int.FloorToInt(Voitures.At(s.Car));
            s.State = "drive";
            s.Car["out"] = true;
            s.CarAt = Now();
            Cast(s.Room, "state", Pose(s), s.Pid);
            ShowCar(s);
        }

        static double Wrap(double a) => a - 2 * Math.PI * Math.Floor((a + Math.PI) / (2 * Math.PI));

        Obj CarMove(Seance s, Obj p)
        {
            if (s.State != "drive") return Err("no_car");
            var c = s.Car;
            var grid = Room(s.Room).Grid;
            var to = new Vector2((float)p.F("x"), (float)p.F("y"));
            var t = Vector2Int.FloorToInt(to);
            double top = Voitures.All.O(s.CarId).F("top"), now = Now();
            // Réserve de distance, remplie par le temps qui passe : un à-coup est toléré, pas un bond de plus d'une seconde.
            s.CarRoom = Math.Min(s.CarRoom + top * 1.25 * Math.Max(now - s.CarAt, 0), top * 1.25);
            s.CarAt = now;
            double step = (to - Voitures.At(c)).magnitude;
            if (grid.Solid(t) || step > s.CarRoom + 0.5 || c.B("door") && step > 0.3)
                return Err("bad_move").With("data", new Obj { ["car"] = CarView(s) });
            c["x"] = p.F("x");
            c["y"] = p.F("y");
            c["a"] = Wrap(p.F("a"));
            double v = Math.Max(-top, Math.Min(top * 1.25, p.F("v")));
            c["v"] = v;
            s.CarRoom = Math.Max(s.CarRoom - step, 0);
            // Vitesse la plus haute vue dans la dernière seconde : elle borne la force des chocs.
            if (Math.Abs(v) >= s.CarFast || now - s.CarFastAt > 1)
            {
                s.CarFast = Math.Abs(v);
                s.CarFastAt = now;
            }
            s.Tile = t;
            foreach (var r in Riders(s)) r.Tile = t;
            ShowCar(s);
            return Ok();
        }

        /// Phares (0 automatiques, 1 allumés, 2 éteints) et clignotants (0 aucun, 1 gauche, 2 droite, 3 détresse).
        Obj CarLights(Seance s, Obj p)
        {
            if (s.State != "drive") return Err("no_car");
            if (p.I("beam") < 0 || p.I("beam") > 2 || p.I("blink") < 0 || p.I("blink") > 3) return Err("bad_request");
            s.Car["beam"] = p.I("beam");
            s.Car["blink"] = p.I("blink");
            ShowCar(s);
            return Ok();
        }

        Obj CarExit(Seance s, Obj p)
        {
            if (s.State != "drive") return Err("no_car");
            Park(s);
            var spot = Voitures.Beside(Room(s.Room).Grid, s.Car, Room(s.Room).Spawn, Taken(s, "sit", "drive"));
            if (spot == null)
            {
                Unpark(s);
                return Err("no_exit");
            }
            s.Car["v"] = 0.0;
            s.Car["blink"] = 0;
            s.Car["door"] = Voitures.Kind(s.CarId) == "bus"; // un bus garé reste ouvert
            s.Tile = spot.Value;
            s.Path.Clear();
            s.State = "";
            s.Dir = Pas.DirOf(Voitures.At(s.Car) - spot.Value, s.Dir);
            Cast(s.Room, "state", Pose(s), s.Pid);
            ShowCar(s, false);
            return Ok();
        }

        /// Rappelle la voiture au garage, d'où qu'elle soit. Met aussi fin à un essai.
        Obj CarHome(Seance s, Obj p)
        {
            if (Catalogue.Base(s.Room) != "city") return Err("no_car");
            if (s.State == "drive")
            {
                s.State = "";
                s.Tile = SpareTile(s, Room(s.Room).Spawn);
                Cast(s.Room, "state", Pose(s).With("jump", true), s.Pid);
            }
            GarageCar(s);
            TellOwner(s);
            return Ok();
        }

        Obj CarTry(Seance s, Obj p)
        {
            var id = p.S("car");
            var def = Voitures.All.O(id);
            if (def == null) return Err("bad_request");
            if (!NearUse(s, "dealer")) return Err("too_far");
            // La place d'essai doit être libre.
            var spot = Voitures.Spot("TRY_SPOT");
            var at = new Vector2((float)spot[0], (float)spot[1]);
            foreach (var o in Room(s.Room).Members.Where(m => m != s.Pid).Select(m => Sessions[m].Car))
                if (o != null && o.B("out") && (Voitures.At(o) - at).magnitude < Voitures.Half(Voitures.Id(o)).y + Voitures.Half(id).y + 0.4f) return Err("spot_taken");
            DropCar(s);
            NewCar(s, id, s.Garage.O("cars").I(id, def.I("paint")), spot, true);
            TellOwner(s);
            SitIn(s);
            return Ok(new Obj { ["car"] = CarView(s) });
        }

        Obj CarBuy(Seance s, Obj p)
        {
            var id = p.S("car");
            var def = Voitures.All.O(id);
            if (def == null) return Err("bad_request");
            if (s.Garage.O("cars").ContainsKey(id)) return Err("already_owned");
            if (!NearUse(s, "dealer")) return Err("too_far");
            var paid = Purchase(s, id, "", def.I("price"), Guid.NewGuid().ToString("N"));
            if (!paid.B("ok")) return paid;
            s.Garage["active"] = id;
            Touch(s);
            Save(s);
            GarageCar(s);
            TellOwner(s);
            return Ok();
        }

        Obj CarPick(Seance s, Obj p)
        {
            var id = p.S("car");
            if (!s.Garage.O("cars").ContainsKey(id) || p.I("paint") < 0 || p.I("paint") >= Voitures.Count("PAINTS")) return Err("bad_request");
            bool swap = s.Garage.S("active") != id;
            s.Garage.O("cars")[id] = p.I("paint");
            s.Garage["active"] = id;
            Touch(s);
            if (Catalogue.Base(s.Room) != "city") return Ok();
            if (swap || s.Car == null || s.Car.B("test")) GarageCar(s);
            else
            {
                s.Car["paint"] = p.I("paint");
                if (s.Car.B("out")) ShowCar(s);
            }
            TellOwner(s);
            return Ok();
        }

        /// Lumières et tissu : gratuits, à tout moment.
        Obj CarStyle(Seance s, Obj p)
        {
            var id = p.S("car");
            if (!s.Garage.O("cars").ContainsKey(id) || Bad(p.I("light"), "LIGHTS") || Bad(p.I("glow"), "GLOWS") || Bad(p.I("cloth"), "CLOTHS")) return Err("bad_request");
            var st = Voitures.StyleOf(s.Garage, id);
            bool here = s.CarId == id;
            foreach (var k in new[] { "light", "glow", "cloth" })
            {
                st[k] = p.I(k);
                if (here) s.Car[k] = p.I(k);
            }
            s.Garage.O("styles")[id] = st;
            Touch(s);
            if (here) TellCar(s);
            return Ok();
        }

        static bool Bad(int i, string table) => i < 0 || i >= Voitures.Count(table);

        void TellCar(Seance s)
        {
            if (s.Car.B("out")) ShowCar(s);
            TellOwner(s);
        }

        Obj Damage(Obj c) => new Obj { ["hurt"] = Obj.Clone(c.L("hurt")), ["lost"] = c.I("lost") };

        /// Choc annoncé par le conducteur. La force est bornée par la vitesse que l'autorité a vue dans la dernière seconde.
        Obj CarHit(Seance s, Obj p)
        {
            if (s.State != "drive") return Err("no_car");
            var c = s.Car;
            int zone = p.I("zone");
            if (zone < 0 || zone > 3 || !Voitures.Dents(s.CarId)) return Err("bad_request");
            double most = Math.Min(Math.Max(s.CarFast, Math.Abs(c.F("v"))) / 13, 1), force = Math.Max(0, Math.Min(p.F("force"), most));
            if (force < 0.04) return Ok(Damage(c));
            double hurt = Math.Min(Obj.Num(c.L("hurt")[zone]) + force * 0.6, 1);
            c.L("hurt")[zone] = hurt;
            int was = c.I("lost");
            if (hurt >= Voitures.Break(zone)) c["lost"] = was | 1 << zone;
            if (!c.B("test"))
            {
                var st = Voitures.StyleOf(s.Garage, s.CarId);
                foreach (var e in Damage(c)) st[e.Key] = e.Value;
                s.Garage.O("styles")[s.CarId] = st;
                Touch(s);
            }
            Cast(s.Room, "crash", Damage(c).With("id", s.Pid).With("zone", zone).With("force", force).With("fell", c.I("lost") & ~was), s.Pid);
            return Ok(Damage(c));
        }

        /// Réparation gratuite, au garage ou devant.
        Obj CarRepair(Seance s, Obj p)
        {
            var id = p.S("car");
            bool here = s.CarId == id;
            if (!s.Garage.O("cars").ContainsKey(id) && !here || id == "") return Err("bad_request");
            if (here && s.Car.B("out"))
            {
                var spot = Voitures.Spot("GARAGE_SPOT");
                if ((Voitures.At(s.Car) - new Vector2((float)spot[0], (float)spot[1])).magnitude > Voitures.Workshop + Voitures.Half(id).y) return Err("repair_far");
            }
            var st = s.Garage.O("styles").O(id);
            if (st != null && !(here && s.Car.B("test")))
            {
                st["hurt"] = Voitures.NoHurt();
                st["lost"] = 0;
                Touch(s);
            }
            if (here)
            {
                s.Car["hurt"] = Voitures.NoHurt();
                s.Car["lost"] = 0;
                TellCar(s);
            }
            return Ok();
        }

        // --- Bus ---------------------------------------------------------------------

        IEnumerable<Seance> Riders(Seance s) => Voitures.Kind(s.CarId) != "bus" ? Enumerable.Empty<Seance>() : Room(s.Room).Members.Select(m => Sessions[m]).Where(m => m.Bus == s.Pid);

        Obj BusDoor(Seance s, Obj p)
        {
            if (s.State != "drive" || Voitures.Kind(s.CarId) != "bus") return Err("no_car");
            if (p.B("open") && Math.Abs(s.Car.F("v")) > 0.6) return Err("bus_moving");
            s.Car["door"] = p.B("open");
            ShowCar(s);
            return Ok();
        }

        Obj BusBoard(Seance s, Obj p)
        {
            var id = p.S("id");
            if (Catalogue.Base(s.Room) != "city" || !Sessions.TryGetValue(id, out var owner) || owner.Room != s.Room || id != s.Pid && Blocked(s.Pid, id)) return Err("no_car");
            var bus = owner.Car;
            if (Voitures.Kind(owner.CarId) != "bus" || !bus.B("out")) return Err("no_car");
            if (!bus.B("door")) return Err("door_shut");
            if ((Voitures.Door(bus) - TileOf(s) - new Vector2(0.5f, 0.5f)).magnitude > 2.6f) return Err("too_far");
            // Deux places fauteuil, puis dix sièges.
            var used = Riders(owner).Select(r => r.Place).ToList();
            int first = s.Look.S("chair") != "" ? 0 : 2, last = first == 0 ? 2 : BusPlaces;
            for (int i = first; i < last; i++)
            {
                if (used.Contains(i)) continue;
                EndHelp(s);
                s.Bus = id;
                s.Place = i;
                s.Path.Clear();
                s.Tile = Vector2Int.FloorToInt(Voitures.At(bus));
                s.State = "bus";
                Cast(s.Room, "state", Pose(s));
                ShowCar(owner, false);
                return Ok();
            }
            return Err("bus_full");
        }

        /// À l'arrêt, on descend toujours, même si le conducteur a laissé la porte fermée.
        Obj BusLeave(Seance s, Obj p)
        {
            if (s.State != "bus") return Err("no_car");
            if (Math.Abs(Sessions[s.Bus].Car.F("v")) > 0.6) return Err("bus_moving");
            Alight(s);
            return Ok();
        }

        void Alight(Seance s)
        {
            var owner = Sessions[s.Bus];
            var room = Room(s.Room);
            var spot = Voitures.Beside(room.Grid, owner.Car, room.Spawn, Taken(s, "sit", "drive", "bus"));
            s.Bus = "";
            s.Place = -1;
            s.State = "";
            s.Path.Clear();
            s.Tile = spot ?? SpareTile(s, room.Spawn);
            Cast(s.Room, "state", Pose(s).With("jump", true));
            ShowCar(owner, false);
        }

        // --- Mini-jeux ---------------------------------------------------------------

        Obj GameStart(Seance s, Obj p)
        {
            if (!Catalogue.Games.ContainsKey(p.S("game"))) return Err("bad_request");
            var bytes = new byte[12];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(bytes);
            s.Game = p.S("game");
            s.GameT0 = Now();
            s.Token = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            return Ok(new Obj { ["token"] = s.Token });
        }

        /// Partie de fusion : les coups sont rejoués ici. Atteindre 2048 rapporte des YAMS, une fois par partie : c'est la seule exception des mini-jeux.
        Obj FusionFinish(Seance s, Obj p)
        {
            if (s.Game != "fusion" || s.Token != p.S("token")) return Err("bad_request");
            var def = Catalogue.Games.O(s.Game);
            var moves = p.S("moves");
            double elapsed = Now() - s.GameT0;
            s.Game = "";
            var f = Fusion.Replay(s.Token, moves);
            if (f == null || moves.Length > elapsed * def.F("rate") + 5) return Err("bad_score");
            if (f.Score > 0) Step(s, "game", 1);
            int gain = f.Won ? def.I("win") : 0;
            if (gain > 0)
            {
                Profil.Pay(s.Profile, gain, def.S("name"), Now());
                Touch(s);
            }
            return Ok(new Obj { ["gain"] = gain, ["cur"] = "", ["score"] = f.Score });
        }

        /// Les autres mini-jeux ne rapportent que des IAMS. Le score vient du client : il est borné par le temps réellement écoulé, un plafond par partie et un plafond par jour.
        Obj GameFinish(Seance s, Obj p)
        {
            if (s.Game == "" || s.Game == "fusion" || s.Token != p.S("token")) return Err("bad_request");
            var def = Catalogue.Games.O(s.Game);
            double elapsed = Now() - s.GameT0;
            int score = p.I("score");
            bool harvest = s.Game == "harvest";
            s.Game = "";
            if (score < 0 || elapsed < def.F("min_time") || score > def.F("max_score") || score > elapsed * def.F("rate")) return Err("bad_score");
            if (score > 0) Step(s, "game", 1);
            if (harvest && score > 0) Step(s, "harvest", score);
            int gain = (int)(score * def.F("coin")) * (_event.S("id") == "double" ? 2 : 1);
            gain = Math.Max(0, Math.Min(gain, Catalogue.GamesCap - s.Profile.I("iams_today")));
            if (gain > 0)
            {
                s.Profile["iams_today"] = s.Profile.I("iams_today") + gain;
                Profil.Pay(s.Profile, gain, def.S("name"), Now(), "iams");
                Touch(s);
            }
            return Ok(new Obj { ["gain"] = gain, ["cur"] = "iams", ["left"] = Math.Max(0, Catalogue.GamesCap - s.Profile.I("iams_today")) });
        }

        void EventGain(Seance s, int gain, string why)
        {
            s.Profile["event_today"] = s.Profile.I("event_today") + gain;
            Profil.Pay(s.Profile, gain, why, Now());
            Touch(s);
        }

        // --- Horloge -----------------------------------------------------------------

        public void Tick(double delta)
        {
            var current = Catalogue.EventAt(Now());
            if (current.S("id") != _event.S("id"))
            {
                _event = current;
                foreach (var r in Rooms.Values) r.Pickups.Clear();
                foreach (var pid in Sessions.Keys.ToList()) Emit(pid, "event", new Obj { ["event"] = _event.Copy() });
            }
            if ((_tPickup += delta) >= 6)
            {
                _tPickup = 0;
                if (_event.S("id") == "gold") SpawnPickups();
            }
            if ((_tDance += delta) >= 10)
            {
                _tDance = 0;
                if (_event.S("id") == "dance") RewardDancers();
                foreach (var s in Sessions.Values.Where(x => !x.Bot && x.Name != "").ToList())
                {
                    VipCheck(s);
                    Walked(s);
                    Danced(s, 10);
                }
            }
            if ((_tSave += delta) >= 5)
            {
                _tSave = 0;
                SaveAll();
            }
        }

        void SpawnPickups()
        {
            foreach (var e in Rooms.ToList())
            {
                if (!(Catalogue.Rooms.O(e.Key)?.B("outdoor") ?? false) || e.Value.Members.Count == 0 || e.Value.Pickups.Count >= 5) continue;
                var t = RandomFreeTile(e.Key);
                e.Value.Pickups[++_pickupUid] = t;
                Cast(e.Key, "pickup", new Obj { ["uid"] = _pickupUid, ["x"] = t.x, ["y"] = t.y });
            }
        }

        void RewardDancers()
        {
            var d = Catalogue.Rooms.O("cafe").L("dance") /* la même piste dans tous les mondes */.Select(v => Obj.Int(v)).ToArray();
            var stage = new RectInt(d[0], d[1], d[2], d[3]);
            foreach (var s in Sessions.Values.ToList())
            {
                if (Catalogue.Base(s.Room) != "cafe" || s.Bot || s.State != "dance" || !stage.Contains(s.Tile)) continue;
                Profil.RollDay(s.Profile, Now());
                int gain = Math.Min(3, Catalogue.EventCap - s.Profile.I("event_today"));
                if (gain <= 0) continue;
                EventGain(s, gain, "Soirée dansante");
                Emit(s.Pid, "gain", new Obj { ["gain"] = gain });
            }
        }

        public Vector2Int RandomFreeTile(string id)
        {
            var room = Room(id);
            for (int i = 0; i < 60; i++)
            {
                var t = new Vector2Int(_rng.Next(room.Grid.Size.x), _rng.Next(room.Grid.Size.y));
                if (Catalogue.Base(id) == "city" && "rl".IndexOf(Catalogue.CityKind(t.x, t.y)) >= 0) continue;
                // La case doit aussi être atteignable depuis l'entrée.
                if (room.Grid.Free(t) && room.Grid.Path(room.Spawn, t).Count > 0) return t;
            }
            return room.Spawn;
        }

        // --- Vues envoyées aux clients -----------------------------------------------

        /// Vue privée : seulement pour le propriétaire.
        Obj PrivateView(Seance s)
        {
            var p = s.Profile.Copy();
            p.Remove("strikes");
            p.Remove("books");
            p["role"] = RoleOf(s);
            return p;
        }

        /// Vue publique : jamais de solde, de liste de blocage ni de réglage.
        public Obj PublicView(Seance s)
        {
            var v = Pose(s);
            v["name"] = s.Name;
            v["look"] = s.Look;
            v["bot"] = s.Bot;
            foreach (var e in VipView(s)) v[e.Key] = e.Value;
            v["pet"] = Pet(s);
            v["aide"] = s.Aide?.View;
            v["speed"] = (double)s.Speed;
            v["path"] = new List<object>();
            if (s.Path.Count > 0)
            {
                var t = TileOf(s);
                v["x"] = t.x;
                v["y"] = t.y;
                if (t != s.Path[s.Path.Count - 1]) v["path"] = Tiles(s.Path.Skip(Math.Max(s.Path.IndexOf(t), 0)));
            }
            return v;
        }

        public Obj Snapshot(Seance s)
        {
            var room = Room(s.Room);
            var seen = room.Members.Where(m => m == s.Pid || !Blocked(m, s.Pid)).Select(m => Sessions[m]).ToList();
            var o = new Obj
            {
                ["id"] = s.Room, ["items"] = room.Items,
                ["players"] = seen.Select(m => (object)PublicView(m)).ToList(),
                ["cars"] = seen.Where(m => m.Car != null && (m == s || m.Car.B("out"))).Select(m => (object)CarView(m)).ToList(),
                ["pickups"] = room.Pickups.Select(e => (object)new Obj { ["uid"] = e.Key, ["x"] = e.Value.x, ["y"] = e.Value.y }).ToList(),
            };
            if (s.Room.StartsWith("home:"))
            {
                var (owner, n) = Modules.ReadPlace(s.Room);
                var home = Modules.LotOf(Sessions[owner].Profile, n);
                o["owner"] = owner;
                o["name"] = home.S("name") != "" ? home.S("name") : "Chez " + Sessions[owner].Name;
                o["home"] = Maison.View(home);
            }
            return o.Copy();
        }

        static Obj Pose(Seance s) => new Obj { ["id"] = s.Pid, ["x"] = s.Tile.x, ["y"] = s.Tile.y, ["dir"] = s.Dir, ["state"] = s.State, ["dance"] = s.Dance };
        static List<object> Tiles(IEnumerable<Vector2Int> path) => path.Select(t => (object)new List<object> { t.x, t.y }).ToList();

        // --- Outils internes ---------------------------------------------------------

        public Salle Room(string id)
        {
            if (Rooms.TryGetValue(id, out var room)) return room;
            room = new Salle();
            if (id.StartsWith("home:"))
            {
                var (owner, n) = Modules.ReadPlace(id);
                Rebuild(room, Modules.LotOf(Sessions[owner].Profile, n));
            }
            else
            {
                var def = Catalogue.Rooms.O(id);
                room.Spawn = Catalogue.V2(def.L("spawn"));
                foreach (List<object> o in def.L("objects")) room.Items.Add(Maison.Item(room.Items.Count + 1, (string)o[0], Obj.Int(o[1]), Obj.Int(o[2]), Obj.Int(o[3])));
                room.Grid = Grille.Build(Catalogue.V2(def.L("size")), room.Items, Catalogue.Base(id) == "city");
            }
            return Rooms[id] = room;
        }

        void Enter(Seance s, string id)
        {
            Leave(s);
            var room = Room(id);
            s.Room = id;
            s.PetOn = Pet(s);
            s.Path.Clear();
            s.Tile = SpareTile(s, room.Spawn);
            s.Dir = 2;
            s.State = "";
            room.Members.Add(s.Pid);
            if (Catalogue.Base(id) == "city" && !s.Bot) GarageCar(s);
            Cast(id, "joined", PublicView(s), s.Pid, true);
        }

        void Leave(Seance s)
        {
            if (s.Room == "") return;
            EndHelp(s);
            Walked(s);
            if (s.State == "bus") Alight(s);
            DropCar(s);
            if (s.State == "drive") s.State = "";
            Cast(s.Room, "left", new Obj { ["id"] = s.Pid }, s.Pid, true);
            Rooms[s.Room].Members.Remove(s.Pid);
            s.Room = "";
        }

        /// Emmène un habitant automatique dans un autre lieu.
        public void Move(string pid, string room) { if (Sessions[pid].Bot && Sessions[pid].Room != room) Enter(Sessions[pid], room); }

        /// Ferme une maison dont l'hôte part et renvoie les visiteurs sur la place.
        void DropRoom(string id)
        {
            if (!Rooms.TryGetValue(id, out var room)) return;
            foreach (var pid in room.Members.ToList())
            {
                Enter(Sessions[pid], Square(Sessions[pid]));
                Emit(pid, "room", new Obj { ["room"] = Snapshot(Sessions[pid]) });
            }
            Rooms.Remove(id);
        }

        bool Near(Seance s, RectInt r)
        {
            var t = TileOf(s);
            return (t - new Vector2Int(Mathf.Clamp(t.x, r.xMin, r.xMax - 1), Mathf.Clamp(t.y, r.yMin, r.yMax - 1))).magnitude <= Reach;
        }

        /// Diffuse à la salle, en sautant les paires bloquées. Chacun reçoit sa propre copie.
        void Cast(string room, string ev, Obj data, string source = "", bool skipSource = false)
        {
            foreach (var pid in Rooms[room].Members.ToList())
                if (source == "" || pid == source ? !(skipSource && pid == source) : !Blocked(pid, source))
                    if (!Sessions[pid].Bot) Emit(pid, ev, data.Copy());
        }

        void Touch(Seance s)
        {
            s.Dirty = true;
            if (!s.Bot) Emit(s.Pid, "profile", PrivateView(s));
        }

        void Save(Seance s)
        {
            if (s.Dirty && !s.Bot && Store.Save(s.Pid, s.Profile)) s.Dirty = false;
        }

        static Obj Ok(Obj data = null) => new Obj { ["ok"] = true, ["error"] = "", ["data"] = data ?? new Obj() };
        static Obj Err(string code) => new Obj { ["ok"] = false, ["error"] = code, ["data"] = new Obj() };
    }
}
