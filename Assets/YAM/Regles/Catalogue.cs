using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Données du jeu, lues dans catalogue.json : apparence, objets, lieux, phrases, jeux et événements.
    public static class Catalogue
    {
        public static Obj Data, Cars, City, Texts, Seats;
        public static Obj Wear, Furniture, Moves, Rooms, Games, Emotes, ColorKeys, Reasons;
        public static List<string> Slots, OptionalSlots, FashionSlots, NewLookKeys, Quick;
        public static List<object> Floors, Walls, Events;
        public static int HomeSize, StartCoins, StartIams, GamesCap, EventCap, DailyBonus, EventLength, ShopGift, IamsRate;
        public static Vector2Int HomeDoor;

        public static string Root => Appareil.Donnees;

        public static Obj Read(string name) => Json.Parse(File.ReadAllText(Path.Combine(Root, name + ".json"))) as Obj;

        public static void Load()
        {
            if (Data != null) return;
            Data = Read("catalogue");
            Cars = Read("vehicules");
            City = Read("ville");
            Texts = Read("textes");
            Seats = Read("sieges");
            Wear = Data.O("WEAR");
            Furniture = Data.O("FURNITURE");
            Rooms = Data.O("ROOMS");
            Worlds = Data.L("WORLDS").Cast<string>().ToList();
            Games = Data.O("GAMES");
            Emotes = Data.O("EMOTES");
            foreach (var (id, name) in Gestes.Added) Emotes[id] = name;
            Moves = Data.O("MOVES"); // gestes et danses vendus dans YAM Shop
            foreach (var m in Moves) Emotes[m.Key] = ((Obj)m.Value).S("name");
            ShopGift = Data.O("SHOP").I("gift");
            IamsRate = Data.O("SHOP").I("iams_rate");
            ColorKeys = Data.O("COLOR_KEYS");
            Reasons = Data.O("REPORT_REASONS");
            Slots = Names("SLOTS");
            OptionalSlots = Names("OPTIONAL_SLOTS");
            FashionSlots = Names("FASHION_SLOTS");
            NewLookKeys = Names("NEW_LOOK_KEYS");
            Quick = Names("QUICK");
            Floors = Data.L("FLOORS");
            Walls = Data.L("WALLS");
            Events = Data.L("EVENTS");
            HomeSize = Data.I("HOME_SIZE");
            HomeDoor = V2(Data.L("HOME_DOOR"));
            StartCoins = Data.I("START_COINS");
            StartIams = Data.I("START_IAMS");
            GamesCap = Data.I("GAMES_DAILY_CAP");
            EventCap = Data.I("EVENT_DAILY_CAP");
            DailyBonus = Data.I("DAILY_BONUS");
            EventLength = Data.I("EVENT_LENGTH");
        }

        public static List<string> Names(string key) => Data.L(key).Cast<string>().ToList();
        public static Vector2Int V2(List<object> l) => new Vector2Int(Obj.Int(l[0]), Obj.Int(l[1]));

        public static Color Col(object hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;
        public static Color Col(string table, int i) => Col(Data.L(table)[i]);

        public static Obj DefaultLook() => Data.O("DEFAULT_LOOK").Copy();

        static readonly string[] Drawn = { "top_color2", "bottom_color2", "jacket_color", "jacket_color2", "legs_color", "neck_color" };

        public static Obj RandomLook(System.Random rng, bool all = false)
        {
            var look = DefaultLook();
            int last = NewLookKeys.IndexOf("chair_glow");
            foreach (var k in ColorKeys)
                if (NewLookKeys.IndexOf(k.Key) <= last)
                    look[k.Key] = rng.Next(Obj.Int(k.Value));
            foreach (var slot in Slots)
            {
                if (slot == "chair" || slot == "aid" || slot == "ear") continue; // un choix personnel, jamais tiré au hasard
                var pool = new List<string>();
                if (OptionalSlots.Contains(slot))
                    pool.AddRange(Enumerable.Repeat("", FashionSlots.Contains(slot) ? 4 : 2));
                pool.AddRange(Wear.Where(e => ((Obj)e.Value).S("slot") == slot && (all && ((Obj)e.Value).I("price") > 0 && !((Obj)e.Value).B("vip") || ((Obj)e.Value).I("price") == 0)).Select(e => e.Key));
                look[slot] = pool[rng.Next(pool.Count)];
            }
            foreach (var k in Drawn) look[k] = rng.Next(Data.L("CLOTH_COLORS").Count);
            foreach (var slot in new[] { "top", "bottom", "jacket" })
            {
                look[slot + "_tex"] = rng.NextDouble() < 0.3 ? rng.Next(1, Data.L("MOTIFS").Count) : 0;
                if (Own(look.S(slot))) look[slot + "_mat"] = 0;
            }
            if (Own(look.S("shoes"))) look["shoes_mat"] = 0;
            return look;
        }

        static bool Own(string id) => Wear.O(id)?.B("own") ?? false;

        /// Met un article. Une pièce qui a ses propres couleurs les garde d'abord.
        public static void PutOn(Obj look, string slot, string id)
        {
            look[slot] = id;
            if (slot == "chair" && id != "") look["aid"] = "";
            else if (slot == "aid" && id != "") look["chair"] = "";
            if (Wear.O(id) is Obj w && w.ContainsKey("color")) look[slot + "_color"] = w.I("color");
            if (!look.ContainsKey(slot + "_mat")) return;
            if (Own(id)) look[slot + "_mat"] = 0;
            else if (look.I(slot + "_mat") == 0) look[slot + "_mat"] = 1;
        }

        /// Apparence saine : clés connues, bornes respectées, objets possédés. Null si une valeur est invalide.
        public static Obj CleanLook(Obj raw, ICollection<string> owned)
        {
            if (raw == null) return null;
            var look = new Obj();
            var by = Data.O("DEFAULT_LOOK");
            object Get(string k) => raw.TryGetValue(k, out var v) ? v : NewLookKeys.Contains(k) ? by[k] : null;
            foreach (var k in ColorKeys)
            {
                var v = Get(k.Key);
                if (!Obj.IsNum(v) || Obj.Int(v) < 0 || Obj.Int(v) >= Obj.Int(k.Value)) return null;
                look[k.Key] = Obj.Int(v);
            }
            foreach (var slot in Slots)
            {
                if (!(Get(slot) is string id)) return null;
                var w = Wear.O(id);
                if (id == "" && OptionalSlots.Contains(slot)) look[slot] = "";
                else if (w != null && w.S("slot") == slot && (w.I("price") == 0 || owned.Contains(id))) look[slot] = id;
                else return null;
            }
            // Un fauteuil roulant remplace les béquilles, le déambulateur ou la canne.
            if (look.S("chair") != "") look["aid"] = "";
            return look;
        }

        public static Obj Thing(string id) => Furniture.O(id) ?? Data.O("UNKNOWN_THING");
        public static bool Flat(string id) => Thing(id).B("flat");

        public static Vector2Int Footprint(string item, int rot)
        {
            var s = V2(Thing(item).L("size"));
            return rot % 2 == 1 ? new Vector2Int(s.y, s.x) : s;
        }

        public static RectInt Area(string item, int x, int y, int rot) => new RectInt(new Vector2Int(x, y), Footprint(item, rot));
        public static RectInt Area(Obj it) => Area(it.S("item"), it.I("x"), it.I("y"), it.I("rot"));

        public static int PriceOf(string item) => (Wear.O(item) ?? Furniture.O(item))?.I("price") ?? -1;

        /// Rayon d'un article : wear, furniture, car, move, ou "" s'il n'existe pas.
        public static string Kind(string id) => Wear.ContainsKey(id) ? "wear" : Furniture.ContainsKey(id) ? "furniture" : Moves.ContainsKey(id) ? "move" : Voitures.All.ContainsKey(id) ? "car" : "";
        public static Obj Article(string id) => Wear.O(id) ?? Furniture.O(id) ?? Moves.O(id) ?? Voitures.All.O(id);

        /// Prix en YAMS (`cur` vide) ou en IAMS. Zéro ou moins : pas en vente.
        public static int Price(string id, string cur = "")
        {
            int yams = Article(id)?.I("price") ?? -1;
            return cur == "iams" && yams > 0 ? yams * IamsRate : yams;
        }

        public static Obj EventAt(double unix)
        {
            int slot = (int)(unix / EventLength);
            var ev = ((Obj)Events[slot % Events.Count]).Copy();
            ev["ends_at"] = (double)(slot + 1) * EventLength;
            return ev;
        }

        /// Nature du sol en ville : r route, l parking, w trottoir, g herbe, p place.
        /// Mondes par langue. Le français garde les lieux d'origine ; ailleurs, « en:plaza » est la place du monde anglais.
        public static List<string> Worlds;
        public static string Base(string id) => Rooms.O(id ?? "")?.S("base", id) ?? id ?? "";
        public static string World(string id) => Rooms.O(id ?? "")?.S("lang", Worlds[0]) ?? "";
        public static string Local(string lang, string place) => Worlds.IndexOf(lang) > 0 ? lang + ":" + place : place;

        public static char CityKind(int x, int y) => ((string)City.L("kinds")[y])[x];
    }
}
