using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Yam
{
    /// Données et calculs communs des modules : YVIP, calendriers, roue, missions, terrains et lieux. Mêmes règles que modules.js.
    public static class Modules
    {
        public const int Day = 86400, Keep = 400, Favs = 40, Recent = 20, ListMax = 40, PlacesMax = 500;
        static Obj _m;
        public static Obj M => _m ??= Catalogue.Read("modules");
        public static Obj Yvip => M.O("YVIP");
        public static Obj Calendar => M.O("CALENDAR");
        public static Obj Wheel => M.O("WHEEL");
        public static Obj Missions => M.O("MISSIONS");
        public static Obj Lands => M.O("LANDS");
        public static Obj Contest => M.O("CONTEST");

        public static int Today(double now) => (int)(now / Day);
        /// Semaine commençant le lundi.
        public static int Week(double now) => (Today(now) + 3) / 7;
        /// Zéro pour dimanche.
        public static int WeekDay(double now) => (Today(now) + 4) % 7;
        public static bool VipOn(Obj p, double now) => p.O("vip") is Obj v && v.F("until") > now;
        public static int VipDays(Obj p, double now) => VipOn(p, now) ? (int)Math.Ceiling((p.O("vip").F("until") - now) / Day) : 0;
        public static Obj Listed(List<object> l, string id) => l.Cast<Obj>().FirstOrDefault(x => x.S("id") == id);
        public static Obj Vip(string list, string id) => Listed(Yvip.L(list), id);
        public static bool VipItem(string id) => Catalogue.Article(id)?.B("vip") ?? false;

        // --- Calendriers ---

        public class Cal { public string Key, Id; public int Start, Days; public Obj Season => Listed(Calendar.L("seasons"), Id); }

        static int DayOf(string date) => (int)(DateTime.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal) - DateTime.UnixEpoch).TotalDays;

        /// Calendriers ouverts : le mois en cours et les saisons.
        public static List<Cal> Calendars(double now)
        {
            int t = Today(now);
            var d = DateTime.UnixEpoch.AddDays(t);
            var first = new DateTime(d.Year, d.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var l = new List<Cal> { new Cal { Key = $"mois-{d.Year}-{d.Month:00}", Id = "mois", Start = (int)(first - DateTime.UnixEpoch).TotalDays, Days = DateTime.DaysInMonth(d.Year, d.Month) } };
            foreach (Obj s in Calendar.L("seasons"))
                foreach (string date in s.L("dates"))
                {
                    int start = DayOf(date);
                    if (t >= start && t < start + s.I("days")) l.Add(new Cal { Key = s.S("id") + "-" + date, Id = s.S("id"), Start = start, Days = s.I("days") });
                }
            return l;
        }

        /// Prochaine ouverture d'une saison, en jours depuis 1970, ou -1.
        public static int NextStart(Obj season, double now) => season.L("dates").Cast<string>().Select(DayOf).Where(x => x > Today(now)).DefaultIfEmpty(-1).Min();

        /// Cadeau d'une case. La dernière case d'une saison porte son objet.
        public static Obj BoxGift(Cal c, string path, int box, bool vip)
        {
            if (c.Season is Obj s && box == c.Days - 1) return s.O(vip ? "vip" : "gift");
            var l = vip ? Calendar.L("vip") : Listed(Calendar.L("paths"), path).L("gifts");
            return (Obj)l[box % l.Count];
        }

        // --- Maisons et terrains ---

        public static Obj LotOf(Obj p, int n) => n == 0 ? p.O("home") : p.L("lots").Cast<Obj>().FirstOrDefault(x => x.I("id") == n);
        public static string PlaceId(string pid, int n) => "home:" + pid + (n > 0 ? ":" + n : "");
        static readonly Regex PlaceForm = new Regex("^home:([a-z0-9_]{1,40})(?::([1-9][0-9]{0,3}))?\\z");

        /// "home:compte" ou "home:compte:numéro". Compte vide si ce n'est pas une maison.
        public static (string owner, int n) ReadPlace(string id)
        {
            var m = PlaceForm.Match(id ?? "");
            return m.Success ? (m.Groups[1].Value, m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0) : ("", 0);
        }

        public static int MaxSize(Obj p, Obj h) => h == p.O("home") ? (p.B("bigger") ? Lands.O("extension").I("max") : Catalogue.HomeSize) : Lands.O(h.S("land")).I("max");
        public static bool Outdoor(Obj h) => Lands.O(h.S("land"))?.B("outdoor") ?? false;

        // --- Profil ---

        public static void Fresh(Obj p)
        {
            p["vip"] = new Obj { ["until"] = 0, ["days"] = 0, ["theme"] = "", ["bubble"] = "", ["card"] = "" };
            p["bigger"] = false;
            foreach (var k in new[] { "lots", "spins", "favs", "recent" }) p[k] = new List<object>();
            p["calendars"] = new Obj();
            p["missions"] = new Obj { ["active"] = new List<object>(), ["done"] = new Obj(), ["total"] = 0 };
            p["contest"] = new Obj { ["week"] = 0, ["votes"] = new List<object>(), ["entry"] = 0 };
        }

        static List<object> All(Obj o, string k) => o.L(k) ?? new List<object>();
        static List<object> Days(List<object> l) { var d = (l ?? new List<object>()).Where(Obj.IsNum).Select(x => Obj.Int(x)).Distinct().ToList(); return d.Skip(Math.Max(0, d.Count - Keep)).Cast<object>().ToList(); }

        /// Reconstruit la partie du profil propre aux modules, à partir d'un fichier peut-être ancien ou abîmé.
        public static void Clean(Obj p, Obj raw)
        {
            var v = raw.O("vip") ?? new Obj();
            string Known(string list, string k) => Vip(list, v.S(k)) != null ? v.S(k) : "";
            p["vip"] = new Obj { ["until"] = Math.Max(0, v.I("until")), ["days"] = Math.Max(0, v.I("days")), ["theme"] = Known("themes", "theme"), ["bubble"] = Known("bubbles", "bubble"), ["card"] = Known("cards", "card") };
            p["bigger"] = raw.B("bigger");
            p["home"] = Maison.Clean(raw.O("home") ?? new Obj(), p.B("bigger") ? Lands.O("extension").I("max") : Catalogue.HomeSize, Catalogue.HomeSize, Catalogue.HomeSize);
            foreach (var l in All(raw, "lots").OfType<Obj>())
            {
                int id = l.I("id");
                if (l.S("land") == "extension" || !(Lands.O(l.S("land")) is Obj land) || id < 1 || id > 9999 || LotOf(p, id) != null || p.L("lots").Count >= M.I("LOTS_MAX")) continue;
                p.L("lots").Add(Maison.Clean(l, land.I("max"), Obj.Int(land.L("start")[0]), Obj.Int(land.L("start")[1])).With("id", id).With("land", l.S("land")));
            }
            p["spins"] = Days(raw.L("spins"));
            var cals = (raw.O("calendars") ?? new Obj()).Where(e => e.Value is Obj).ToList();
            foreach (var e in cals.Skip(Math.Max(0, cals.Count - 24)))
            {
                var c = (Obj)e.Value;
                p.O("calendars")[e.Key] = new Obj { ["path"] = Listed(Calendar.L("paths"), c.S("path")) != null ? c.S("path") : FirstPath, ["open"] = Days(c.L("open")), ["vip"] = Days(c.L("vip")) };
            }
            var m = raw.O("missions") ?? new Obj();
            var act = p.O("missions").L("active");
            foreach (var a in All(m, "active").OfType<Obj>())
                if (Missions.O(a.S("id")) is Obj def && !act.Cast<Obj>().Any(x => x.S("id") == a.S("id")) && act.Count < M.I("MISSIONS_AT_ONCE"))
                    act.Add(new Obj { ["id"] = a.S("id"), ["t0"] = Math.Max(0, a.I("t0")), ["n"] = Mathf.Clamp(a.I("n"), 0, def.I("need")), ["seen"] = All(a, "seen").Where(x => x is string).Take(80).ToList() });
            foreach (var e in m.O("done") ?? new Obj()) if (Missions.ContainsKey(e.Key) && Obj.IsNum(e.Value)) p.O("missions").O("done")[e.Key] = Obj.Int(e.Value);
            p.O("missions")["total"] = Math.Max(0, m.I("total"));
            p["favs"] = All(raw, "favs").Where(x => x is string t && t.Length <= 60).Distinct().Take(Favs).ToList();
            p["recent"] = All(raw, "recent").OfType<Obj>().Where(r => r.S("id") != "").Take(Recent).Select(r => (object)new Obj { ["id"] = r.S("id"), ["name"] = r.S("name"), ["t"] = r.I("t") }).ToList();
            var k = raw.O("contest") ?? new Obj();
            p["contest"] = new Obj { ["week"] = k.I("week"), ["votes"] = All(k, "votes").Where(x => x is string).Take(Contest.I("votes")).ToList(), ["entry"] = k.I("entry") };
        }

        public static string FirstPath => ((Obj)Calendar.L("paths")[0]).S("id");
    }

    public partial class Monde
    {
        /// Fiches publiques des maisons et des terrains.
        public readonly SortedDictionary<string, Obj> Places = new SortedDictionary<string, Obj>(StringComparer.Ordinal);
        /// Tirage entre 0 et 1, remplacé pendant les essais.
        public Func<double> Draw = () => { var b = new byte[4]; using (var r = System.Security.Cryptography.RandomNumberGenerator.Create()) r.GetBytes(b); return BitConverter.ToUInt32(b, 0) / 4294967296.0; };

        void ModuleActs()
        {
            Act("vip_buy", "days:i price:i order:s", VipBuy);
            Act("vip_style", "theme:s bubble:s card:s", VipStyle);
            Act("calendar_path", "cal:s path:s", CalendarPath);
            Act("calendar_open", "cal:s box:i vip:b", CalendarOpen);
            Act("wheel_spin", "", WheelSpin);
            Act("mission_start", "id:s", MissionStart);
            Act("mission_drop", "id:s", MissionDrop);
            Act("mission_claim", "id:s", MissionClaim);
            Act("mission_photo", "", (s, p) => { if (Hosts(s.Room)) Step(s, "photo", 1); return Ok(); });
            Act("land_buy", "land:s cur:s price:i order:s", LandBuy);
            Act("home_size", "w:i h:i", HomeSizeTo);
            Act("home_name", "name:s kind:s", HomeName);
            Act("explorer", "tab:s text:s kind:s", Explorer);
            Act("place_view", "id:s", PlaceLook);
            Act("place_fav", "id:s on:b", PlaceFav);
            Act("contest_enter", "", ContestEnter);
            Act("contest_vote", "id:s", ContestVote);
        }

        static bool OrderOk(string o) => Regex.IsMatch(o, "^[a-f0-9]{32}\\z");
        bool VipOn(Seance s) => Modules.VipOn(s.Profile, Now());
        Obj Done(Seance s, Obj data = null) { Touch(s); Save(s); return Ok(data); }

        /// Donne une récompense. Un vêtement déjà possédé devient des YAMS. Rend ce qui a vraiment été donné.
        Obj Give(Seance s, Obj gift, string why, int times = 1)
        {
            var p = s.Profile;
            int coins = gift.I("coins") * times, iams = gift.I("iams") * times, vip = gift.I("vip");
            string item = gift.S("item"), got = "";
            if (item != "")
            {
                var kind = Catalogue.Kind(item);
                if (kind != "furniture" && Profil.Count(p, item) > 0) coins += gift.I("else", 10);
                else
                {
                    got = item;
                    if (kind == "furniture") p.O("furniture")[item] = Math.Min(999, Profil.Count(p, item) + 1);
                    else p.L(kind == "wear" ? "wear" : "moves").Add(item);
                }
            }
            if (vip > 0) VipAdd(s, vip);
            if (coins > 0) Profil.Pay(p, coins, why, Now());
            if (iams > 0) Profil.Pay(p, iams, why, Now(), "iams");
            return new Obj { ["coins"] = coins, ["iams"] = iams, ["item"] = got, ["vip"] = vip };
        }

        // --- YVIP --------------------------------------------------------------------------

        void VipAdd(Seance s, int days)
        {
            var v = s.Profile.O("vip");
            bool was = VipOn(s);
            v["until"] = (int)Math.Min((int)Math.Max(v.F("until"), Now()) + (double)days * Modules.Day, (int)Now() + (Modules.Yvip.I("max_days") + 1.0) * Modules.Day);
            v["days"] = v.I("days") + days;
            s.VipShown = true;
            if (!was && s.Room != "") Cast(s.Room, "vip", VipView(s), s.Pid);
        }

        /// Rôle calculé ici, jamais lu dans une demande ni dans un profil. Hors ligne, personne n'est ADMIN : la sauvegarde d'un appareil se modifie trop facilement.
        string RoleOf(Seance s) => VipOn(s) ? "yvip" : "normal";

        Obj VipView(Seance s) => new Obj { ["id"] = s.Pid, ["vip"] = VipOn(s), ["role"] = RoleOf(s), ["bubble"] = VipOn(s) ? s.Profile.O("vip").S("bubble") : "" };

        Obj VipBuy(Seance s, Obj p)
        {
            var order = p.S("order");
            if (!OrderOk(order)) return Err("bad_request");
            int days = p.I("days");
            var id = "yvip_" + days;
            if (Profil.Receipt(s.Profile, order) is Obj was) return was.S("item") == id ? Ok(new Obj { ["again"] = true }) : Err("bad_request");
            var plan = Modules.Yvip.L("plans").Cast<Obj>().FirstOrDefault(x => x.I("days") == days);
            if (plan == null) return Err("bad_request");
            if (p.I("price") != plan.I("price")) return Err("price_changed");
            if (Math.Max(s.Profile.O("vip").F("until") - Now(), 0) + (double)days * Modules.Day > (double)Modules.Yvip.I("max_days") * Modules.Day) return Err("vip_full");
            if (!Profil.Pay(s.Profile, -plan.I("price"), $"YVIP, {days} jour{(days > 1 ? "s" : "")}", Now())) return Err("too_poor");
            VipAdd(s, days);
            Profil.Sign(s.Profile, order, id, "", plan.I("price"), Now());
            return Done(s);
        }

        /// Thème d'interface, bulle et carte de profil : réservés aux membres actifs. Les retirer est toujours permis.
        Obj VipStyle(Seance s, Obj p)
        {
            string theme = p.S("theme"), bubble = p.S("bubble"), card = p.S("card");
            if (theme != "" && Modules.Vip("themes", theme) == null || bubble != "" && Modules.Vip("bubbles", bubble) == null || card != "" && Modules.Vip("cards", card) == null) return Err("bad_request");
            if (theme + bubble + card != "" && !VipOn(s)) return Err("vip_only");
            foreach (var k in new[] { "theme", "bubble", "card" }) s.Profile.O("vip")[k] = p.S(k);
            Touch(s);
            if (s.Room != "") Cast(s.Room, "vip", VipView(s), s.Pid);
            return Ok();
        }

        /// À l'expiration : retour au thème standard, et le badge disparaît.
        void VipCheck(Seance s)
        {
            bool on = VipOn(s);
            var v = s.Profile.O("vip");
            if (!on && v.S("theme") + v.S("bubble") + v.S("card") != "")
            {
                v["theme"] = v["bubble"] = v["card"] = "";
                Touch(s);
            }
            if (s.VipShown == on) return;
            bool first = s.VipShown == null;
            s.VipShown = on;
            if (!first && s.Room != "") Cast(s.Room, "vip", VipView(s), s.Pid);
        }

        // --- Calendriers -------------------------------------------------------------------

        (Modules.Cal cal, Obj book) Book(Seance s, string key)
        {
            var cal = Modules.Calendars(Now()).FirstOrDefault(c => c.Key == key);
            return cal == null ? (null, null) : (cal, s.Profile.O("calendars").O(key) ?? new Obj { ["path"] = Modules.FirstPath, ["open"] = new List<object>(), ["vip"] = new List<object>() });
        }

        void KeepBook(Seance s, string key, Obj b)
        {
            var was = s.Profile.O("calendars");
            was.Remove(key);
            var all = new Obj();
            foreach (var e in was.Skip(Math.Max(0, was.Count - 23))) all[e.Key] = e.Value;
            all[key] = b;
            s.Profile["calendars"] = all;
        }

        Obj CalendarPath(Seance s, Obj p)
        {
            var (cal, b) = Book(s, p.S("cal"));
            if (cal == null) return Err("calendar_over");
            if (Modules.Listed(Modules.Calendar.L("paths"), p.S("path")) == null) return Err("bad_request");
            if (b.L("open").Count > 0) return Err("path_locked");
            b["path"] = p.S("path");
            KeepBook(s, cal.Key, b);
            Touch(s);
            return Ok();
        }

        Obj CalendarOpen(Seance s, Obj p)
        {
            var (cal, b) = Book(s, p.S("cal"));
            int box = p.I("box");
            bool vip = p.B("vip");
            if (cal == null) return Err("calendar_over");
            if (box < 0 || box >= cal.Days) return Err("bad_request");
            if (cal.Start + box > Modules.Today(Now())) return Err("not_yet");
            if (vip && !VipOn(s)) return Err("vip_only");
            var l = b.L(vip ? "vip" : "open");
            if (l.Any(x => Obj.Int(x) == box)) return Err("already_open");
            l.Add(box);
            KeepBook(s, cal.Key, b);
            var got = Give(s, Modules.BoxGift(cal, b.S("path"), box, vip), "YAM Calendar");
            return Done(s, new Obj { ["got"] = got });
        }

        // --- Roue : un tour par jour, gratuit, sans mise. Rien ne permet d'en acheter un autre. ---

        Obj WheelSpin(Seance s, Obj p)
        {
            int t = Modules.Today(Now());
            var spins = s.Profile.L("spins");
            if (spins.Any(d => Obj.Int(d) == t)) return Err("wheel_done");
            spins.Add(t);
            if (spins.Count > Modules.Keep) spins.RemoveAt(0);
            var prizes = Modules.Wheel.L("prizes").Cast<Obj>().ToList();
            double r = Draw() * prizes.Sum(x => x.I("weight"));
            int i = 0;
            while (i < prizes.Count - 1 && (r -= prizes[i].I("weight")) >= 0) i++;
            var extra = Modules.Wheel.O("bonus");
            bool bonus = extra.L("days").Any(d => Obj.Int(d) == Modules.WeekDay(Now()));
            var got = Give(s, prizes[i], Modules.Wheel.S("name"), bonus ? extra.I("times") : 1);
            return Done(s, new Obj { ["prize"] = i, ["bonus"] = bonus, ["got"] = got });
        }

        // --- Missions ----------------------------------------------------------------------

        static List<object> Active(Seance s) => s.Profile.O("missions").L("active");
        static Obj Mission(Seance s, string id) => Active(s).Cast<Obj>().FirstOrDefault(a => a.S("id") == id);
        bool DoneToday(Seance s, string id) => s.Profile.O("missions").O("done").I(id, -1) == Modules.Today(Now());
        bool Hosts(string room) => Modules.M.O("EVENT_ROOMS").L(_event.S("id"))?.Contains(Catalogue.Base(room)) ?? false;

        Obj MissionStart(Seance s, Obj p)
        {
            var id = p.S("id");
            if (!(Modules.Missions.O(id) is Obj def)) return Err("bad_request");
            if (def.B("vip") && !VipOn(s)) return Err("vip_only");
            if (Mission(s, id) != null) return Err("bad_request");
            if (DoneToday(s, id)) return Err("mission_done");
            if (Active(s).Count >= Modules.M.I("MISSIONS_AT_ONCE")) return Err("mission_busy");
            Walked(s);
            Active(s).Add(new Obj { ["id"] = id, ["t0"] = (int)Now(), ["n"] = 0, ["seen"] = new List<object>() });
            Step(s, "visit", 1, s.Room);
            PetShown(s);
            return Done(s);
        }

        Obj MissionDrop(Seance s, Obj p)
        {
            if (!(Mission(s, p.S("id")) is Obj a)) return Err("bad_request");
            Active(s).Remove(a);
            PetShown(s);
            return Done(s);
        }

        Obj MissionClaim(Seance s, Obj p)
        {
            Walked(s);
            var id = p.S("id");
            if (!(Mission(s, id) is Obj a)) return Err("bad_request");
            var def = Modules.Missions.O(id);
            if (a.I("n") < def.I("need") || Now() < a.F("t0") + def.I("time")) return Err("mission_wait");
            if (DoneToday(s, id)) return Err("mission_done"); // une récompense par jour, même commencée la veille
            Active(s).Remove(a);
            var m = s.Profile.O("missions");
            m.O("done")[id] = Modules.Today(Now());
            m["total"] = m.I("total") + 1;
            PetShown(s);
            var got = Give(s, def, "Mission : " + def.S("name"));
            return Done(s, new Obj { ["got"] = got });
        }

        /// Avance les missions en cours de ce genre. `once` ne compte qu'une fois la même chose.
        void Step(Seance s, string what, int n, string once = "")
        {
            if (s.Bot) return;
            bool moved = false;
            foreach (Obj a in Active(s))
            {
                var def = Modules.Missions.O(a.S("id"));
                var key = def.L("rooms") != null ? Catalogue.Base(once) : once; // « au café » vaut pour le café de n'importe quel monde
                if (def.S("kind") != what || a.I("n") >= def.I("need") || def.L("rooms") is List<object> rooms && !rooms.Contains(key)) continue;
                if (key != "")
                {
                    if (a.L("seen").Contains(key)) continue;
                    a.L("seen").Add(key);
                }
                a["n"] = Math.Min(def.I("need"), a.I("n") + n);
                moved = true;
            }
            if (!moved) return;
            s.Dirty = true;
            Emit(s.Pid, "missions", new Obj { ["active"] = Obj.Clone(Active(s)) });
        }

        /// Compte les cases vraiment parcourues depuis le dernier passage.
        void Walked(Seance s)
        {
            if (s.Bot || s.Path.Count == 0) return;
            int i = Math.Max(0, s.Path.IndexOf(TileOf(s))), n = i - s.Counted;
            if (n <= 0) return;
            s.Counted = i;
            Step(s, "walk", n);
        }

        void Danced(Seance s, int seconds)
        {
            if (s.Bot || s.State != "dance") return;
            Step(s, "dance", seconds);
            var (owner, n) = Modules.ReadPlace(s.Room);
            if (owner == s.Pid && Modules.LotOf(s.Profile, n) is Obj h && h.B("open") && h.L("items").Cast<Obj>().Any(i => i.S("item") == "jukebox" || i.S("item") == "piano")) Step(s, "party", seconds);
        }

        void Dressed(Seance s, Obj was, Obj now)
        {
            if (!Active(s).Cast<Obj>().Any(a => Modules.Missions.O(a.S("id")).S("kind") == "look")) return;
            foreach (var k in Catalogue.Slots.Concat(Catalogue.ColorKeys.Keys)) if (!Obj.Same(was.TryGetValue(k, out var v) ? v : null, now[k])) Step(s, "look", 1, k);
        }

        static bool Pet(Seance s) => !s.Bot && Active(s).Cast<Obj>().Any(a => Modules.Missions.O(a.S("id")).B("pet"));

        void PetShown(Seance s)
        {
            if (s.Room == "" || s.PetOn == Pet(s)) return;
            s.PetOn = Pet(s);
            Cast(s.Room, "pet", new Obj { ["id"] = s.Pid, ["pet"] = s.PetOn }, s.Pid);
        }

        // --- Terrains ----------------------------------------------------------------------

        Obj LandBuy(Seance s, Obj p)
        {
            string land = p.S("land"), cur = p.S("cur"), order = p.S("order");
            if (cur != "" && cur != "iams" || !OrderOk(order) || !(Modules.Lands.O(land) is Obj def)) return Err("bad_request");
            if (Profil.Receipt(s.Profile, order) is Obj was) return was.S("item") == land && was.S("cur") == cur ? Ok(new Obj { ["again"] = true }) : Err("bad_request");
            int cost = def.I("price") * (cur == "iams" ? Catalogue.IamsRate : 1), id = 0;
            if (p.I("price") != cost) return Err("price_changed");
            var lots = s.Profile.L("lots");
            bool more = land == "extension";
            if (more && s.Profile.B("bigger")) return Err("already_owned");
            if (!more && lots.Count >= Modules.M.I("LOTS_MAX")) return Err("lots_full");
            if (!Profil.Pay(s.Profile, -cost, "Achat : " + def.S("name"), Now(), cur)) return Err(cur == "iams" ? "too_poor_iams" : "too_poor");
            if (more) s.Profile["bigger"] = true;
            else
            {
                id = lots.Cast<Obj>().Select(l => l.I("id")).DefaultIfEmpty(0).Max() + 1;
                bool outside = def.B("outdoor");
                var lot = Maison.Empty(Obj.Int(def.L("start")[0]), Obj.Int(def.L("start")[1])).With("id", id).With("land", land).With("name", def.S("name")).With("kind", outside ? "jardin" : "maison").With("made", (int)Now());
                if (outside) lot["floor"] = 6;
                lots.Add(lot);
            }
            Profil.Sign(s.Profile, order, land, cur, cost, Now());
            Placed(s, id);
            return Done(s, new Obj { ["id"] = Modules.PlaceId(s.Pid, id) });
        }

        /// Le lieu que l'on aménage : celui où l'on se trouve s'il est à soi, sinon la maison.
        static int Mine(Seance s) { var (owner, n) = Modules.ReadPlace(s.Room); return owner == s.Pid ? n : 0; }
        static Obj HomeOf(Seance s) => Modules.LotOf(s.Profile, Mine(s));

        Obj HomeSizeTo(Seance s, Obj p)
        {
            var home = HomeOf(s);
            int w = p.I("w"), h = p.I("h"), least = Modules.M.I("HOME_MIN"), most = Modules.MaxSize(s.Profile, home);
            if (w < least || h < least || w > most || h > most) return Err("bad_request");
            if (!Maison.Fits(home, w, h)) return Err("size_items");
            home["w"] = w;
            home["h"] = h;
            Touch(s);
            Placed(s, Mine(s));
            if (!Rooms.TryGetValue(Modules.PlaceId(s.Pid, Mine(s)), out var room)) return Ok();
            Rebuild(room, home);
            // Les murs bougent : chacun se retrouve près de la porte.
            foreach (var m in room.Members.Select(x => Sessions[x]))
            {
                m.Path.Clear();
                m.State = "";
                m.Counted = 0;
                m.Tile = SpareTile(m, room.Spawn);
            }
            foreach (var m in room.Members.Select(x => Sessions[x]).ToList()) if (!m.Bot) Emit(m.Pid, "room", new Obj { ["room"] = Snapshot(m) });
            return Ok();
        }

        static void Rebuild(Salle room, Obj home)
        {
            room.Items = home.L("items");
            room.Spawn = Maison.Door(home);
            room.Grid = Grille.Build(new Vector2Int(home.I("w"), home.I("h")), room.Items);
        }

        Obj HomeName(Seance s, Obj p)
        {
            var home = HomeOf(s);
            var t = FiltreChat.Clean(p.S("name"));
            if (!Modules.M.O("PLACE_KINDS").ContainsKey(p.S("kind"))) return Err("bad_request");
            if (t != home.S("name") && t != "" && !Modules.M.L("PLACE_NAMES").Contains(t))
            {
                if (s.Profile.B("guided")) return Err("guided");
                if (t.Length < 3 || t.Length > 24) return Err("place_name");
                var (bad, text) = Vet(s, t);
                if (bad != "") return Err(bad);
                t = text;
            }
            home["name"] = t;
            home["kind"] = p.S("kind");
            Touch(s);
            Placed(s, Mine(s));
            return Ok();
        }

        // --- YAM Explorer ------------------------------------------------------------------

        /// Met à jour la fiche publique d'un lieu. Rien de privé n'y figure.
        void Placed(Seance s, int n)
        {
            if (s.Name == "") return;
            var h = Modules.LotOf(s.Profile, n);
            var id = Modules.PlaceId(s.Pid, n);
            var was = Places.TryGetValue(id, out var e) ? e : new Obj { ["made"] = (int)Now() };
            Places[id] = new Obj
            {
                ["id"] = id, ["owner"] = s.Pid, ["by"] = s.Name, ["name"] = h.S("name") != "" ? h.S("name") : "Chez " + s.Name, ["kind"] = h.S("kind"), ["w"] = h.I("w"), ["h"] = h.I("h"), ["floor"] = h.I("floor"), ["wall"] = h.I("wall"),
                ["out"] = Modules.Outdoor(h), ["items"] = h.L("items").Count, ["open"] = h.B("open"), ["made"] = h.I("made") > 0 ? h.I("made") : was.I("made"), ["visits"] = was.I("visits"), ["week"] = was.I("week"), ["votes"] = was.I("votes"),
            };
        }

        void AllPlaced(Seance s) { Placed(s, 0); foreach (Obj l in s.Profile.L("lots")) Placed(s, l.I("id")); }
        int Crowd(string id, Seance s) => Rooms.TryGetValue(id, out var r) ? r.Members.Count(m => m == s.Pid || !Blocked(m, s.Pid)) : 0;

        Obj Official(string id, Seance s)
        {
            var r = Catalogue.Rooms.O(id);
            return new Obj
            {
                ["id"] = id, ["name"] = r.S("name"), ["by"] = "YAM World", ["about"] = r.S("about"), ["kind"] = "officiel", ["official"] = true, ["w"] = Obj.Int(r.L("size")[0]), ["h"] = Obj.Int(r.L("size")[1]), ["out"] = r.B("outdoor"),
                ["count"] = Crowd(id, s), ["event"] = Hosts(id), ["world"] = Catalogue.World(id), ["fav"] = s.Profile.L("favs").Contains(id),
            };
        }

        /// Fiche d'un lieu, ou null si ce joueur ne peut pas la voir.
        Obj PlaceView(string id, Seance s)
        {
            if (Catalogue.Rooms.ContainsKey(id)) return Official(id, s);
            if (!Places.TryGetValue(id, out var e) || !Sessions.ContainsKey(e.S("owner")) || e.S("owner") != s.Pid && (!e.B("open") || Blocked(e.S("owner"), s.Pid))) return null;
            int w = Modules.Week(Now());
            var c = s.Profile.O("contest");
            return e.Copy().With("official", false).With("mine", e.S("owner") == s.Pid).With("count", Crowd(id, s)).With("fav", s.Profile.L("favs").Contains(id)).With("contest", e.I("week") == w)
                .With("votes", e.I("week") == w ? e.I("votes") : 0).With("voted", c.I("week") == w && c.L("votes").Contains(id));
        }

        static string Seek(string t) => new string(t.Normalize(System.Text.NormalizationForm.FormD).Where(c => c < 0x300 || c > 0x36f).ToArray()).ToLowerInvariant();

        Obj Explorer(Seance s, Obj p)
        {
            var kind = p.S("kind");
            if (kind != "" && kind != "officiel" && !Modules.M.O("PLACE_KINDS").ContainsKey(kind)) return Err("bad_request");
            IEnumerable<Obj> Pick(IEnumerable<string> ids) => ids.Select(id => PlaceView(id, s)).Where(e => e != null);
            var all = Pick(Places.Keys.ToList()).ToList();
            var here = Catalogue.World(s.Room) != "" ? Catalogue.World(s.Room) : s.Profile.S("world") != "" ? s.Profile.S("world") : "fr"; // le monde où l'on se trouve d'abord
            var officials = Catalogue.Rooms.Keys.OrderBy(id => Catalogue.World(id) == here ? 0 : 1).Select(id => Official(id, s)).ToList();
            var liked = all.OrderByDescending(e => e.I("count")).ThenByDescending(e => e.I("visits"));
            int w = Modules.Week(Now());
            IEnumerable<Obj> l;
            switch (p.S("tab"))
            {
                case "miens": l = Pick(s.Profile.L("lots").Cast<Obj>().Select(x => x.I("id")).Prepend(0).Select(n => Modules.PlaceId(s.Pid, n))); break;
                case "populaires": l = liked.ThenByDescending(e => e.I("made")); break;
                case "nouveaux": l = all.OrderByDescending(e => e.I("made")); break;
                case "officiels": l = officials; break;
                case "evenements": l = officials.Where(e => e.B("event")); break;
                case "concours": l = all.Where(e => e.B("contest")).OrderByDescending(e => e.I("votes")).ThenByDescending(e => e.I("visits")); break;
                case "favoris": l = Pick(s.Profile.L("favs").Cast<string>()); break;
                case "historique": l = Pick(s.Profile.L("recent").Cast<Obj>().Select(r => r.S("id"))); break;
                case "recherche": var q = Seek(p.S("text").Trim()); l = officials.Concat(liked).Where(e => Seek(e.S("name") + " " + e.S("by")).Contains(q)); break;
                default: return Err("bad_request");
            }
            var found = l.Where(e => kind == "" || e.S("kind") == kind).ToList();
            var c = s.Profile.O("contest");
            return Ok(new Obj
            {
                ["places"] = found.Take(Modules.ListMax).Cast<object>().ToList(), ["more"] = found.Count > Modules.ListMax, ["week"] = w, ["theme"] = w % Modules.Contest.L("themes").Count,
                ["left"] = Modules.Contest.I("votes") - (c.I("week") == w ? c.L("votes").Count : 0),
            });
        }

        /// Aperçu avant de rejoindre : la fiche et les meubles.
        Obj PlaceLook(Seance s, Obj p)
        {
            var e = PlaceView(p.S("id"), s);
            if (e == null) return Err("home_closed");
            if (e.B("official")) return Ok(new Obj { ["place"] = e });
            var (owner, n) = Modules.ReadPlace(p.S("id"));
            var h = Modules.LotOf(Sessions[owner].Profile, n);
            return Ok(new Obj { ["place"] = e, ["home"] = Maison.View(h), ["items"] = Obj.Clone(h.L("items")) });
        }

        Obj PlaceFav(Seance s, Obj p)
        {
            var l = s.Profile.L("favs");
            var id = p.S("id");
            if (p.B("on"))
            {
                if (l.Contains(id) || PlaceView(id, s) == null) return Err("bad_request");
                if (l.Count >= Modules.Favs) return Err("too_many");
                l.Insert(0, id);
            }
            else l.Remove(id);
            Touch(s);
            return Ok();
        }

        /// Une visite compte une fois par personne et par jour.
        void Visited(Seance s, string id)
        {
            if (s.Bot) return;
            var l = s.Profile.L("recent");
            var was = l.Cast<Obj>().FirstOrDefault(r => r.S("id") == id);
            Places.TryGetValue(id, out var e);
            if (was != null) l.Remove(was);
            l.Insert(0, new Obj { ["id"] = id, ["name"] = Catalogue.Rooms.O(id)?.S("name") ?? e?.S("name") ?? "Une maison", ["t"] = (int)Now() });
            if (l.Count > Modules.Recent) l.RemoveAt(l.Count - 1);
            s.Dirty = true;
            Step(s, "visit", 1, id);
            if (e != null && e.S("owner") != s.Pid && (was == null || Modules.Today(was.I("t")) != Modules.Today(Now()))) e["visits"] = e.I("visits") + 1;
        }

        // --- Concours de la semaine ----------------------------------------------------------

        Obj ContestEnter(Seance s, Obj p)
        {
            var (owner, n) = Modules.ReadPlace(s.Room);
            int w = Modules.Week(Now());
            var c = s.Profile.O("contest");
            if (owner != s.Pid) return Err("not_home");
            var h = Modules.LotOf(s.Profile, n);
            if (c.I("entry") == w) return Err("contest_done");
            if (!h.B("open") || h.L("items").Count < Modules.Contest.I("min_items")) return Err("contest_items");
            c["entry"] = w;
            Places[s.Room].With("week", w).With("votes", 0);
            var got = Give(s, new Obj { ["coins"] = Modules.Contest.I("reward") }, Modules.Contest.S("name"));
            return Done(s, new Obj { ["got"] = got });
        }

        Obj ContestVote(Seance s, Obj p)
        {
            var id = p.S("id");
            int w = Modules.Week(Now());
            var c = s.Profile.O("contest");
            if (Catalogue.Rooms.ContainsKey(id) || !(PlaceView(id, s) is Obj v) || !v.B("contest") || v.B("mine")) return Err("bad_request");
            if (c.I("week") != w) c.With("week", w).With("votes", new List<object>());
            if (c.L("votes").Contains(id)) return Err("vote_twice");
            if (c.L("votes").Count >= Modules.Contest.I("votes")) return Err("vote_done");
            c.L("votes").Add(id);
            Places[id]["votes"] = Places[id].I("votes") + 1;
            Touch(s);
            return Ok();
        }
    }
}
