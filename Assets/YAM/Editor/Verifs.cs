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
                FilterCases();
                Fashion();
                Hub();
                EditorChecks();
                Grid();
                Core(Path.Combine(root, "a"));
                Bots(Path.Combine(root, "b"));
                Shop(Path.Combine(root, "c"));
                Nouveaux(Path.Combine(root, "d"));
                Mondes(Path.Combine(root, "e"));
                Duos(Path.Combine(root, "f"));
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
            Check(Theme.Vips.Select(t => t.Id).SequenceEqual(Modules.Yvip.L("themes").Cast<Obj>().Select(x => x.S("id"))) && Theme.Vips.All(t => t.Vip && Theme.Get(t.Id).Id == "classic"), "deux thèmes YVIP, impossibles à choisir comme thème ordinaire");
            // Les bordures dorées tournent sans aucun saut de lumière.
            foreach (var t in Theme.Vips)
            {
                float jump = 0;
                var was = t.Edge(new Vector2(Mathf.Cos(-Mathf.PI), Mathf.Sin(-Mathf.PI)), Vector2.one);
                for (int i = 1; i <= 720; i++) { float a = -Mathf.PI + i * Mathf.PI / 360; var c = t.Edge(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), Vector2.one); jump = Mathf.Max(jump, Mathf.Abs(c.grayscale - was.grayscale)); was = c; }
                Check(jump < 0.02f, $"{t.Name} : liseré continu, plus grand écart {jump:0.000}");
            }
            foreach (var t in Theme.Every.Append(Theme.Sombre))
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

        /// Mondes par langue, avec les mêmes attentes que web/serveur/essais/mondes.test.mjs.
        static void Mondes(string dir)
        {
            double now = 1_800_000_000;
            var m = new Monde(new Reserve(dir)) { Clock = () => now };
            var heard = new List<string>();
            m.Outbound += (pid, ev, d) => { if (ev == "chat") heard.Add(pid); };
            Obj Go(string pid, string a, params object[] kv) { now += 2; return Act(m, pid, a, kv); }
            Seance Enter(string pid, string name, string lang)
            {
                var s = m.Connect(pid);
                if (lang != "") Go(pid, "hello", "lang", lang);
                Check(Go(pid, "create_profile", "name", name, "look", Catalogue.DefaultLook()).B("ok"), "arrivée de " + name);
                Go(pid, "set_guided", "on", false);
                return s;
            }
            Check(string.Join(" ", Catalogue.Worlds) == "fr en es it ar ja" && Catalogue.Rooms.Count == 24, "six mondes de quatre lieux");
            foreach (var w in Catalogue.Worlds)
            {
                Check(Enter("a" + w, "Un " + w, w).Room == Catalogue.Local(w, "plaza"), "arrivée dans le monde " + w);
                Enter("b" + w, "Deux " + w, w);
            }
            foreach (var b in new[] { "plaza", "city", "cafe", "garden" })
            {
                foreach (var w in Catalogue.Worlds) foreach (var q in new[] { "a", "b" }) if (b != "plaza") Check(Go(q + w, "travel", "room", Catalogue.Local(w, b)).B("ok"), $"entrée {w} {b}");
                foreach (var w in Catalogue.Worlds)
                {
                    heard.Clear();
                    Go("a" + w, "chat", "text", "message " + w);
                    Check(string.Join(" ", heard.OrderBy(x => x)) == $"a{w} b{w}", $"tchat de {w} {b} séparé : {string.Join(" ", heard)}");
                }
            }
            var me = m.Sessions["aja"];
            Go("aja", "hello", "lang", "en");
            Check(me.Profile.S("world") == "ja", "le monde de départ ne change pas tout seul");
            Check(Go("aja", "set_world", "lang", "it").B("ok") && me.Profile.S("world") == "it", "monde de départ choisi");
            Check(!Go("aja", "set_world", "lang", "xx").B("ok") && !Go("aja", "hello", "lang", 3).B("ok") && Go("aja", "hello").B("ok"), "formes refusées et ancienne forme acceptée");
            Check(m.Connect("vieux").Profile.S("world") == "" && Enter("vieux", "Ancien", "").Room == "plaza", "ancien compte sur la place d'origine");
            var kept = Json.Write(new List<object> { me.Profile.I("coins"), me.Profile.I("iams"), me.Look, me.Profile.O("home"), me.Profile.O("vip") });
            foreach (var w in Catalogue.Worlds) foreach (var b in new[] { "plaza", "city", "cafe", "garden" }) Go("aja", "travel", "room", Catalogue.Local(w, b));
            Check(me.Room == "ja:garden" && Json.Write(new List<object> { me.Profile.I("coins"), me.Profile.I("iams"), me.Look, me.Profile.O("home"), me.Profile.O("vip") }) == kept, "compte unique dans tous les mondes");
            // Hors ligne, les habitants suivent.
            var alone = new Monde(new Reserve(dir + "-2")) { Clock = () => now };
            var bots = new Habitants(alone);
            alone.Connect("moi");
            now += 5; Act(alone, "moi", "hello", "lang", "es"); now += 5;
            Act(alone, "moi", "create_profile", "name", "Moi", "look", Catalogue.DefaultLook());
            foreach (var w in new[] { "es", "ja", "fr" })
            {
                if (alone.Sessions["moi"].Room != Catalogue.Local(w, "plaza")) { now += 5; Act(alone, "moi", "travel", "room", Catalogue.Local(w, "plaza")); }
                bots.Tick(0.1);
                Check(alone.Sessions.Values.Where(x => x.Bot).All(x => Catalogue.World(x.Room) == w), "habitants présents dans le monde " + w);
            }
        }

        /// Mêmes cas que l'essai du serveur : les deux filtres répondent pareil dans les six langues.
        static void FilterCases()
        {
            var c = Json.Parse(File.ReadAllText("web/serveur/essais/filtre-cas.json")) as Obj;
            foreach (string t in c.L("ok")) Check(FiltreChat.Check(t) == ("ok", t), "langues, autorisé : " + t);
            foreach (string t in c.L("refuse")) Check(FiltreChat.Check(t).verdict == "refuse", "langues, refusé : " + t);
            foreach (string t in c.L("pii")) Check(FiltreChat.Check(t).verdict == "pii", "langues, infos perso : " + t);
            foreach (List<object> p in c.L("masque")) Check(FiltreChat.Check((string)p[0]) == ("ok", (string)p[1]), "langues, masqué : " + p[0]);
            foreach (string t in c.L("noms")) Check(FiltreChat.CheckName(t) == "", "langues, pseudo : " + t);
            foreach (string t in c.L("noms_refuses")) Check(FiltreChat.CheckName(t) != "", "langues, pseudo refusé : " + t);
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

        static void Hub()
        {
            ModeleHub M(bool mine, bool shared, string avatar, bool adult = false) => new ModeleHub { Mine = mine, Shared = shared, AsAvatar = avatar, Adult = adult };
            Check(M(true, false, "ng").Refusal == "", "hub : son propre avatar, même privé");
            Check(M(false, true, "ok").Refusal == "", "hub : avatar partagé et permis");
            Check(M(false, true, "ng").Refusal != "", "hub : usage comme avatar interdit");
            Check(M(false, true, "").Refusal != "", "hub : permission non précisée");
            Check(M(false, false, "ok").Refusal != "", "hub : avatar non partagé");
            Check(M(true, true, "ok", true).Refusal != "" && M(false, true, "ok", true).Refusal != "", "hub : limite d'âge");
            const string back = "yamworld://vroidhub";
            Check(VroidHub.CodeFrom(back + "?code=a%2Bb&state=s1", back, "s1") == "a+b", "hub : lien de retour");
            Check(VroidHub.CodeFrom(back + "/?state=s1&code=ab#x", back, "s1") == "ab", "hub : lien de retour avec barre");
            foreach (var bad in new[] { back + "?code=ab&state=s2", back + "?code=ab", "autre://vroidhub?code=ab&state=s1", back + "x?code=ab&state=s1", back, "", null }) Check(VroidHub.CodeFrom(bad, back, "s1") == "", "hub : lien refusé " + bad);
            Check(VroidHub.CodeFrom(back + "?code=ab&state=", back, "") == "", "hub : demande sans état refusée");
            Check(VroidHub.Is("vroidhub:12") && !VroidHub.Is("C:/vroidhub/12.vrm") && !VroidHub.Is("") && !VroidHub.Is(null), "hub : chemins");
            Check(Penderie.LoadStyle("vroidhub:12").O("look").Count == 0 && Penderie.SaveStyle("vroidhub:12", Penderie.Empty()), "hub : jamais retouché");
            Check(SdkVroid.Wanted("Assets/VRoidSDK/Bin/a.dll") && !SdkVroid.Wanted("Assets/VRoidSDK/Bin/../../b.cs") && !SdkVroid.Wanted("Assets/YAM/a.cs") && !SdkVroid.Wanted("Assets/VRoidSDK/Examples/a.cs") && !SdkVroid.Wanted("Assets/VRoidSDK/Plugins/Pixiv/VroidSdk/ModelLoader.cs"), "hub : fichiers du SDK installés");
        }

        static void EditorChecks()
        {
            var raw = (Obj)Json.Parse("{\"bones\":{\"height\":9.9,\"head\":0.2,\"eye_gap\":1.5,\"unknown\":3},\"shapes\":{\"Joy\":1.8,\"MTH_A\":-0.5,\"EYE_Close\":0.65,\"\":0.5},\"tones\":{\"skin_light\":2.0,\"skin_warm\":-9.0,\"lip_hue\":99,\"lip_strength\":0.7,\"brow_hue\":-5,\"eye_hue\":2}}");
            var clean = EditeurAvatar.CleanEditor(raw);
            Check(Mathf.Approximately((float)clean.O("bones").F("height"), 1.20f), "éditeur : taille bornée au max");
            Check(Mathf.Approximately((float)clean.O("bones").F("head"), 0.82f), "éditeur : tête bornée au min");
            Check(Mathf.Approximately((float)clean.O("bones").F("eye_gap"), 0.012f), "éditeur : écartement borné");
            Check(!clean.O("bones").ContainsKey("unknown"), "éditeur : os inconnu ignoré");
            Check(Mathf.Approximately((float)clean.O("shapes").F("Joy"), 1f) && !clean.O("shapes").ContainsKey("MTH_A") && Mathf.Approximately((float)clean.O("shapes").F("EYE_Close"), 0.65f) && !clean.O("shapes").ContainsKey(""), "éditeur : BlendShapes bornés et nettoyés");
            Check(Mathf.Approximately((float)clean.O("tones").F("skin_light"), 0.35f) && Mathf.Approximately((float)clean.O("tones").F("skin_warm"), -0.30f), "éditeur : teintes bornées");
            Check(clean.O("tones").I("lip_hue") == EditeurAvatar.LipColors.Length - 1 && !clean.O("tones").ContainsKey("brow_hue") && clean.O("tones").I("eye_hue") == 2, "éditeur : index de teintes bornés");
            Check(EditeurAvatar.IsDefault(EditeurAvatar.EmptyEditor()) && !EditeurAvatar.IsDefault(clean), "éditeur : détection valeur par défaut");
            Check(!EditeurAvatar.CanEdit(new Modele { Path_ = "vroidhub:42", Data = new Vrm() }, new Obj { ["author"] = true }), "éditeur : VRoid Hub toujours protégé");
            Check(!EditeurAvatar.CanEdit(new Modele { Path_ = "local.vrm", Data = new Vrm { Locked = true } }, new Obj { ["author"] = false }), "éditeur : VRM verrouillé protégé");
            Check(EditeurAvatar.CanEdit(new Modele { Path_ = "local.vrm", Data = new Vrm { Locked = true } }, new Obj { ["author"] = true }), "éditeur : VRM local autorisé par l'auteur");
            Check(Penderie.Empty().O("editor") != null && EditeurAvatar.IsDefault(Penderie.Empty().O("editor")), "éditeur : présent dans Penderie.Empty()");
            Check(EditeurAvatar.IsDefault(Penderie.LoadStyle("vroidhub:42").O("editor")), "éditeur : VRoid Hub vide au chargement");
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

        /// YAM Shop : cadeau, achats, doublons, sceau et comptes.
        static void Shop(string dir)
        {
            double t = _t;
            Monde Open() => new Monde(new Reserve(dir)) { Clock = () => t };
            var m = Open();
            var s = m.Connect("client");
            Is(Act(m, "client", "create_profile", "name", "Client", "look", Catalogue.DefaultLook()), "", "boutique : création");
            string Order() => Guid.NewGuid().ToString("N");
            Obj Buy(string item, string cur, int price, string order) => Act(m, "client", "shop_buy", "item", item, "cur", cur, "price", price, "order", order);
            int Yams() => s.Profile.I("coins");
            int Iams() => s.Profile.I("iams");
            Is(Act(m, "client", "shop_gift"), "", "cadeau du jour");
            Check(Yams() == 200, "50 YAMS reçus");
            Is(Act(m, "client", "shop_gift"), "gift_done", "un seul cadeau par jour");
            m.Disconnect("client"); m = Open(); s = m.Connect("client"); Act(m, "client", "hello");
            Is(Act(m, "client", "shop_gift"), "gift_done", "relancer ne redonne pas le cadeau");
            t += 86400;
            Is(Act(m, "client", "shop_gift"), "", "cadeau du lendemain");
            t -= 86400;
            Is(Act(m, "client", "shop_gift"), "gift_done", "reculer l'horloge ne redonne rien");
            t += 86400;
            Is(Act(m, "client", "shop_gift"), "gift_done", "ni la remettre à l'heure");
            Check(Yams() == 250, "250 YAMS : " + Yams());

            var o = Order();
            Is(Buy("street_hoodie", "", 1, o), "price_changed", "faux prix refusé");
            Is(Buy("street_hoodie", "euros", 130, o), "bad_request", "monnaie inconnue");
            Is(Buy("street_hoodie", "", 130, "x"), "bad_request", "numéro de commande faux");
            Is(Buy("street_tee", "", 0, o), "not_for_sale", "vêtement offert non vendu");
            Is(Buy("inconnu", "", 10, o), "not_for_sale", "article inconnu");
            Is(Act(m, "client", "set_look", "look", Catalogue.DefaultLook().With("top", "street_hoodie")), "bad_look", "article non acheté non porté");
            Is(Act(m, "client", "set_look", "look", Catalogue.DefaultLook().With("top", "street_tee")), "", "vêtement offert porté");
            Check(Yams() == 250, "aucun refus ne coûte");
            Is(Buy("street_hoodie", "", 130, o), "", "achat en YAMS");
            Is(Buy("street_hoodie", "", 130, o), "", "même commande répétée : acceptée sans effet");
            Is(Buy("street_hoodie", "", 130, Order()), "already_owned", "vêtement en double refusé");
            Check(Yams() == 120 && s.Profile.L("wear").Count(w => (string)w == "street_hoodie") == 1, "payé une seule fois");
            var chair = Catalogue.Furniture.First(f => ((Obj)f.Value).I("price") > 0).Key;
            int cost = Catalogue.Price(chair, "iams"), had = s.Profile.O("furniture").I(chair);
            Check(cost == Catalogue.Price(chair) * 10, "un YAMS vaut dix IAMS en boutique");
            o = Order();
            Is(Buy(chair, "iams", cost, o), "", "meuble en IAMS");
            Is(Buy(chair, "iams", cost, o), "", "double clic");
            Check(Iams() == 2500 - cost && Yams() == 120 && s.Profile.O("furniture").I(chair) == had + 1, "un seul meuble, un seul paiement");
            Is(Buy(chair, "", Catalogue.Price(chair), o), "bad_request", "commande réutilisée avec une autre monnaie");
            Is(Act(m, "client", "emote", "id", "dance_robot"), "move_locked", "danse non obtenue");
            Is(Buy("dance_robot", "iams", 900, Order()), "", "danse en IAMS");
            Is(Act(m, "client", "emote", "id", "dance_robot"), "", "danse obtenue");
            Is(Act(m, "client", "emote", "id", "dance_gangnam"), "", "les danses d'avant restent gratuites");
            Is(Buy("bmw_m8", "iams", 4000, Order()), "too_poor_iams", "IAMS insuffisants");
            Is(Buy("bugatti_chiron", "", 700, Order()), "too_poor", "YAMS insuffisants");
            s.Profile["coins"] = 900; Profil.OpenBooks(s.Profile);
            Is(Buy("vw_taos", "", 250, Order()), "", "véhicule acheté depuis la boutique");
            Check(s.Garage.O("cars").ContainsKey("vw_taos") && Yams() == 650, "véhicule au garage");

            // Tout est relu après une relance, et une commande déjà payée reste connue.
            o = Order();
            Is(Buy("cheer", "", 40, o), "", "geste acheté");
            m = Open(); s = m.Connect("client"); Act(m, "client", "hello"); // sans fermeture propre : l'achat était déjà écrit
            Check(Yams() == 610 && s.Profile.L("moves").Count == 2 && s.Garage.O("cars").ContainsKey("vw_taos") && s.Profile.L("wear").Contains("street_hoodie"), "achats et soldes relus");
            Is(Buy("cheer", "", 40, o), "", "commande connue après relance");
            Check(Yams() == 610 && !s.Altered, "rien de repayé, sauvegarde saine");

            // Solde changé en mémoire : rendu à sa valeur, trace gardée, aucune sanction.
            var proofs = Path.Combine(dir, "preuves.jsonl");
            Check(!File.Exists(proofs), "aucune trace pour une partie normale");
            s.Profile["coins"] = 999999;
            Is(Buy("bugatti_chiron", "", 700, Order()), "bad_books", "achat refusé avec un solde trafiqué");
            Check(Yams() == 610 && File.ReadAllLines(proofs).Length == 1, "solde corrigé et trace écrite");
            Is(Act(m, "client", "emote", "id", "wave"), "", "le joueur continue");
            m.SaveAll();

            // Fichier retouché à la main : mis de côté, dernière sauvegarde saine reprise.
            var file = Path.Combine(dir, "players", "client.json");
            File.WriteAllText(file, File.ReadAllText(file).Replace("610", "99610"));
            m = Open(); s = m.Connect("client");
            Check(s.Altered && Yams() < 1000 && s.Profile.L("wear").Contains("street_hoodie"), "sauvegarde saine reprise : " + Yams());
            Check(Directory.GetFiles(Path.Combine(dir, "players"), "client.suspect-*").Length == 1 && File.ReadAllLines(proofs).Length == 2, "fichier mis de côté et trace écrite");
            Check(Act(m, "client", "hello").O("data").S("notice") == "altered" && !Act(m, "client", "hello").O("data").ContainsKey("notice"), "joueur prévenu une fois");
            Is(Act(m, "client", "shop_gift"), "gift_done", "le cadeau du jour reste marqué");

            // Version 5, sans comptes ni sceau : reprise telle quelle.
            File.WriteAllText(Path.Combine(dir, "players", "avant.json"), Json.Write(new Obj { ["version"] = 5, ["name"] = "Avant", ["coins"] = 18, ["iams"] = 7 }));
            s = m.Connect("avant");
            Check(!s.Altered && Yams() == 18 && Iams() == 7 && Profil.Balanced(s.Profile), "ancienne sauvegarde : soldes intacts, aucun soupçon");
        }

        /// YVIP, calendriers, roue, missions, terrains, Explorer et concours : les mêmes essais que modules.test.mjs.
        static void Nouveaux(string dir)
        {
            const int J = 86400;
            double Date_(int y, int mo, int d, int h) => (new DateTime(y, mo, d, h, 0, 0, DateTimeKind.Utc) - DateTime.UnixEpoch).TotalSeconds;
            double t = Date_(2026, 12, 28, 10), luck = 0.5;
            string Order() => Guid.NewGuid().ToString("N");
            var seen = new List<(string pid, string ev, Obj d)>();
            Monde Open(string sub)
            {
                var w = new Monde(new Reserve(Path.Combine(dir, sub))) { Clock = () => t, Draw = () => luck };
                w.Outbound += (pid, ev, d) => seen.Add((pid, ev, d));
                return w;
            }
            Obj Go(Monde w, string pid, string action, params object[] kv) { t += 2; return w.Execute(pid, action, P(kv)); }
            Obj Yes(Monde w, string pid, string action, params object[] kv) { var r = Go(w, pid, action, kv); Is(r, "", "modules : " + action); return r.O("data") ?? new Obj(); }
            void No(Monde w, string pid, string error, string action, params object[] kv) => Is(Go(w, pid, action, kv), error, $"modules : {action} refusé, {error}");
            Seance Enter(Monde w, string pid, string name, int rich = 0)
            {
                var x = w.Connect(pid);
                Yes(w, pid, "create_profile", "name", name, "look", Catalogue.DefaultLook());
                if (rich > 0) { x.Profile["coins"] = x.Profile.I("coins") + rich; Profil.OpenBooks(x.Profile); }
                return x;
            }

            // Données.
            Check(Modules.Wheel.L("prizes").Cast<Obj>().Sum(x => x.I("weight")) == 100, "roue : cent chances");
            foreach (Obj season in Modules.Calendar.L("seasons"))
                foreach (string date in season.L("dates"))
                    Check(Modules.Calendars((DateTime.Parse(date + "T00:00:05Z").ToUniversalTime() - DateTime.UnixEpoch).TotalSeconds).Any(c => c.Id == season.S("id")), $"calendrier ouvert : {season.S("id")} {date}");

            // YVIP.
            var m = Open("vip");
            var a = Enter(m, "aline", "Aline", 1000);
            Enter(m, "basile", "Basile");
            No(m, "aline", "price_changed", "vip_buy", "days", 30, "price", 1, "order", Order());
            No(m, "aline", "bad_request", "vip_buy", "days", 2, "price", 1, "order", Order());
            No(m, "basile", "too_poor", "vip_buy", "days", 30, "price", 600, "order", Order());
            foreach (var theme in new[] { "or_verre", "rgb_or" }) No(m, "basile", "vip_only", "vip_style", "theme", theme, "bubble", "", "card", "");
            No(m, "aline", "vip_only", "shop_buy", "item", "vip_couronne", "cur", "", "price", 150, "order", Order());
            var o = Order();
            Yes(m, "aline", "vip_buy", "days", 7, "price", 200, "order", o);
            Check(Yes(m, "aline", "vip_buy", "days", 7, "price", 200, "order", o).B("again") && a.Profile.I("coins") == 950, "YVIP payé une seule fois : " + a.Profile.I("coins"));
            Yes(m, "aline", "vip_buy", "days", 1, "price", 40, "order", Order());
            Check(Math.Abs(a.Profile.O("vip").F("until") - t - 8 * J) < 20 && Modules.VipDays(a.Profile, t) == 8, "durées ajoutées : 8 jours");
            Check(seen.Any(e => e.pid == "basile" && e.ev == "vip" && e.d.B("vip")), "badge annoncé aux autres");
            Yes(m, "aline", "vip_style", "theme", "rgb_or", "bubble", "or", "card", "aurore");
            No(m, "aline", "bad_request", "vip_style", "theme", "verre", "bubble", "", "card", "");
            Yes(m, "aline", "shop_buy", "item", "vip_couronne", "cur", "", "price", 150, "order", Order());
            Check(m.PublicView(a).B("vip") && m.PublicView(a).S("bubble") == "or", "vue publique YVIP");
            Check(m.PublicView(a).S("role") == "yvip", "rôle YVIP");
            a.Profile["role"] = "admin";
            Check(m.PublicView(a).S("role") == "yvip" && m.Execute("aline", "hello", new Obj()).O("data").O("profile").S("role") == "yvip", "un rôle écrit dans le profil est ignoré");
            a.Profile.Remove("role");
            foreach (var act in new[] { "admin_don", "admin_journal", "admin_sanction", "admin_" }) Check(m.Execute("aline", act, new Obj()).S("error") == "admin_only", "hors ligne : " + act + " refusé");
            Check(m.Execute("aline", "chat", new Obj { ["text"] = "Bonjour", ["role"] = "admin" }).S("error") == "bad_request", "champ de rôle refusé dans le tchat");
            seen.Clear();
            t += 9 * J;
            m.Tick(10);
            Check(a.Profile.O("vip").S("theme") + a.Profile.O("vip").S("bubble") == "" && !m.PublicView(a).B("vip"), "expiration : retour au thème standard");
            Check(seen.Any(e => e.pid == "basile" && e.ev == "vip" && !e.d.B("vip")), "fin du badge annoncée");
            Check(a.Profile.L("wear").Contains("vip_couronne"), "achat gardé après l'expiration");
            No(m, "aline", "vip_only", "vip_style", "theme", "or_verre", "bubble", "", "card", "");
            Check(Profil.Balanced(a.Profile), "comptes YVIP justes");

            // Calendriers.
            t = Date_(2026, 12, 28, 10);
            m = Open("cal"); a = Enter(m, "aline", "Aline", 500);
            const string month = "mois-2026-12", winter = "hiver-2026-12-21";
            Check(string.Join(" ", Modules.Calendars(t).Select(c => c.Key)) == month + " " + winter, "deux calendriers ouverts");
            Yes(m, "aline", "calendar_path", "cal", month, "path", "iams");
            int iams = a.Profile.I("iams");
            var got = Yes(m, "aline", "calendar_open", "cal", month, "box", 27, "vip", false).O("got");
            Check(got.I("iams") > 0 && a.Profile.I("iams") == iams + got.I("iams"), "case ouverte et créditée");
            No(m, "aline", "already_open", "calendar_open", "cal", month, "box", 27, "vip", false);
            No(m, "aline", "not_yet", "calendar_open", "cal", month, "box", 28, "vip", false);
            No(m, "aline", "bad_request", "calendar_open", "cal", month, "box", 31, "vip", false);
            No(m, "aline", "calendar_over", "calendar_open", "cal", "ete-2026-06-21", "box", 0, "vip", false);
            No(m, "aline", "path_locked", "calendar_path", "cal", month, "path", "yams");
            No(m, "aline", "vip_only", "calendar_open", "cal", winter, "box", 0, "vip", true);
            Yes(m, "aline", "vip_buy", "days", 7, "price", 200, "order", Order());
            Yes(m, "aline", "calendar_open", "cal", winter, "box", 0, "vip", true);
            t = Date_(2027, 1, 3, 12);
            Check(Yes(m, "aline", "calendar_open", "cal", winter, "box", 13, "vip", false).O("got").S("item") == "fete_lanterne" && a.Profile.O("furniture").I("fete_lanterne") == 1, "objet de saison reçu");
            t += J;
            No(m, "aline", "calendar_over", "calendar_open", "cal", winter, "box", 12, "vip", false);
            Check(Profil.Balanced(a.Profile), "comptes des calendriers justes");

            // Roue.
            t = Date_(2026, 12, 28, 10); luck = 0;
            m = Open("roue"); a = Enter(m, "aline", "Aline");
            Check(Yes(m, "aline", "wheel_spin").O("got").I("coins") == 5, "premier lot : 5 YAMS");
            No(m, "aline", "wheel_done", "wheel_spin");
            t += J; luck = 0.9999;
            Check(Yes(m, "aline", "wheel_spin").O("got").I("vip") == 1 && m.PublicView(a).B("vip"), "jour YVIP gagné");
            t -= J;
            No(m, "aline", "wheel_done", "wheel_spin");
            t = Date_(2027, 1, 2, 9); luck = 0;
            Check(Yes(m, "aline", "wheel_spin").O("got").I("coins") == 10, "week-end doublé");
            a.Profile.L("wear").Add("head_beret"); t += 3 * J; luck = 0.955;
            Check(Yes(m, "aline", "wheel_spin").O("got").I("coins") == 30, "accessoire déjà possédé : des YAMS");
            var hits = new int[Modules.Wheel.L("prizes").Count];
            for (int i = 0; i < 100; i++) { a.Profile.L("spins").Clear(); luck = (i + 0.5) / 100; t += 60; hits[Go(m, "aline", "wheel_spin").O("data").I("prize")]++; }
            Check(hits.SequenceEqual(Modules.Wheel.L("prizes").Cast<Obj>().Select(x => x.I("weight"))), "chances affichées respectées : " + string.Join(" ", hits));
            Check(Profil.Balanced(a.Profile), "comptes de la roue justes");

            // Missions.
            t = Date_(2026, 12, 28, 10); luck = 0.5;
            m = Open("missions"); a = Enter(m, "aline", "Aline");
            int N(string id) => a.Profile.O("missions").L("active").Cast<Obj>().FirstOrDefault(x => x.S("id") == id)?.I("n") ?? -1;
            Yes(m, "aline", "mission_start", "id", "aide");
            No(m, "aline", "bad_request", "mission_start", "id", "aide");
            No(m, "aline", "vip_only", "mission_start", "id", "gala");
            Yes(m, "aline", "emote", "id", "hello");
            Yes(m, "aline", "emote", "id", "wave");
            Check(N("aide") == 1, "un seul salut compté par lieu");
            foreach (var room in new[] { "cafe", "garden", "city" }) { Yes(m, "aline", "travel", "room", room); Yes(m, "aline", "emote", "id", "hello"); }
            Check(N("aide") == 4, "quatre lieux salués");
            No(m, "aline", "mission_wait", "mission_claim", "id", "aide");
            t += 600;
            int coins = a.Profile.I("coins");
            Yes(m, "aline", "mission_claim", "id", "aide");
            Check(a.Profile.I("coins") == coins + 10, "mission payée");
            No(m, "aline", "bad_request", "mission_claim", "id", "aide");
            No(m, "aline", "mission_done", "mission_start", "id", "aide");
            Yes(m, "aline", "travel", "room", "plaza");
            Yes(m, "aline", "mission_start", "id", "promenade");
            Check(m.PublicView(a).B("pet"), "Yamou accompagne");
            for (int i = 0; i < 3; i++) Yes(m, "aline", "move", "x", i % 2 == 1 ? 10 : 1, "y", 6);
            Check(N("promenade") <= 24, "seules les cases parcourues comptent : " + N("promenade"));
            for (int i = 0; i < 12; i++) { t += 8; Yes(m, "aline", "move", "x", i % 2 == 1 ? 10 : 1, "y", 6); }
            Check(N("promenade") == 60, "promenade terminée : " + N("promenade"));
            Yes(m, "aline", "mission_start", "id", "tenue");
            Yes(m, "aline", "mission_start", "id", "photo");
            No(m, "aline", "mission_busy", "mission_start", "id", "jeux");
            Yes(m, "aline", "mission_drop", "id", "photo");
            Yes(m, "aline", "set_look", "look", a.Profile.O("look").Copy().With("top_color", 5).With("bottom_color", 6).With("hair_color", 3).With("skin", 4));
            Check(N("tenue") == 4, "tenue créée");
            Yes(m, "aline", "mission_start", "id", "fete");
            Yes(m, "aline", "travel", "room", "home");
            Yes(m, "aline", "emote", "id", "dance");
            m.Tick(10);
            Check(N("fete") == 0, "pas de fête sans musique");
            a.Profile.O("furniture")["jukebox"] = 1;
            Yes(m, "aline", "home_place", "item", "jukebox", "x", 5, "y", 7, "rot", 0);
            for (int i = 0; i < 18; i++) m.Tick(10);
            Check(N("fete") == 180, "fête terminée : " + N("fete"));

            // Terrains.
            m = Open("terrains"); a = Enter(m, "aline", "Aline", 2000); Enter(m, "basile", "Basile");
            No(m, "aline", "price_changed", "land_buy", "land", "terrain_villa", "cur", "", "price", 5, "order", Order());
            o = Order();
            var lot = Yes(m, "aline", "land_buy", "land", "terrain_villa", "cur", "", "price", 600, "order", o).S("id");
            Check(lot == "home:aline:1" && Yes(m, "aline", "land_buy", "land", "terrain_villa", "cur", "", "price", 600, "order", o).B("again") && a.Profile.L("lots").Count == 1, "terrain acheté une seule fois");
            var room_ = Yes(m, "aline", "travel", "room", lot).O("room");
            Check(room_.O("home").I("w") == 11 && room_.S("owner") == "aline" && room_.S("name") == "Terrain Villa", "terrain visité");
            Yes(m, "aline", "home_place", "item", "chaise", "x", 9, "y", 9, "rot", 0);
            Check(a.Profile.O("home").L("items").Count == 4, "la maison d'origine ne change pas");
            Yes(m, "basile", "travel", "room", lot);
            No(m, "aline", "bad_request", "home_size", "w", 15, "h", 8);
            No(m, "aline", "size_items", "home_size", "w", 8, "h", 8);
            seen.Clear();
            Yes(m, "aline", "home_size", "w", 14, "h", 10);
            Check(seen.Any(e => e.pid == "basile" && e.ev == "room" && e.d.O("room").O("home").I("w") == 14) && m.Rooms[lot].Spawn == new Vector2Int(13, 5), "agrandi pour tout le monde");
            Check(!Maison.CanPlace((Obj)a.Profile.L("lots")[0], "plante", 13, 5, 0), "la porte reste libre");
            No(m, "aline", "guided", "home_name", "name", "Ma belle villa", "kind", "fete");
            Yes(m, "aline", "home_name", "name", "La grande salle", "kind", "fete");
            Yes(m, "aline", "set_guided", "on", false);
            Yes(m, "aline", "home_name", "name", "Ma belle villa", "kind", "fete");
            No(m, "aline", "vip_only", "home_style", "floor", 7, "wall", 0);
            Yes(m, "aline", "travel", "room", "home");
            No(m, "aline", "bad_request", "home_size", "w", 12, "h", 9);
            Yes(m, "aline", "land_buy", "land", "extension", "cur", "", "price", 300, "order", Order());
            Yes(m, "aline", "home_size", "w", 12, "h", 12);
            m.SaveAll(); m = Open("terrains"); a = m.Connect("aline");
            Check(!a.Altered && a.Profile.O("home").I("w") == 12 && ((Obj)a.Profile.L("lots")[0]).I("w") == 14 && ((Obj)a.Profile.L("lots")[0]).S("name") == "Ma belle villa", "terrains relus après une relance");

            // Ancien profil et profil abîmé.
            var old = Profil.Create("aline");
            foreach (var k in new[] { "vip", "lots", "spins", "calendars", "missions", "favs", "recent", "contest", "bigger" }) old.Remove(k);
            foreach (var k in new[] { "w", "h", "name", "kind", "made" }) old.O("home").Remove(k);
            old = Profil.Sanitize(old.With("version", 6).With("name", "Aline"), "aline");
            Check(old.O("home").I("w") == 9 && old.O("home").L("items").Count == 4 && old.O("vip").I("until") == 0 && old.I("version") == 7, "profil v6 repris");
            var bad = Profil.Sanitize((Obj)Json.Parse("{\"vip\":{\"until\":\"x\",\"theme\":\"pirate\"},\"lots\":[{\"land\":\"extension\",\"id\":1},{\"land\":\"terrain_villa\",\"id\":1,\"w\":99,\"items\":[{\"item\":\"lit\",\"x\":50,\"y\":1,\"rot\":0}]},3],\"missions\":{\"active\":[{\"id\":\"rien\"},{\"id\":\"jeux\",\"n\":99}]},\"spins\":[\"a\",3,3],\"calendars\":{\"x\":4},\"favs\":[1,\"plaza\"],\"recent\":[{}]}"), "aline");
            Check(bad.O("vip").S("theme") == "" && bad.L("lots").Count == 1 && ((Obj)bad.L("lots")[0]).I("w") == 14 && ((Obj)bad.L("lots")[0]).L("items").Count == 0 && ((Obj)bad.O("missions").L("active")[0]).I("n") == 3 && bad.L("spins").Count == 1 && bad.L("favs").Count == 1, "profil abîmé réparé");
            Check(Modules.ReadPlace("home:../x").owner == "", "faux lieu refusé");

            // Explorer et concours.
            m = Open("explorer"); a = Enter(m, "aline", "Aline", 100); var b = Enter(m, "basile", "Basile");
            string List(string pid, string tab, string text = "") => string.Join(" ", Yes(m, pid, "explorer", "tab", tab, "text", text, "kind", "").L("places").Cast<Obj>().Select(e => e.S("id")));
            Check(List("aline", "miens") == "home:aline", "mes lieux");
            Check(List("aline", "populaires").Contains("home:basile"), "lieux populaires");
            Check(List("aline", "officiels").Split(' ').Length == 24, "quatre lieux officiels par monde");
            Check(List("aline", "recherche", "basile") == "home:basile" && List("aline", "recherche", "tubércule") == "cafe", "recherche sans accents");
            No(m, "aline", "bad_request", "explorer", "tab", "tout", "text", "", "kind", "");
            var view = Yes(m, "aline", "place_view", "id", "home:basile");
            Check(view.O("home").I("w") == 9 && view.L("items").Count == 4, "aperçu d'un lieu");
            Yes(m, "aline", "place_fav", "id", "home:basile", "on", true);
            Check(List("aline", "favoris") == "home:basile", "favori");
            foreach (var r in new[] { "home:basile", "plaza", "home:basile" }) Yes(m, "aline", "travel", "room", r);
            Check(m.Places["home:basile"].I("visits") == 1, "une visite par personne et par jour");
            Check(List("aline", "historique") == "home:basile plaza", "historique");
            No(m, "aline", "not_home", "contest_enter");
            Yes(m, "basile", "travel", "room", "home");
            No(m, "basile", "contest_items", "contest_enter");
            b.Profile.O("furniture")["plante"] = 9;
            for (int i = 0; i < 4; i++) Yes(m, "basile", "home_place", "item", "plante", "x", 0, "y", 4 + i, "rot", 0);
            Yes(m, "basile", "contest_enter");
            No(m, "basile", "contest_done", "contest_enter");
            No(m, "basile", "bad_request", "contest_vote", "id", "home:basile");
            Yes(m, "aline", "contest_vote", "id", "home:basile");
            No(m, "aline", "vote_twice", "contest_vote", "id", "home:basile");
            Yes(m, "basile", "home_open", "open", false);
            Check(List("aline", "favoris") == "", "lieu fermé : invisible");
            Yes(m, "basile", "home_open", "open", true);
            Yes(m, "basile", "block", "id", "aline");
            Check(a.Room == "plaza" && List("aline", "favoris") == "", "bloqué : dehors et invisible");
            No(m, "aline", "home_closed", "place_view", "id", "home:basile");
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
            int yams = a.Profile.I("coins"), iams = a.Profile.I("iams");
            for (int i = 0; i < 8; i++)
            {
                token = Act(m, "alice", "game_start", "game", "harvest").O("data").S("token");
                _t += 30;
                Is(Act(m, "alice", "game_finish", "token", token, "score", 50), "", "partie " + i);
            }
            Check(Catalogue.GamesCap == 200 && a.Profile.I("iams_today") == 200 && a.Profile.I("iams") == iams + 200, "plafond quotidien de 200 IAMS : " + (a.Profile.I("iams") - iams));
            Check(a.Profile.I("coins") == yams, "les mini-jeux ne donnent aucun YAMS");
            Check(a.Profile.L("ledger").Cast<Obj>().Where(l => l.S("cur") == "iams").Sum(l => l.I("delta")) == a.Profile.I("iams"), "le journal égale le solde d'IAMS");
            // Fusion : l'autorité rejoue la partie.
            {
                var small = new Fusion("essai");
                Array.Clear(small.Cells, 0, 16);
                (small.Cells[0], small.Cells[1], small.Cells[2], small.Cells[3]) = (1, 1, 2, 2);
                small.Push('g');
                Check(small.Cells[0] == 2 && small.Cells[1] == 3 && small.Score == 12, "fusion : chaque tuile ne fusionne qu'une fois par coup");
                Array.Clear(small.Cells, 0, 16);
                (small.Cells[0], small.Cells[4], small.Cells[8]) = (1, 1, 1);
                small.Push('b');
                Check(small.Cells[12] == 2 && small.Cells[8] == 1, "fusion : la paire la plus proche du bord d'abord");
                Array.Clear(small.Cells, 0, 16);
                small.Cells[0] = 1;
                Check(small.Push('g') == null && small.Cells.Count(c => c > 0) == 1, "fusion : un coup sans effet n'ajoute rien");
                for (int i = 0; i < 16; i++) small.Cells[i] = 1 + (i + i / 4) % 2;
                Check(small.Stuck, "fusion : grille bloquée reconnue");
                (small.Cells[14], small.Cells[15]) = (5, 5);
                Check(!small.Stuck, "fusion : une paire restante continue la partie");

                string moves = "";
                int won = 0;
                for (int k = 0; k < 30 && won < 2; k++)
                {
                    token = Act(m, "alice", "game_start", "game", "fusion").O("data").S("token");
                    moves = JoueurFusion.Solve(token);
                    bool ok = Fusion.Replay(token, moves).Won;
                    int y0 = a.Profile.I("coins"), i0 = a.Profile.I("iams");
                    if (ok && won == 0)
                    {
                        Is(Act(m, "alice", "fusion_finish", "token", token, "moves", moves), "bad_score", "fusion : partie trop rapide");
                        Check(a.Profile.I("coins") == y0, "fusion : rien payé");
                        token = Act(m, "alice", "game_start", "game", "fusion").O("data").S("token");
                        _t += 999;
                        Is(Act(m, "alice", "fusion_finish", "token", token, "moves", moves), "bad_score", "fusion : coups d'une autre partie refusés");
                        won++;
                        continue;
                    }
                    _t += 999;
                    Is(Act(m, "alice", "fusion_finish", "token", token, "moves", moves), "", "fusion : partie finie");
                    Check(a.Profile.I("coins") == y0 + (ok ? 5 : 0) && a.Profile.I("iams") == i0, ok ? "fusion : 2048 rapporte 5 YAMS, aucun IAMS" : "fusion : sans 2048, rien");
                    if (!ok) continue;
                    won++;
                    Is(Act(m, "alice", "fusion_finish", "token", token, "moves", moves), "bad_request", "fusion : payé une seule fois");
                }
                Check(won == 2, "fusion : parties gagnées par l'essai");
                Debug.Log($"YAM règles, fusion : {won} victoires en {moves.Length} coups");
            }
            var day = a.Profile.Copy();
            Profil.RollDay(day, _t + 86400);
            Check(day.I("iams_today") == 0 && day.I("iams") == a.Profile.I("iams"), "limite remise à zéro le lendemain, solde gardé");
            Check(Profil.Sanitize(a.Profile.Copy(), "alice").I("iams_today") == 200, "limite relue : relancer le jeu ne la remet pas à zéro");
            var four = Profil.Sanitize(new Obj { ["version"] = 4, ["name"] = "Quatre", ["coins"] = 18, ["iams"] = 2437, ["games_today"] = 200, ["gifts"] = new Obj { [Profil.Welcome] = 5.0 } }, "quatre");
            Check(four.I("coins") == 18 && four.I("iams") == 2437 && four.I("iams_today") == 0 && !Profil.Gift(four, _t), "sauvegarde v0.6 : soldes intacts, anciens gains en YAMS non comptés, pas de second cadeau");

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
            Is(Act(m, "bruno", "report", "id", "alice", "reason", "insultes", "msg", "999999"), "bad_request", "message inconnu");
            Check(m.Execute("bruno", "report", new Obj { ["id"] = "alice", ["reason"] = "insultes", ["msg"] = 1 }).S("error") == "bad_request", "numéro de message : du texte seulement");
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
            Profil.OpenBooks(a.Profile);
            Is(Act(m, "alice", "car_buy", "car", "bmw_m8"), "too_poor", "pas assez de yams");
            Is(Act(m, "alice", "car_try", "car", "bmw_m8"), "", "essai gratuit");
            Check(a.Car.B("test") && a.State == "drive" && !a.Garage.O("cars").ContainsKey("bmw_m8") && a.Profile.I("coins") == 399, "l'essai ne donne rien");
            Is(Act(m, "alice", "car_home"), "", "fin de l'essai");
            Check(a.CarId == "yamini" && a.State == "", "retour de sa voiture");
            AtDealer(m, a);
            a.Profile["coins"] = 450;
            Profil.OpenBooks(a.Profile);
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
        /// Hors ligne : les interactions amicales marchent avec les habitants, les romantiques n'existent pas.
        static void Duos(string dir)
        {
            double now = 0;
            var m = new Monde(new Reserve(dir)) { Clock = () => 1_800_000_000 + now };
            var bots = new Habitants(m);
            var seen = new HashSet<string>();
            m.Outbound += (pid, ev, d) => { if (pid == "local" && ev == "duo") seen.Add(d.S("kind")); };
            m.Connect("local");
            Check(m.Execute("local", "create_profile", P("name", "Lou", "look", Catalogue.DefaultLook())).B("ok"), "duo : profil");
            var s = m.Sessions["local"];
            var o = m.Sessions.Values.First(q => q.Bot && q.Room == s.Room);
            foreach (var k in Monde.Tender) Check(m.Execute("local", "duo", P("id", o.Pid, "kind", k)).S("error") == "duo_adult", "duo fermé hors ligne : " + k);
            Check(m.Execute("local", "duo", P("id", o.Pid, "kind", "autre")).S("error") == "bad_request", "duo inconnu");
            Check(m.Execute("local", "set_duos", P("mode", 0)).B("ok") && m.Execute("local", "duo", P("id", o.Pid, "kind", "calin")).S("error") == "duo_off", "invitations coupées");
            Check(!m.Execute("local", "set_duos", P("mode", 3)).B("ok") && m.Execute("local", "set_duos", P("mode", 2)).B("ok"), "réglage des invitations");
            foreach (var k in new[] { "calin", "danse" })
            {
                for (int i = 0; i < 300 && !seen.Contains(k); i++)
                {
                    now += 0.5;
                    (s.State, s.Path, s.Tile) = ("", new List<Vector2Int>(), o.Tile + Vector2Int.right);
                    if (i % 20 == 0 && m.Execute("local", "duo", P("id", o.Pid, "kind", k)).B("ok")) bots.Offered(o.Pid, "local", k);
                    bots.Tick(0.5f);
                }
                Check(seen.Contains(k), "duo avec un habitant : " + k);
            }
            // « Aider » hors ligne : mêmes règles que le serveur.
            var c = m.Sessions.Values.First(q => q.Bot && Monde.Manual(q.Look.S("chair")));
            m.Execute("local", "travel", P("room", c.Room));
            Check(m.Execute("local", "aide", P("id", m.Sessions.Values.First(q => q.Bot && q.Look.S("chair") == "").Pid)).S("error") != "", "aide : deux personnes debout");
            bool helped = false;
            m.Outbound += (pid, ev, d) => { if (pid == "local" && ev == "aide" && d.B("on")) helped = true; };
            for (int i = 0; i < 400 && !helped; i++)
            {
                now += 0.5;
                if (i % 20 == 0 && m.Execute("local", "aide", P("id", c.Pid)).B("ok")) bots.Offered(c.Pid, "local", "aide");
                bots.Tick(0.5f);
            }
            Check(helped && s.Aide != null && s.Aide.Push && s.Aide.Helper && c.Aide.Id == "local", "aide : habitant d'accord");
            var grid = m.Room(s.Room).Grid;
            int trips = 0;
            for (int i = 0; i < 60; i++)
            {
                if (m.Execute("local", "move", P("x", i * 7 % grid.Size.x, "y", i * 11 % grid.Size.y)).B("ok")) trips++;
                if (s.Aide == null || s.Tile == c.Tile || Mathf.Max(Mathf.Abs(s.Tile.x - c.Tile.x), Mathf.Abs(s.Tile.y - c.Tile.y)) != 1) { Check(false, "aide : ensemble au trajet " + i); break; }
                now += i % 3 == 0 ? 30 : 0.9;
            }
            Check(trips > 20, "aide : trajets à deux, " + trips);
            Check(m.Execute("local", "aide_stop", new Obj()).B("ok") && s.Aide == null && c.Aide == null, "aide : arrêt");
            // Fauteuil électrique : la personne assise conduit, l'habitant laisse conduire quand on le lui propose.
            Check(m.Execute("local", "aide_mode", P("on", 1)).S("error") == "bad_request", "conduite : pas sans aide");
            c.Look["chair"] = "chair_q4";
            helped = false;
            for (int i = 0; i < 400 && !helped; i++)
            {
                now += 0.5;
                if (i % 20 == 0 && m.Execute("local", "aide", P("id", c.Pid)).B("ok")) bots.Offered(c.Pid, "local", "aide");
                bots.Tick(0.5f);
            }
            Check(helped && s.Aide != null && !s.Aide.Push && !s.Aide.Drive, "conduite autonome d'abord");
            Check(m.Execute("local", "move", P("x", 3, "y", 3)).S("error") == "aide_drive", "conduite : pas sans accord");
            Check(m.Execute("local", "aide_mode", P("on", 1)).B("ok") && !s.Aide.Drive, "conduite : proposée");
            for (int i = 0; i < 40 && s.Aide?.Drive == false; i++) { now += 0.5; bots.Tick(0.5f); }
            Check(s.Aide?.Drive == true && c.Aide.Drive, "conduite : accordée par l'habitant");
            Check(m.Execute("local", "aide_mode", P("on", 0)).B("ok") && !s.Aide.Drive && !c.Aide.Drive, "conduite : rendue");
            m.Execute("local", "aide_stop", new Obj());
            foreach (var id in new[] { "ville", "sport", "royal", "cloud", "ichair" }) Check(Monde.Power("chair_" + id) == "manual" && Monde.Pushable("chair_" + id), "manuel : " + id);
            foreach (var id in new[] { "electrique", "rouge", "q4" }) Check(Monde.Power("chair_" + id) == "electric" && !Monde.Pushable("chair_" + id), "électrique : " + id);
            Check(Monde.Power("chair_epilot") == "hybrid" && Monde.Pushable("chair_epilot"), "hybride : epilot");
            Check(m.Execute("local", "set_access", P("mode", 3)).B("ok") && !m.Execute("local", "set_access", P("mode", 4)).B("ok"), "préférence de handicap");
            Check(Catalogue.CleanLook(Catalogue.DefaultLook().With("chair", "chair_ville").With("aid", "aid_canne"), new string[0]).S("aid") == "", "fauteuil et canne ne vont pas ensemble");
        }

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
                    var log = r.Value.Log.ToList();
                    int from = said.TryGetValue(r.Key, out var was) ? log.FindIndex(l => ReferenceEquals(l, was)) + 1 : 0;
                    foreach (var l in log.Skip(from))
                    {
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
            }
            Check(last.Count == Habitants.Names.Length && pause > 19, $"chacun parle, avec au moins 20 s de pause ({last.Count}, {pause:0.0})");
        }
    }
}
