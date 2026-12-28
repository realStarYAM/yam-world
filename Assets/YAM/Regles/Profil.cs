using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Yam
{
    /// Création, nettoyage et porte-monnaie d'un profil. Version 4 : IAMS et cadeaux reçus.
    public static class Profil
    {
        public const int Version = 4;

        /// Nom du cadeau de bienvenue dans la liste des cadeaux reçus.
        public const string Welcome = "bienvenue";

        /// Une ligne du journal. Sans monnaie précisée, ce sont des YAMS.
        static Obj Entry(double t, int delta, string why, string cur = "")
        {
            var e = new Obj { ["t"] = (int)t, ["delta"] = delta, ["why"] = why };
            if (cur == "iams") e["cur"] = cur;
            return e;
        }

        public static Obj Create(string pid) => new Obj
        {
            ["version"] = Version, ["id"] = pid, ["name"] = "", ["look"] = Catalogue.DefaultLook(), ["coins"] = 0, ["iams"] = 0, ["gifts"] = new Obj(),
            ["wear"] = new List<object>(), ["furniture"] = Catalogue.Data.O("START_FURNITURE").Copy(), ["home"] = Maison.Default(),
            ["blocked"] = new Obj(), ["guided"] = true, ["ledger"] = new List<object>(),
            ["garage"] = Voitures.DefaultGarage(), ["day"] = 0, ["daily_done"] = false, ["games_today"] = 0, ["event_today"] = 0,
            ["strikes"] = new List<object>(), ["muted_until"] = 0.0,
        };

        public static HashSet<string> Owned(Obj p) => new HashSet<string>(p.L("wear").OfType<string>());

        /// Un fichier peut être ancien ou abîmé : on reconstruit tout.
        public static Obj Sanitize(Obj raw, string pid)
        {
            var p = Create(pid);
            p["name"] = raw.S("name");
            p["coins"] = Mathf.Clamp(raw.I("coins"), 0, 9999999);
            p["iams"] = Mathf.Clamp(raw.I("iams"), 0, 9999999);
            foreach (var e in raw.O("gifts") ?? new Obj()) if (Obj.IsNum(e.Value)) p.O("gifts")[e.Key] = Obj.Num(e.Value);
            // Avant la version 4, les 150 premiers yams étaient donnés dès l'ouverture, sans marque.
            bool old = raw.I("version", 1) < 4;
            if (old && p.S("name") != "" && !p.O("gifts").ContainsKey(Welcome)) p.O("gifts")[Welcome] = 0.0;
            foreach (var id in (raw.L("wear") ?? new List<object>()).OfType<string>())
                if (Catalogue.Wear.ContainsKey(id) && !p.L("wear").Contains(id)) p.L("wear").Add(id);
            p["look"] = Catalogue.CleanLook(raw.O("look"), Owned(p)) ?? p["look"];
            var stock = new Obj();
            foreach (var e in raw.O("furniture") ?? new Obj())
                if (Catalogue.Furniture.ContainsKey(e.Key) && Obj.Int(e.Value) > 0) stock[e.Key] = Mathf.Min(Obj.Int(e.Value), 999);
            p["furniture"] = stock;
            var h = raw.O("home") ?? new Obj();
            var items = new List<object>();
            foreach (var it in (h.L("items") ?? new List<object>()).OfType<Obj>())
                if (Maison.CanPlace(items, it.S("item"), it.I("x"), it.I("y"), it.I("rot")))
                    items.Add(Maison.Item(items.Count + 1, it.S("item"), it.I("x"), it.I("y"), it.I("rot")));
            p["home"] = new Obj
            {
                ["floor"] = Mathf.Clamp(h.I("floor"), 0, Catalogue.Floors.Count - 1), ["wall"] = Mathf.Clamp(h.I("wall"), 0, Catalogue.Walls.Count - 1),
                ["open"] = h.B("open", true), ["next_uid"] = items.Count + 1, ["items"] = items,
            };
            foreach (var e in raw.O("blocked") ?? new Obj()) p.O("blocked")[e.Key] = e.Value as string ?? "";
            p["ledger"] = Last((raw.L("ledger") ?? new List<object>()).OfType<Obj>().Select(e => (object)Entry(e.F("t"), e.I("delta"), e.S("why"), e.S("cur"))).ToList(), 60);
            if (old && p.S("name") == "") { p["coins"] = 0; p["ledger"] = new List<object>(); } // personnage jamais terminé : le cadeau viendra à la création
            p["garage"] = Voitures.CleanGarage(raw.O("garage"));
            p["guided"] = raw.B("guided", true);
            foreach (var k in new[] { "day", "games_today", "event_today" }) p[k] = raw.I(k);
            p["daily_done"] = raw.B("daily_done");
            p["strikes"] = (raw.L("strikes") ?? new List<object>()).Where(Obj.IsNum).ToList();
            p["muted_until"] = raw.F("muted_until");
            return p;
        }

        static List<object> Last(List<object> l, int n) => l.Skip(Math.Max(0, l.Count - n)).ToList();

        /// Cadeau de bienvenue : 150 YAMS et 2 500 IAMS, une seule fois par compte. Faux s'il a déjà été reçu.
        /// La marque et les deux montants sont dans le même profil, écrit d'un seul bloc : l'un n'existe jamais sans l'autre.
        public static bool Gift(Obj p, double now)
        {
            var got = p.O("gifts");
            if (got.ContainsKey(Welcome)) return false;
            got[Welcome] = now;
            Pay(p, Catalogue.StartCoins, "Cadeau de bienvenue", now);
            p["iams"] = p.I("iams") + Catalogue.StartIams;
            p.L("ledger").Add(Entry(now, Catalogue.StartIams, "Cadeau de bienvenue", "iams"));
            return true;
        }

        public static bool Pay(Obj p, int delta, string why, double now)
        {
            if (p.I("coins") + delta < 0) return false;
            p["coins"] = p.I("coins") + delta;
            p.L("ledger").Add(Entry(now, delta, why));
            if (p.L("ledger").Count > 60) p["ledger"] = Last(p.L("ledger"), 60);
            return true;
        }

        public static void RollDay(Obj p, double now)
        {
            int day = (int)(now / 86400);
            if (p.I("day") == day) return;
            p["day"] = day;
            p["daily_done"] = false;
            p["games_today"] = 0;
            p["event_today"] = 0;
        }
    }

    /// Règles d'aménagement, pour l'autorité et pour l'aperçu.
    public static class Maison
    {
        public static Obj Item(int uid, string item, int x, int y, int rot) => new Obj { ["uid"] = uid, ["item"] = item, ["x"] = x, ["y"] = y, ["rot"] = rot };

        public static Obj Default() => new Obj
        {
            ["floor"] = 0, ["wall"] = 0, ["open"] = true, ["next_uid"] = 5,
            ["items"] = new List<object> { Item(1, "lit", 0, 0, 0), Item(2, "lampe", 1, 0, 0), Item(3, "tapis", 4, 3, 0), Item(4, "plante", 8, 0, 0) },
        };

        /// Limites, porte dégagée et chevauchement. Les tapis passent sous les meubles.
        public static bool CanPlace(List<object> items, string item, int x, int y, int rot, int ignore = -1)
        {
            if (!Catalogue.Furniture.ContainsKey(item) || rot < 0 || rot > 3 || x < 0 || y < 0) return false;
            var r = Catalogue.Area(item, x, y, rot);
            if (r.xMax > Catalogue.HomeSize || r.yMax > Catalogue.HomeSize) return false;
            bool flat = Catalogue.Flat(item);
            if (!flat && r.Contains(Catalogue.HomeDoor)) return false;
            return !items.Cast<Obj>().Any(o => o.I("uid") != ignore && Catalogue.Flat(o.S("item")) == flat && r.Overlaps(Catalogue.Area(o)));
        }
    }

    /// Un fichier JSON par joueur, écrit de façon sûre, avec une copie de secours.
    public class Reserve
    {
        public readonly string Root;

        public Reserve(string root)
        {
            Root = root;
            Directory.CreateDirectory(Path.Combine(root, "players"));
        }

        public static bool ValidId(string pid) => Regex.IsMatch(pid, "^[a-z0-9_]{4,40}\\z");
        string File_(string pid) => Path.Combine(Root, "players", pid + ".json");

        public Obj Load(string pid)
        {
            if (!ValidId(pid)) return null;
            foreach (var path in new[] { File_(pid), File_(pid) + ".bak" })
                if (File.Exists(path) && Json.Parse(File.ReadAllText(path)) is Obj d)
                {
                    // Avant toute écriture dans un format plus récent, l'ancien fichier est gardé intact.
                    var copy = Path.Combine(Root, "players", $"{pid}.v{d.I("version", 1)}.json");
                    if (d.I("version", 1) < Profil.Version && !File.Exists(copy)) File.Copy(path, copy);
                    return d;
                }
            return null;
        }

        public bool Save(string pid, Obj profile)
        {
            if (!ValidId(pid)) return false;
            var path = File_(pid);
            try
            {
                File.WriteAllText(path + ".tmp", Json.Write(profile, "\t"));
                if (File.Exists(path)) File.Replace(path + ".tmp", path, path + ".bak");
                else File.Move(path + ".tmp", path);
                return true;
            }
            catch (IOException e)
            {
                Debug.LogError("Sauvegarde impossible : " + e.Message);
                return false;
            }
        }

        public void Report(Obj record) => File.AppendAllText(Path.Combine(Root, "reports.jsonl"), Json.Write(record) + "\n");

        /// Premier lancement sous Unity : reprend une copie de la partie Godot. L'original n'est jamais modifié.
        public static bool Adopt(string from, string to)
        {
            var src = Path.Combine(from, "players");
            var dst = Path.Combine(to, "players");
            if (!Directory.Exists(src) || Directory.Exists(dst) && Directory.EnumerateFileSystemEntries(dst).Any()) return false;
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)));
            return true;
        }
    }

    /// Seau à jetons par catégorie d'action.
    public class Debit
    {
        static readonly Dictionary<string, (double cap, double rate)> Limits = new Dictionary<string, (double, double)>
        {
            ["chat"] = (4, 0.5), ["quick"] = (4, 0.5), ["emote"] = (5, 1), ["move"] = (12, 6), ["run"] = (12, 6), ["car_move"] = (24, 15), ["car_hit"] = (5, 2),
            ["report"] = (3, 0.02), ["travel"] = (5, 0.5), ["create_profile"] = (6, 0.2), ["set_look"] = (6, 0.5), ["*"] = (20, 8),
        };
        readonly Dictionary<string, (double n, double t)> _b = new Dictionary<string, (double, double)>();

        public bool Allow(string action, double now)
        {
            var key = Limits.ContainsKey(action) ? action : "*";
            var l = Limits[key];
            var b = _b.TryGetValue(key, out var was) ? was : (n: l.cap, t: now);
            double n = Math.Min(l.cap, b.n + Math.Max(0, now - b.t) * l.rate);
            bool ok = n >= 1;
            _b[key] = (ok ? n - 1 : n, now);
            return ok;
        }
    }
}
