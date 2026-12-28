using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Yam;

namespace Yam.EditorTools
{
    /// Vérifications des règles, portées de tests/run_tests.gd (v0.5). Lancer : Unity -batchmode -executeMethod Yam.EditorTools.Verifs.Regles
    public static class Verifs
    {
        static int _count, _fails;
        static double _t = 1_800_000_000;
        static readonly List<(string pid, string ev, Obj d)> Sent = new List<(string, string, Obj)>();

        static void Check(bool ok, string label)
        {
            _count++;
            if (ok) return;
            _fails++;
            Debug.LogError("ÉCHEC : " + label);
        }

        [MenuItem("YAM World/Vérifier les règles")]
        public static void Regles()
        {
            Catalogue.Load();
            _count = _fails = 0;
            var root = Path.Combine(Path.GetTempPath(), "yam-verif-" + Guid.NewGuid().ToString("N"));
            try
            {
                Json_();
                Skins();
                Filter();
                Fashion();
                Grid();
                Core(Path.Combine(root, "a"));
                Bots(Path.Combine(root, "b"));
            }
            catch (Exception e)
            {
                _fails++;
                Debug.LogException(e);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
            Debug.Log($"YAM règles : {_count} vérifications, {_fails} échec(s)");
            if (Application.isBatchMode) EditorApplication.Exit(_fails > 0 ? 1 : 0);
        }

        static Obj P(params object[] kv)
        {
            var o = new Obj();
            for (int i = 0; i < kv.Length; i += 2) o[(string)kv[i]] = kv[i + 1];
            return o;
        }

        static Obj Act(Monde m, string pid, string action, params object[] kv)
        {
            _t += 2;
            return m.Execute(pid, action, P(kv));
        }

        static void Is(Obj res, string error, string label) => Check(error == "" ? res.B("ok") : res.S("error") == error, $"{label} ({res.S("error")})");
        static bool Got(string pid, string ev) => Sent.Any(e => e.pid == pid && e.ev == ev);

        /// Chaque texte de chaque thème se lit sans effort : contraste d'au moins 4,5 (règle WCAG AA).
        static void Skins()
        {
            Check(Theme.All.Length == 20 && Theme.All.Select(t => t.Id).Distinct().Count() == 20, "vingt thèmes différents");
            foreach (var t in Theme.All.Append(Theme.Sombre))
                foreach (var (what, a, b) in t.Pairs())
                    Check(Theme.Contrast(a, b) >= 4.5f, $"contraste {t.Name}, {what} : {Theme.Contrast(a, b):0.0}");
        }

        static void Json_()
        {
            foreach (var bad in new[] { "", "{", "[1,", "{\"a\" 1}", "[1] x", "\"abc", "nul", "[1,]", new string('[', 500), "{\"a\":\"\\u12" }) Check(Json.Parse(bad) == null, "JSON refusé : " + bad);
            var text = "{\"a\":[1,-2.5,true,null,\"é\\n\\\"\"],\"b\":{\"c\":3}}";
            Check(Json.Write(Json.Parse(text)) == text, "JSON aller-retour");
            Check(Json.Parse("[7.0]") is List<object> l && Obj.Int(l[0]) == 7, "les entiers écrits par Godot en décimal sont lus");
        }

        static void Filter()
        {
            foreach (var ok in new[] { "Salut, on danse ?", "Le concours est cool", "J'ai 12 ignames et 3 tables", "Il y a 12 places libres", "Rendez-vous place 4", "Super le reculer" })
                Check(FiltreChat.Check(ok) == ("ok", ok), "autorisé : " + ok);
            foreach (var bad in new[] { "connard", "C0NN4RD", "c o n n a r d", "connnnnard", "t'es une s.a.l.o.p.e", "f d p", "con\u200bnard" })
                Check(FiltreChat.Check(bad).verdict == "refuse", "refusé : " + bad);
            foreach (var pii in new[] { "appelle 06 12 34 56 78", "moi@mail.fr", "va sur https://x.yz", "mon site point com", "mon snap c'est lila", "12 rue des Lilas", "donne ton adresse" })
                Check(FiltreChat.Check(pii).verdict == "pii", "infos perso : " + pii);
            Check(FiltreChat.Check("quel bordel").text == "quel ♥♥♥♥♥", "masque");
            Check(FiltreChat.CheckName("Lila_22") == "" && FiltreChat.CheckName("Inès") == "", "pseudos valides");
            foreach (var bad in new[] { "ab", "Admin1", "M0dérateur", "connard", "<b>x</b>", "0612345678" }) Check(FiltreChat.CheckName(bad) != "", "pseudo refusé : " + bad);
        }

        static void Fashion()
        {
            var by = Catalogue.DefaultLook();
            Check(Obj.Same(Catalogue.CleanLook(by, new string[0]), by), "tenue par défaut valide");
            var old = new Obj();
            foreach (var e in by) if (!Catalogue.NewLookKeys.Contains(e.Key)) old[e.Key] = e.Value;
            Check(Obj.Same(Catalogue.CleanLook(old, new string[0]), by), "ancienne sauvegarde complétée");
            foreach (var (k, v) in new (string, object)[] { ("base", ""), ("base", "top_tee"), ("top", "p:1#0"), ("top", "top_neon"), ("top_mat", 8), ("bottom_tex", -1), ("jacket_color", "3") })
                Check(Catalogue.CleanLook(by.Copy().With(k, v), new string[0]) == null, $"tenue refusée : {k} {v}");
            Check(Catalogue.CleanLook(by.Copy().With("top", "top_neon"), new[] { "top_neon" }) != null, "pièce achetée acceptée");
            Check(by.Count < 64, "la tenue tient dans un message");
            for (int i = 0; i < 60; i++)
            {
                var l = Catalogue.RandomLook(new System.Random(i));
                Check(Catalogue.CleanLook(l, new string[0]) != null && l.S("chair") == "" && l.I("top_mat") < 6, "tenue au hasard " + i);
            }
        }

        static void Grid()
        {
            var g = new Grille(new Vector2Int(5, 5));
            g.Block(new Vector2Int(1, 0), true);
            var p = g.Path(Vector2Int.zero, new Vector2Int(2, 0));
            Check(p.Count == 5 && p[1] == new Vector2Int(0, 1), "chemin : on ne coupe pas l'angle d'un obstacle");
            Check(g.Path(Vector2Int.zero, new Vector2Int(1, 0)).Count == 0 && g.Path(Vector2Int.zero, new Vector2Int(9, 9)).Count == 0, "but occupé ou hors carte");
            Check(g.Path(new Vector2Int(2, 2), new Vector2Int(2, 2)).Count == 1, "sur place");
        }

        static void AtDoor(Monde m, Seance s, Obj bus)
        {
            s.Path.Clear();
            s.Tile = Voitures.Beside(m.Room("city").Grid, bus, m.Room("city").Spawn).Value;
        }

        static void AtDealer(Monde m, Seance s)
        {
            var it = m.Room("city").Items.Cast<Obj>().First(o => o.S("item") == "concession");
            s.Path.Clear();
            s.Tile = new Vector2Int(it.I("x") + 6, it.I("y") + 6);
        }

        /// Cadeau de bienvenue : une seule fois, écrit tout de suite, jamais rendu par une relance, un double clic ou une ancienne sauvegarde.
        static void Welcome(string dir, Seance a)
        {
            string For(Obj p) => $"{p.I("coins")} YAMS, {p.I("iams")} IAMS";
            Check(For(a.Profile) == "150 YAMS, 2500 IAMS", "cadeau crédité : " + For(a.Profile));
            var root = Path.Combine(dir, "cadeaux");
            Obj Disk(string id) => (Obj)Json.Parse(File.ReadAllText(Path.Combine(root, "players", id + ".json")));
            var m = new Monde(new Reserve(root)) { Clock = () => _t };
            var s = m.Connect("nouveau");
            Check(For(s.Profile) == "0 YAMS, 0 IAMS" && s.Profile.O("gifts").Count == 0, "rien avant la création");
            Is(Act(m, "nouveau", "create_profile", "name", "x", "look", Catalogue.DefaultLook()), "name_length", "pseudo refusé");
            Check(For(s.Profile) == "0 YAMS, 0 IAMS", "aucun cadeau si la création échoue");
            var res = Act(m, "nouveau", "create_profile", "name", "Nouveau", "look", Catalogue.DefaultLook());
            Check(res.O("data").O("gift")?.I("coins") == 150 && res.O("data").O("gift").I("iams") == 2500, "cadeau annoncé à la fenêtre");
            Check(For(Disk("nouveau")) == "150 YAMS, 2500 IAMS" && Disk("nouveau").O("gifts").ContainsKey(Profil.Welcome), "montants et marque écrits ensemble, tout de suite");
            for (int i = 0; i < 3; i++) Act(m, "nouveau", "create_profile", "name", "Nouveau", "look", Catalogue.DefaultLook());
            Check(!Profil.Gift(s.Profile, _t) && For(s.Profile) == "150 YAMS, 2500 IAMS", "double envoi : aucun second cadeau");
            m.Disconnect("nouveau");
            // Relance complète, puis fichier sans pseudo : la marque suffit à refuser.
            m = new Monde(new Reserve(root)) { Clock = () => _t };
            s = m.Connect("nouveau");
            Check(For(s.Profile) == "150 YAMS, 2500 IAMS" && !Profil.Gift(s.Profile, _t), "relance : aucun second cadeau");
            s.Profile["name"] = "";
            res = Act(m, "nouveau", "create_profile", "name", "Encore", "look", Catalogue.DefaultLook());
            Check(res.B("ok") && !res.O("data").ContainsKey("gift") && For(s.Profile) == "150 YAMS, 2500 IAMS", "personnage recréé : aucun second cadeau");
            // Sauvegardes d'avant la v0.6.
            void Old(string id, string name) => File.WriteAllText(Path.Combine(root, "players", id + ".json"), Json.Write(new Obj { ["version"] = 3, ["name"] = name, ["coins"] = 150, ["ledger"] = new List<object> { new Obj { ["t"] = 0, ["delta"] = 150, ["why"] = "Bienvenue" } } }));
            Old("habitue", "Habitue");
            s = m.Connect("habitue");
            Check(For(s.Profile) == "150 YAMS, 0 IAMS" && !Profil.Gift(s.Profile, _t), "ancien compte : solde gardé, pas de cadeau de nouveau compte");
            Old("commence", "");
            s = m.Connect("commence");
            Is(Act(m, "commence", "create_profile", "name", "Commence", "look", Catalogue.DefaultLook()), "", "personnage enfin terminé");
            Check(For(s.Profile) == "150 YAMS, 2500 IAMS", "ancien personnage non terminé : cadeau compté une fois : " + For(s.Profile));
            Check(!m.PublicView(s).ContainsKey("iams"), "IAMS privés");
        }

        static double Hurt(Obj o, int zone) => Obj.Num(o.L("hurt")[zone]);

        static void Core(string dir)
        {
            var store = new Reserve(dir);
            var m = new Monde(store) { Clock = () => _t };
            m.Outbound += (p, e, d) => Sent.Add((p, e, d));
            var a = m.Connect("alice");
            var b = m.Connect("bruno");
            Is(Act(m, "alice", "move", "x", 1, "y", 1), "no_profile", "profil requis");
            Is(Act(m, "alice", "create_profile", "name", "Alice", "look", Catalogue.DefaultLook()), "", "création");
            Is(Act(m, "bruno", "create_profile", "name", "Bruno", "look", Catalogue.DefaultLook()), "", "création 2");
            Welcome(dir, a);

            // Entrées hostiles
            Is(Act(m, "alice", "_enter"), "bad_request", "action inconnue");
            Is(Act(m, "alice", "move", "x", 1.5, "y", 1), "bad_request", "type faux");
            Is(Act(m, "alice", "move", "x", 1), "bad_request", "champ manquant");
            Is(Act(m, "alice", "chat", "text", new string('a', 401)), "bad_request", "texte trop long");
            Is(Act(m, "alice", "move", "x", 999999, "y", -4), "no_path", "hors carte");
            Is(Act(m, "alice", "travel", "room", "home:../../x"), "home_closed", "maison inconnue");
            Check(store.Load("../../etc") == null && !Reserve.ValidId("abcd\n"), "identifiant hostile");
            Is(Act(m, "alice", "set_look", "look", Catalogue.DefaultLook().With("back", "back_ailes")), "bad_look", "tenue non possédée");
            Is(Act(m, "alice", "set_look", "look", Catalogue.DefaultLook().With("skin", 99)), "bad_look", "couleur hors bornes");

            // Déplacement et portée
            Is(Act(m, "alice", "interact", "uid", 1), "too_far", "fontaine hors de portée");
            Is(Act(m, "alice", "move", "x", 7, "y", 6), "", "marche");
            Check(m.TileOf(a) == new Vector2Int(10, 6), "pas de téléportation");
            _t += 0.5;
            Check(m.TileOf(a) == new Vector2Int(8, 6), "avance avec le temps");
            _t += 5;
            Check(m.TileOf(a) == new Vector2Int(7, 6), "arrivée");
            Check(Got("bruno", "move"), "déplacement diffusé");

            // Économie
            int coins = a.Profile.I("coins");
            Is(Act(m, "alice", "interact", "uid", 1), "", "vœu du jour");
            Check(a.Profile.I("coins") == coins + Catalogue.DailyBonus, "gain du vœu");
            Is(Act(m, "alice", "interact", "uid", 1), "daily_done", "un seul vœu par jour");
            Is(Act(m, "alice", "buy", "item", "fontaine"), "not_for_sale", "objet public non vendu");
            Is(Act(m, "alice", "buy", "item", "hair_court"), "not_for_sale", "objet gratuit non vendu");
            Is(Act(m, "alice", "buy", "item", "back_ailes"), "too_poor", "solde insuffisant");
            Is(Act(m, "alice", "buy", "item", "head_bonnet"), "", "achat");
            Is(Act(m, "alice", "buy", "item", "head_bonnet"), "already_owned", "double achat");
            Check(a.Profile.L("ledger").Cast<Obj>().Where(l => l.S("cur") == "").Sum(l => l.I("delta")) == a.Profile.I("coins"), "le journal égale le solde");

            // Mini-jeux
            var token = Act(m, "alice", "game_start", "game", "harvest").O("data").S("token");
            Is(Act(m, "alice", "game_finish", "token", token, "score", 60), "bad_score", "score trop rapide");
            Is(Act(m, "alice", "game_finish", "token", token, "score", 1), "bad_request", "jeton à usage unique");
            for (int i = 0; i < 8; i++)
            {
                token = Act(m, "alice", "game_start", "game", "harvest").O("data").S("token");
                _t += 30;
                Is(Act(m, "alice", "game_finish", "token", token, "score", 50), "", "partie " + i);
            }
            Check(a.Profile.I("games_today") == Catalogue.GamesCap, "plafond quotidien");

            // Sièges
            Act(m, "bruno", "move", "x", 5, "y", 3);
            _t += 6;
            Is(Act(m, "bruno", "interact", "uid", 2), "", "s'asseoir");
            Check(b.State == "sit", "assis");
            Is(Act(m, "bruno", "move", "x", 7, "y", 3), "", "se lever et marcher");
            Check(b.State == "" && b.Path[1] - b.Path[0] == Pas.Dirs[1], "un banc se quitte par l'avant");
            _t += 6;
            Is(Act(m, "alice", "move", "x", 7, "y", 3), "", "marcher vers une case prise");
            Check(a.Tile != b.Tile, "deux personnes ne partagent pas une case");
            _t += 6;
            Is(Act(m, "alice", "move", "x", 7, "y", 6), "", "marcher vers une case libre");
            Check(a.Tile == new Vector2Int(7, 6), "une case libre est respectée");
            _t += 6;

            // Chat
            Is(Act(m, "alice", "chat", "text", "coucou"), "guided", "chat guidé par défaut");
            Act(m, "alice", "set_guided", "on", false);
            Sent.Clear();
            Is(Act(m, "alice", "chat", "text", "coucou"), "", "chat libre");
            Check(!Got("bruno", "chat"), "le texte libre n'arrive pas en chat guidé");
            Act(m, "bruno", "set_guided", "on", false);
            Act(m, "alice", "chat", "text", "coucou");
            Check(Got("bruno", "chat"), "le texte libre arrive en chat libre");
            Check(Enumerable.Range(0, 10).Count(i => m.Execute("alice", "chat", P("text", "spam")).B("ok")) <= 4, "anti-flood");
            _t += 60;
            for (int i = 0; i < 2; i++) Is(Act(m, "alice", "chat", "text", "connard"), "chat_refused", "avertissement");
            Is(Act(m, "alice", "chat", "text", "connard"), "muted", "silence au 3e");
            Is(Act(m, "alice", "chat", "text", "bonjour"), "muted", "silence actif");
            _t += 400;
            Is(Act(m, "alice", "chat", "text", "bonjour"), "", "fin du silence");

            // Signalement et blocage
            Is(Act(m, "bruno", "report", "id", "alice", "reason", "insultes"), "", "signalement");
            Check(File.ReadAllText(Path.Combine(dir, "reports.jsonl")).Contains("bonjour"), "contexte du signalement");
            Act(m, "bruno", "block", "id", "alice");
            Sent.Clear();
            Act(m, "alice", "quick", "index", 0);
            Act(m, "alice", "move", "x", 8, "y", 6);
            Check(!Got("bruno", "chat") && !Got("bruno", "move"), "bloqué : rien reçu");
            Act(m, "bruno", "emote", "id", "wave");
            Check(!Got("alice", "emote"), "blocage réciproque");
            Check(m.Snapshot(a).L("players").Count == 1, "bloqué absent de la salle");
            Act(m, "bruno", "travel", "room", "home");
            Is(Act(m, "alice", "travel", "room", "home:bruno"), "home_closed", "maison fermée au bloqué");
            Act(m, "bruno", "unblock", "id", "alice");
            Is(Act(m, "alice", "travel", "room", "home:bruno"), "", "visite après déblocage");
            Check(!m.PublicView(b).ContainsKey("coins") && !m.PublicView(b).ContainsKey("blocked"), "vue publique sans données privées");

            // Maison
            Is(Act(m, "bruno", "home_place", "item", "chaise", "x", 5, "y", 5, "rot", 1), "", "poser");
            Is(Act(m, "bruno", "home_place", "item", "chaise", "x", 5, "y", 5, "rot", 1), "bad_place", "chevauchement");
            Is(Act(m, "bruno", "home_place", "item", "chaise", "x", 8, "y", 4, "rot", 0), "bad_place", "porte dégagée");
            Is(Act(m, "bruno", "home_place", "item", "borne", "x", 2, "y", 5, "rot", 0), "not_owned", "meuble non possédé");
            Is(Act(m, "bruno", "home_move", "uid", 5, "x", 6, "y", 6, "rot", 2), "", "déplacer");
            Check(m.Room("home:bruno").Grid.Solid(new Vector2Int(6, 6)) && m.Room("home:bruno").Grid.Free(new Vector2Int(5, 5)), "collision à jour");
            Is(Act(m, "bruno", "home_store", "uid", 5), "", "ranger");
            Check(b.Profile.O("furniture").I("chaise") == 2, "meuble rendu");
            m.Disconnect("bruno");
            Check(a.Room == "plaza", "visiteur renvoyé quand l'hôte part");

            Cars(m, a);

            // Persistance
            var before = a.Profile.Copy();
            m.Disconnect("alice");
            var after = m.Connect("alice").Profile;
            foreach (var k in new[] { "coins", "iams", "gifts", "look", "wear", "home", "furniture", "garage", "ledger" }) Check(Obj.Same(after[k], before[k]), "sauvegarde relue : " + k);

            // Sauvegarde de la toute première version
            var fixture = Path.Combine(Application.dataPath, "../Outils/fixtures/profile_v1.json");
            var old = (Obj)Json.Parse(File.ReadAllText(fixture));
            File.Copy(fixture, Path.Combine(dir, "players/ancien.json"));
            var o = m.Connect("ancien");
            Check(o.Name == old.S("name") && o.Profile.I("coins") == old.I("coins") && Obj.Same(o.Profile["wear"], old["wear"]), "ancienne sauvegarde : pseudo, solde, tenues");
            Check(o.Look.S("hair") == old.O("look").S("hair") && o.Look.S("back") == old.O("look").S("back") && o.Look.S("chair") == "", "ancienne sauvegarde : apparence complétée");
            Check(o.Profile.O("home").L("items").Count == old.O("home").L("items").Count && o.Profile.O("furniture").Count == old.O("furniture").Count, "ancienne sauvegarde : maison et réserve");
            Act(m, "ancien", "hello");
            Act(m, "ancien", "set_guided", "on", false);
            m.SaveAll();
            Check(File.ReadAllText(Path.Combine(dir, "players/ancien.v1.json")) == File.ReadAllText(fixture), "copie intacte de l'ancien format");
            Check(store.Load("ancien").I("version") == Profil.Version, "nouveau format écrit");
            File.WriteAllText(Path.Combine(dir, "players/ancien.json"), "{ abîmé");
            Act(m, "ancien", "set_guided", "on", true);
            Is(Act(m, "ancien", "set_look", "look", o.Look.Copy().With("chair", "chair_sport")), "", "fauteuil roulant gratuit");
            Is(Act(m, "ancien", "set_look", "look", o.Look.Copy().With("chair_wheels", 9)), "bad_look", "roues hors bornes");
            o.Path.Clear();
            o.Tile = new Vector2Int(10, 6);
            Is(Act(m, "ancien", "run", "x", 5, "y", 3), "", "course");
            _t += 0.6;
            Check((m.TileOf(o) - new Vector2Int(10, 6)).magnitude > 2.4f, "la course va plus vite que la marche");
            _t += 6;
            Is(Act(m, "ancien", "interact", "uid", 2), "", "banc en fauteuil");
            Check(o.State == "" && o.Dir == 1, "en fauteuil : garé près du banc");
            m.Disconnect("ancien");

            // Reprise de la partie Godot : par copie, une seule fois.
            var to = dir + "-unity";
            Check(Reserve.Adopt(dir, to) && File.ReadAllText(Path.Combine(to, "players/alice.json")) == File.ReadAllText(Path.Combine(dir, "players/alice.json")), "partie Godot reprise à l'identique");
            Check(!Reserve.Adopt(dir, to), "une partie Unity existante n'est jamais remplacée");
        }

        static void Cars(Monde m, Seance a)
        {
            Is(Act(m, "alice", "car_enter"), "no_car", "pas de voiture hors de la ville");
            Is(Act(m, "alice", "travel", "room", "city"), "", "voyage en ville");
            Check(a.CarId == "yamini" && !a.Car.B("out"), "voiture offerte au garage");
            Is(Act(m, "alice", "car_enter"), "too_far", "trop loin pour monter");
            Is(Act(m, "alice", "car_move", "x", 7.0, "y", 7.0, "a", 0.0, "v", 1.0), "no_car", "conduire à pied");
            Is(Act(m, "alice", "car_buy", "car", "bmw_m8"), "too_far", "acheter à distance");
            Is(Act(m, "alice", "car_try", "car", "bmw_m8"), "too_far", "essayer à distance");
            Is(Act(m, "alice", "car_try", "car", "../x"), "bad_request", "voiture inconnue");
            Is(Act(m, "alice", "car_pick", "car", "bmw_m8", "paint", 0), "bad_request", "choisir une voiture non possédée");
            Is(Act(m, "alice", "car_pick", "car", "yamini", "paint", 99), "bad_request", "teinte inconnue");
            Is(Act(m, "alice", "car_pick", "car", "yamini", "paint", 2), "", "peinture");
            Check(a.Car.I("paint") == 2, "peinture visible");
            AtDoor(m, a, a.Car);
            Is(Act(m, "alice", "car_enter"), "", "monter");
            Is(Act(m, "alice", "move", "x", 7, "y", 7), "driving", "marcher au volant");
            Is(Act(m, "alice", "car_lights", "beam", 1, "blink", 3), "", "phares et détresse");
            Check(m.CarView(a).I("beam") == 1 && m.CarView(a).I("blink") == 3, "feux visibles");
            Is(Act(m, "alice", "car_lights", "beam", 9, "blink", 0), "bad_request", "phares inconnus");
            Is(Act(m, "alice", "car_lights", "beam", 0, "blink", -1), "bad_request", "clignotant inconnu");
            Is(Act(m, "alice", "car_lights", "beam", "x", "blink", 0), "bad_request", "feux : mauvais type");
            Is(Act(m, "alice", "car_move", "x", 42.0, "y", 20.0, "a", 0.0, "v", 5.0), "", "rouler");
            Is(Act(m, "alice", "car_move", "x", 42.0, "y", 60.0, "a", 0.0, "v", 5.0), "bad_move", "téléportation refusée");
            Is(Act(m, "alice", "car_move", "x", 38.5, "y", 18.5, "a", 0.0, "v", 5.0), "bad_move", "mur du garage");
            Is(Act(m, "alice", "car_move", "x", double.NaN, "y", 20.0, "a", 0.0, "v", 5.0), "bad_request", "position invalide");
            Is(Act(m, "alice", "car_move", "x", double.PositiveInfinity, "y", 20.0, "a", 0.0, "v", 5.0), "bad_request", "position infinie");
            double from = a.Car.F("y");
            for (int i = 0; i < 100; i++)
            {
                _t += 0.1;
                m.Execute("alice", "car_move", P("x", 42.0, "y", a.Car.F("y") + 3, "a", 0.0, "v", 13.0));
            }
            Check(a.Car.F("y") - from <= 13.5 * 1.25 * 11, "vitesse tenue par l'autorité");
            Is(Act(m, "alice", "car_exit"), "", "descendre");
            Check(a.State == "" && Voitures.Gap(a.Car, a.Tile + new Vector2(0.5f, 0.5f)) < 2 && m.Room("city").Grid.Free(a.Tile), "portière libre");
            var spot = Vector2Int.FloorToInt(Voitures.At(a.Car));
            Check(m.Room("city").Grid.Solid(spot), "voiture garée : cases prises");
            Is(Act(m, "alice", "car_home"), "", "rappel au garage");
            Check(!a.Car.B("out") && a.Car.F("x") == 42 && m.Room("city").Grid.Free(spot), "voiture partie : cases rendues");
            // Concession
            AtDealer(m, a);
            a.Profile["coins"] = 399;
            Is(Act(m, "alice", "car_buy", "car", "bmw_m8"), "too_poor", "pas assez de yams");
            Is(Act(m, "alice", "car_try", "car", "bmw_m8"), "", "essai gratuit");
            Check(a.Car.B("test") && a.State == "drive" && !a.Garage.O("cars").ContainsKey("bmw_m8") && a.Profile.I("coins") == 399, "l'essai ne donne rien");
            Is(Act(m, "alice", "car_home"), "", "fin de l'essai");
            Check(a.CarId == "yamini" && a.State == "", "retour de sa voiture");
            AtDealer(m, a);
            a.Profile["coins"] = 450;
            Is(Act(m, "alice", "car_buy", "car", "bmw_m8"), "", "achat");
            Check(a.Profile.I("coins") == 50 && a.CarId == "bmw_m8", "voiture achetée");
            Is(Act(m, "alice", "car_buy", "car", "bmw_m8"), "already_owned", "pas de double achat");
            Check(Profil.Sanitize(a.Profile.Copy(), "alice").O("garage").O("cars").ContainsKey("bmw_m8"), "voiture conservée dans la sauvegarde");
            var g = Voitures.CleanGarage(P("cars", P("faux", 1, "yamini", 1e9), "active", "faux"));
            Check(g.O("cars").I("yamini") == Voitures.Count("PAINTS") - 1 && !g.O("cars").ContainsKey("faux") && g.S("active") == "yamini" && g.O("styles").Count == 0, "garage falsifié nettoyé");
            Damage(m, a);
            Bus(m, a);
            Is(Act(m, "alice", "travel", "room", "plaza"), "", "quitter la ville");
            Check(a.Car == null, "la voiture reste en ville");
        }

        static void Damage(Monde m, Seance a)
        {
            Is(Act(m, "alice", "car_hit", "zone", 0, "force", 1.0), "no_car", "choc sans conduire");
            AtDoor(m, a, a.Car);
            Is(Act(m, "alice", "car_enter"), "", "remonter");
            Check(Hurt(Act(m, "alice", "car_hit", "zone", 0, "force", 1.0).O("data"), 0) == 0, "choc à l'arrêt : aucun dégât");
            Act(m, "alice", "car_move", "x", 42.0, "y", 18.0, "a", 0.0, "v", 14.0);
            Is(Act(m, "alice", "car_hit", "zone", 7, "force", 1.0), "bad_request", "zone inconnue");
            Is(Act(m, "alice", "car_hit", "zone", 0, "force", double.NaN), "bad_request", "force invalide");
            Sent.Clear();
            var hit = Act(m, "alice", "car_hit", "zone", 0, "force", 1e9);
            Check(hit.B("ok") && Hurt(hit.O("data"), 0) <= 0.61 && (hit.O("data").I("lost") & 1) == 1, "force bornée, pare-chocs avant tombé");
            Obj Style() => a.Garage.O("styles").O("bmw_m8");
            Check(Got("alice", "crash") && Style().I("lost") == 1, "choc diffusé et gardé");
            Check(Hurt(Profil.Sanitize(a.Profile.Copy(), "alice").O("garage").O("styles").O("bmw_m8"), 0) > 0.5, "dégâts dans la sauvegarde");
            a.Car["x"] = 42.0;
            a.Car["y"] = 40.0;
            Is(Act(m, "alice", "car_repair", "car", "bmw_m8"), "repair_far", "réparer loin du garage");
            Is(Act(m, "alice", "car_home"), "", "rappel");
            Check(Hurt(a.Car, 0) > 0.5, "le rappel ne répare pas");
            Is(Act(m, "alice", "car_repair", "car", "bmw_m8"), "", "réparation gratuite");
            Check(Hurt(a.Car, 0) == 0 && a.Car.I("lost") == 0 && Style().I("lost") == 0, "tout est réparé");
            Check(Catalogue.Footprint("inconnu", 0) == Vector2Int.one && Catalogue.Footprint("lit", 1) == new Vector2Int(2, 1), "fiche neutre pour un objet inconnu");
            Is(Act(m, "alice", "car_repair", "car", "bugatti_chiron"), "bad_request", "réparer une voiture non possédée");
            Is(Act(m, "alice", "car_style", "car", "bmw_m8", "light", 3, "glow", 2, "cloth", 1), "", "lumières choisies");
            Check(m.CarView(a).I("light") == 3, "lumières visibles");
            Is(Act(m, "alice", "car_style", "car", "bmw_m8", "light", 99, "glow", 0, "cloth", 0), "bad_request", "lumière inconnue");
            var st = Voitures.CleanGarage((Obj)Json.Parse("{\"cars\":{\"yamini\":1},\"styles\":{\"yamini\":{\"light\":\"x\",\"glow\":9e9,\"hurt\":[null,-4,9,\"a\"],\"lost\":999},\"faux\":{},\"epilot\":{\"hurt\":[1,1,1,1],\"lost\":15}}}")).O("styles");
            Check(Hurt(st.O("yamini"), 1) == 0 && Hurt(st.O("yamini"), 2) == 1 && st.O("yamini").I("lost") == 15 && st.O("yamini").I("glow") == 2 && !st.ContainsKey("faux"), "styles falsifiés nettoyés");
            Check(Hurt(st.O("epilot"), 0) == 0 && st.O("epilot").I("lost") == 0, "un fauteuil ne s'abîme pas");
            Is(Act(m, "alice", "car_pick", "car", "epilot", "paint", 3), "", "choisir un fauteuil");
            AtDoor(m, a, a.Car);
            Is(Act(m, "alice", "car_enter"), "", "monter dans un fauteuil");
            Is(Act(m, "alice", "car_hit", "zone", 0, "force", 1.0), "bad_request", "fauteuil : choc refusé");
            Act(m, "alice", "car_home");
            float worst = 0;
            for (int mode = 0; mode < 3; mode++)
                for (int i = 0; i < 2400; i++)
                {
                    Color c = Voitures.Glow(4, mode, i * 0.01), d = Voitures.Glow(4, mode, i * 0.01 + 0.1);
                    worst = Mathf.Max(worst, Mathf.Abs(0.2126f * (c.r - d.r) + 0.7152f * (c.g - d.g) + 0.0722f * (c.b - d.b)));
                }
            Check(worst < 0.09f, $"lumières douces ({worst:0.000})");
        }

        static void Bus(Monde m, Seance a)
        {
            var b = m.Connect("bobine");
            Act(m, "bobine", "create_profile", "name", "Bobine", "look", Catalogue.DefaultLook());
            Is(Act(m, "bobine", "travel", "room", "city"), "", "deuxième personne en ville");
            Is(Act(m, "alice", "car_pick", "car", "bus_cl1m02", "paint", 7), "", "choisir le bus");
            Check(a.Car.F("x") == Voitures.Spot("BUS_SPOT")[0], "bus à son arrêt");
            Is(Act(m, "bobine", "bus_board", "id", "alice"), "no_car", "monter dans un bus pas encore sorti");
            AtDoor(m, a, a.Car);
            Check(Catalogue.CityKind(a.Tile.x, a.Tile.y) != 'r', "la porte donne sur le trottoir");
            Is(Act(m, "alice", "car_enter"), "", "conduire le bus");
            AtDoor(m, b, a.Car);
            Is(Act(m, "bobine", "bus_board", "id", "alice"), "door_shut", "portes fermées");
            Is(Act(m, "bobine", "bus_door", "open", true), "no_car", "ouvrir le bus d'un autre");
            Is(Act(m, "alice", "bus_door", "open", true), "", "ouvrir les portes");
            double x = a.Car.F("x"), y = a.Car.F("y");
            Is(Act(m, "alice", "car_move", "x", x, "y", y - 1, "a", Math.PI, "v", 2.0), "bad_move", "pas de départ portes ouvertes");
            b.Look["chair"] = "chair_rouge";
            Is(Act(m, "bobine", "bus_board", "id", "alice"), "", "monter");
            Check(b.State == "bus" && b.Place == 0, "place fauteuil");
            Check(Json.Write(m.CarView(a)["riders"]) == "[[\"bobine\",0]]", "passager visible de tous");
            Is(Act(m, "bobine", "move", "x", 37, "y", 23), "riding", "marcher dans le bus");
            Act(m, "alice", "bus_door", "open", false);
            Act(m, "alice", "car_move", "x", x, "y", y - 1, "a", Math.PI, "v", 5.0);
            Is(Act(m, "alice", "bus_door", "open", true), "bus_moving", "portes fermées en roulant");
            Is(Act(m, "bobine", "bus_leave"), "bus_moving", "pas de descente en marche");
            Act(m, "alice", "car_move", "x", x, "y", y - 1, "a", Math.PI, "v", 0.0);
            Is(Act(m, "bobine", "bus_leave"), "", "descendre à l'arrêt");
            Check(b.State == "" && (b.Tile - Voitures.Door(a.Car)).magnitude < 4, "déposé près de la porte");
            Act(m, "alice", "bus_door", "open", true);
            AtDoor(m, b, a.Car);
            Is(Act(m, "bobine", "bus_board", "id", "alice"), "", "remonter dans le bus");
            Is(Act(m, "alice", "car_home"), "", "rappeler le bus");
            Check(b.State == "" && b.Bus == "", "bus rappelé : passager déposé");
            m.Disconnect("bobine");
            Act(m, "alice", "car_pick", "car", "bmw_m8", "paint", 0);
        }

        /// Habitants : ni répétition ni bavardage, même si on les salue sans arrêt.
        static void Bots(string dir)
        {
            double now = 0;
            var m = new Monde(new Reserve(dir)) { Clock = () => 1_800_000_000 + now };
            var bots = new Habitants(m);
            var said = new Dictionary<string, Obj>();
            var last = new Dictionary<string, (string text, double at)>();
            double pause = double.MaxValue;
            for (int i = 0; i < 6000; i++)
            {
                now += 0.1;
                bots.Tick(0.1);
                if (i % 40 == 0) bots.React("plaza", "wave");
                foreach (var r in m.Rooms)
                {
                    var l = r.Value.Log.LastOrDefault();
                    if (l == null || said.TryGetValue(r.Key, out var was) && was == l) continue;
                    said[r.Key] = l;
                    var who = l.S("id");
                    if (last.TryGetValue(who, out var before))
                    {
                        Check(before.text != l.S("text"), "phrase répétée par " + who);
                        pause = Math.Min(pause, now - before.at);
                    }
                    last[who] = (l.S("text"), now);
                }
            }
            Check(last.Count == Habitants.Names.Length && pause > 19, $"chacun parle, avec au moins 20 s de pause ({last.Count}, {pause:0.0})");
        }
    }
}
