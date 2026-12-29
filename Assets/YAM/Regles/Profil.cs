using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Yam
{
    /// Création, nettoyage et porte-monnaie d'un profil. Version 4 : IAMS et cadeaux reçus. Version 5 : les mini-jeux rapportent des IAMS.
    /// Version 6 : YAM Shop, avec les gestes achetés, le reçu de chaque achat, les comptes des deux monnaies et le sceau du fichier.
    /// Version 7 : YVIP, calendriers, roue, missions, terrains et lieux préférés.
    public static class Profil
    {
        public const int Version = 7;

        /// Nom du cadeau de bienvenue dans la liste des cadeaux reçus.
        public const string Welcome = "bienvenue";

        /// Une ligne du journal. Sans monnaie précisée, ce sont des YAMS.
        static Obj Entry(double t, int delta, string why, string cur = "")
        {
            var e = new Obj { ["t"] = (int)t, ["delta"] = delta, ["why"] = why };
            if (cur == "iams") e["cur"] = cur;
            return e;
        }

        /// Comptes d'une monnaie : total reçu et total dépensé. Le solde doit toujours être leur différence.
        static Obj Page(int start) => new Obj { ["in"] = start, ["out"] = 0 };
        public static readonly string[] Purses = { "coins", "iams" };
        /// Solde attendu d'après les comptes, ou -1 s'ils manquent.
        public static int Expected(Obj p, string purse) => p.O("books")?.O(purse) is Obj b && b.I("in", -1) >= 0 && b.I("out", -1) >= 0 ? Mathf.Max(-1, b.I("in") - b.I("out")) : -1;
        public static bool Balanced(Obj p) => Purses.All(k => Expected(p, k) == p.I(k));
        /// Repart du solde actuel, pour un profil qui n'a pas encore de comptes.
        public static void OpenBooks(Obj p) => p["books"] = new Obj { ["coins"] = Page(p.I("coins")), ["iams"] = Page(p.I("iams")) };
        /// Remet le solde sur les comptes.
        public static void Restore(Obj p) { foreach (var k in Purses) if (Expected(p, k) is int n && n >= 0) p[k] = n; }

        public static Obj Create(string pid)
        {
            var p = Bare(pid);
            Modules.Fresh(p);
            return p;
        }

        static Obj Bare(string pid) => new Obj
        {
            ["version"] = Version, ["id"] = pid, ["name"] = "", ["look"] = Catalogue.DefaultLook(), ["coins"] = 0, ["iams"] = 0, ["gifts"] = new Obj(),
            ["wear"] = new List<object>(), ["furniture"] = Catalogue.Data.O("START_FURNITURE").Copy(), ["home"] = Maison.Default(),
            ["world"] = "", ["blocked"] = new Obj(), ["guided"] = true, ["duos"] = 2, ["access"] = 0, ["ledger"] = new List<object>(), ["books"] = new Obj { ["coins"] = Page(0), ["iams"] = Page(0) },
            ["moves"] = new List<object>(), ["orders"] = new List<object>(), ["gift_days"] = new List<object>(),
            ["garage"] = Voitures.DefaultGarage(), ["day"] = 0, ["daily_done"] = false, ["iams_today"] = 0, ["event_today"] = 0,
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
            Modules.Clean(p, raw);
            foreach (var e in raw.O("blocked") ?? new Obj()) p.O("blocked")[e.Key] = e.Value as string ?? "";
            p["ledger"] = Last((raw.L("ledger") ?? new List<object>()).OfType<Obj>().Select(e => (object)Entry(e.F("t"), e.I("delta"), e.S("why"), e.S("cur"))).ToList(), 60);
            if (old && p.S("name") == "") { p["coins"] = 0; p["ledger"] = new List<object>(); } // personnage jamais terminé : le cadeau viendra à la création
            OpenBooks(p);
            if (raw.O("books") is Obj books)
                foreach (var k in Purses)
                    if (Expected(raw, k) is int n && n >= 0) { p[k] = n; p.O("books")[k] = new Obj { ["in"] = books.O(k).I("in"), ["out"] = books.O(k).I("out") }; }
            foreach (var id in (raw.L("moves") ?? new List<object>()).OfType<string>())
                if (Catalogue.Moves.ContainsKey(id) && !p.L("moves").Contains(id)) p.L("moves").Add(id);
            p["orders"] = Last((raw.L("orders") ?? new List<object>()).OfType<Obj>().Where(o => o.S("id") != "").Select(o => (object)new Obj { ["id"] = o.S("id"), ["item"] = o.S("item"), ["cur"] = o.S("cur"), ["price"] = o.I("price"), ["t"] = o.I("t") }).ToList(), Receipts);
            p["gift_days"] = Last((raw.L("gift_days") ?? new List<object>()).Where(Obj.IsNum).Select(d => (object)Obj.Int(d)).ToList(), Receipts);
            p["garage"] = Voitures.CleanGarage(raw.O("garage"));
            p["world"] = Catalogue.Worlds.Contains(raw.S("world")) ? raw.S("world") : "";
            p["guided"] = raw.B("guided", true);
            p["duos"] = Mathf.Clamp(raw.I("duos", 2), 0, 2);
            p["access"] = Mathf.Clamp(raw.I("access"), 0, 3);
            // Avant la version 5, « games_today » comptait des YAMS : ces gains n'entament pas la limite d'IAMS.
            foreach (var k in new[] { "day", "iams_today", "event_today" }) p[k] = Mathf.Max(0, raw.I(k));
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
            Pay(p, Catalogue.StartIams, "Cadeau de bienvenue", now, "iams");
            return true;
        }

        /// Reçus et jours de cadeau gardés.
        const int Receipts = 400;

        /// `cur` : "" pour les YAMS, "iams" pour les IAMS.
        public static bool Pay(Obj p, int delta, string why, double now, string cur = "")
        {
            var k = cur == "iams" ? "iams" : "coins";
            if (p.I(k) + delta < 0) return false;
            p[k] = p.I(k) + delta;
            var page = p.O("books").O(k);
            page[delta > 0 ? "in" : "out"] = page.I(delta > 0 ? "in" : "out") + Mathf.Abs(delta);
            p.L("ledger").Add(Entry(now, delta, why, cur));
            if (p.L("ledger").Count > 60) p["ledger"] = Last(p.L("ledger"), 60);
            return true;
        }

        /// Cadeau quotidien de YAM Shop : une fois par jour du calendrier. Le même jour ne paie jamais deux fois, même si l'horloge recule.
        public static bool DayGift(Obj p, double now)
        {
            int day = (int)(now / 86400);
            if (p.L("gift_days").Any(d => Obj.Int(d) == day)) return false;
            p.L("gift_days").Add(day);
            p["gift_days"] = Last(p.L("gift_days"), Receipts);
            return Pay(p, Catalogue.ShopGift, "Cadeau du jour, YAM Shop", now);
        }

        /// Reçu d'un achat déjà payé, ou null.
        public static Obj Receipt(Obj p, string order) => p.L("orders").Cast<Obj>().FirstOrDefault(o => o.S("id") == order);

        public static void Sign(Obj p, string order, string item, string cur, int price, double now)
        {
            p.L("orders").Add(new Obj { ["id"] = order, ["item"] = item, ["cur"] = cur, ["price"] = price, ["t"] = (int)now });
            p["orders"] = Last(p.L("orders"), Receipts);
        }

        /// Exemplaires possédés d'un article.
        public static int Count(Obj p, string id) => Catalogue.Kind(id) switch
        {
            "wear" => Catalogue.Price(id) == 0 || p.L("wear").Contains(id) ? 1 : 0,
            "furniture" => p.O("furniture").I(id),
            "move" => p.L("moves").Contains(id) ? 1 : 0,
            "car" => p.O("garage").O("cars").ContainsKey(id) ? 1 : 0,
            _ => 0,
        };

        public static void RollDay(Obj p, double now)
        {
            int day = (int)(now / 86400);
            // Une horloge qui recule d'un ou deux jours ne rend pas les gains déjà reçus.
            if (day <= p.I("day") && day >= p.I("day") - 2) return;
            p["day"] = day;
            p["daily_done"] = false;
            p["iams_today"] = 0;
            p["event_today"] = 0;
        }
    }

    /// Règles d'aménagement, pour l'autorité et pour l'aperçu.
    public static class Maison
    {
        public static Obj Item(int uid, string item, int x, int y, int rot) => new Obj { ["uid"] = uid, ["item"] = item, ["x"] = x, ["y"] = y, ["rot"] = rot };

        public static Obj Empty(int w, int h) => new Obj { ["name"] = "", ["kind"] = "maison", ["made"] = 0, ["w"] = w, ["h"] = h, ["floor"] = 0, ["wall"] = 0, ["open"] = true, ["next_uid"] = 1, ["items"] = new List<object>() };

        public static Obj Default() => Empty(Catalogue.HomeSize, Catalogue.HomeSize).With("next_uid", 5).With("items", new List<object> { Item(1, "lit", 0, 0, 0), Item(2, "lampe", 1, 0, 0), Item(3, "tapis", 4, 3, 0), Item(4, "plante", 8, 0, 0) });

        /// Porte au milieu du côté est, comme dans la maison d'origine.
        public static Vector2Int Door(Obj home) => new Vector2Int(home.I("w") - 1, home.I("h") / 2);

        /// Ce que voient les visiteurs, en plus des meubles.
        public static Obj View(Obj h) => new Obj { ["floor"] = h.I("floor"), ["wall"] = h.I("wall"), ["w"] = h.I("w"), ["h"] = h.I("h"), ["out"] = Modules.Outdoor(h), ["kind"] = h.S("kind"), ["name"] = h.S("name") };

        /// Maison saine : bornes respectées, meubles bien placés. `w` et `tall` : dimensions à défaut.
        public static Obj Clean(Obj h, int most, int w, int tall)
        {
            int least = Modules.M.I("HOME_MIN");
            var home = Empty(Mathf.Clamp(h.I("w", w), least, most), Mathf.Clamp(h.I("h", tall), least, most));
            var name = h.S("name");
            home["name"] = name.Length > 24 ? name.Substring(0, 24) : name;
            if (Modules.M.O("PLACE_KINDS").ContainsKey(h.S("kind"))) home["kind"] = h.S("kind");
            home["made"] = Mathf.Max(0, h.I("made"));
            home["floor"] = Mathf.Clamp(h.I("floor"), 0, Catalogue.Floors.Count - 1);
            home["wall"] = Mathf.Clamp(h.I("wall"), 0, Catalogue.Walls.Count - 1);
            home["open"] = h.B("open", true);
            var items = home.L("items");
            foreach (var it in (h.L("items") ?? new List<object>()).OfType<Obj>())
                if (CanPlace(home, it.S("item"), it.I("x"), it.I("y"), it.I("rot")))
                    items.Add(Item(items.Count + 1, it.S("item"), it.I("x"), it.I("y"), it.I("rot")));
            home["next_uid"] = items.Count + 1;
            return home;
        }

        /// Vrai si tous les meubles tiennent dans ces dimensions.
        public static bool Fits(Obj home, int w, int h)
        {
            var to = Empty(w, h).With("items", home.L("items"));
            return home.L("items").Cast<Obj>().All(o => CanPlace(to, o.S("item"), o.I("x"), o.I("y"), o.I("rot"), o.I("uid")));
        }

        /// Limites, porte dégagée et chevauchement. Les tapis passent sous les meubles. `home` : dimensions w et h, et meubles.
        public static bool CanPlace(Obj home, string item, int x, int y, int rot, int ignore = -1)
        {
            if (!Catalogue.Furniture.ContainsKey(item) || rot < 0 || rot > 3 || x < 0 || y < 0) return false;
            var r = Catalogue.Area(item, x, y, rot);
            if (r.xMax > home.I("w") || r.yMax > home.I("h")) return false;
            bool flat = Catalogue.Flat(item);
            if (!flat && r.Contains(Door(home))) return false;
            return !home.L("items").Cast<Obj>().Any(o => o.I("uid") != ignore && Catalogue.Flat(o.S("item")) == flat && r.Overlaps(Catalogue.Area(o)));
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

        /// Le sceau révèle un fichier modifié hors du jeu. Le code est public : il décourage les retouches à la main, il ne remplace pas un serveur.
        static string Seal(string pid, Obj d)
        {
            using var h = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes("YAM World " + pid));
            return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(Json.Write(d)))).Replace("-", "").ToLowerInvariant();
        }

        static bool Sealed(string pid, Obj d)
        {
            var bare = d.Copy();
            bare.Remove("seal");
            return d.S("seal") == Seal(pid, bare);
        }

        /// Garde une trace à vérifier par une personne. Ne punit jamais. Chaque ligne contient l'empreinte de la précédente.
        public void Proof(string pid, string kind, Obj found, double now)
        {
            var file = Path.Combine(Root, "preuves.jsonl");
            try
            {
                var last = File.Exists(file) ? File.ReadLines(file).LastOrDefault() ?? "" : "";
                var e = new Obj { ["t"] = (int)now, ["player"] = pid, ["kind"] = kind, ["found"] = found, ["state"] = "à vérifier" };
                e["chain"] = Seal(last, e);
                File.AppendAllText(file, Json.Write(e) + "\n");
            }
            catch (IOException e) { Debug.LogWarning("Trace impossible à écrire : " + e.Message); }
        }

        /// Vrai si le dernier chargement a trouvé un fichier modifié hors du jeu.
        public bool Altered { get; private set; }

        public Obj Load(string pid)
        {
            Altered = false;
            if (!ValidId(pid)) return null;
            Obj doubt = null;
            foreach (var path in new[] { File_(pid), File_(pid) + ".bak" })
                if (File.Exists(path) && Json.Parse(File.ReadAllText(path)) is Obj d)
                {
                    if (d.I("version", 1) >= 6 && !Sealed(pid, d))
                    {
                        // Le fichier est mis de côté, entier, et la dernière sauvegarde saine prend sa place.
                        double now = (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;
                        var aside = Path.Combine(Root, "players", $"{pid}.suspect-{DateTime.UtcNow.Ticks}.json");
                        File.Move(path, aside);
                        Proof(pid, "sceau", new Obj { ["file"] = Path.GetFileName(aside), ["coins"] = d.I("coins"), ["iams"] = d.I("iams"), ["books_coins"] = Profil.Expected(d, "coins"), ["books_iams"] = Profil.Expected(d, "iams") }, now);
                        Altered = true;
                        doubt ??= d;
                        continue;
                    }
                    // Avant toute écriture dans un format plus récent, l'ancien fichier est gardé intact.
                    var copy = Path.Combine(Root, "players", $"{pid}.v{d.I("version", 1)}.json");
                    if (d.I("version", 1) < Profil.Version && !File.Exists(copy)) File.Copy(path, copy);
                    return d;
                }
            return doubt; // aucune sauvegarde saine : la partie continue, la trace reste
        }

        public bool Save(string pid, Obj profile)
        {
            if (!ValidId(pid)) return false;
            var path = File_(pid);
            try
            {
                // Le sceau porte sur le contenu relu, pour ne pas dépendre de l'écriture des nombres.
                var d = (Obj)Json.Parse(Json.Write(profile));
                d.Remove("seal");
                d["seal"] = Seal(pid, d);
                File.WriteAllText(path + ".tmp", Json.Write(d, "\t"));
                Dossier.Swap(path, path + ".bak");
                Navigateur.Keep();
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
            ["chat"] = (4, 0.5), ["quick"] = (4, 0.5), ["emote"] = (5, 1), ["duo"] = (8, 0.5), ["aide"] = (8, 0.5), ["aide_mode"] = (8, 0.5), ["move"] = (12, 6), ["run"] = (12, 6), ["car_move"] = (24, 15), ["car_hit"] = (5, 2),
            ["report"] = (3, 0.02), ["travel"] = (5, 0.5), ["create_profile"] = (6, 0.2), ["set_look"] = (6, 0.5), ["explorer"] = (8, 1.5), ["place_view"] = (8, 1), ["wheel_spin"] = (3, 0.1), ["mission_photo"] = (4, 0.2), ["home_size"] = (10, 1.5), ["*"] = (20, 8),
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
