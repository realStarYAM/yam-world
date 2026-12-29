using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Fenêtres du jeu.
    public partial class Hud
    {
        public Fenetre ShowWindow(string title, float width = 560, bool closable = true)
        {
            CloseWindow();
            Toggle("");
            var w = Window = new Fenetre(title, width, closable);
            w.Closed += () =>
            {
                if (Window == w) Window = null;
            };
            _windows.Add(w);
            return w;
        }

        public void CloseWindow() => Window?.Close();

        public void Open(string what)
        {
            if (World.Editing) StopEdit();
            switch (what)
            {
                case "map": MapWindow(); break;
                case "wardrobe": WardrobeWindow(); break;
                case "studio": StudioWindow(); break;
                case "home": HomeAction(); break;
                case "shop": ShopWindow(); break;
                case "furniture": ShopWindow("home"); break;
                case "games": GamesWindow(); break;
                case "events": EventsWindow(); break;
                case "dealer": DealerWindow(); break;
                case "garage": GarageWindow(); break;
                case "safety": SettingsWindow(); break;
                case "music": MusicWindow(); break;
                case "yamin": YaminWindow(); break;
                case "menu": MenuWindow(); break;
                case "yvip": VipWindow(); break;
                case "calendar": CalendarWindow(); break;
                case "wheel": WheelWindow(); break;
                case "missions": MissionsWindow(); break;
                case "explorer": ExplorerWindow(); break;
            }
        }

        public void CreatorWindow()
        {
            World.Decor();
            var w = ShowWindow("Créez votre personnage", 960, false);
            var form = new StudioMode(true);
            w.Body.Put(form);
            form.Done += async (look, name) =>
            {
                var res = await Partie.Act("create_profile", new Obj { ["name"] = name, ["look"] = look });
                if (!res.B("ok")) return;
                if (form.Access > 0) await Partie.Act("set_access", new Obj { ["mode"] = form.Access }, true);
                CloseWindow();
                Sons.Play("win");
                WelcomeWindow(res.O("data").O("gift"));
            };
        }

        /// Une monnaie offerte : la pièce en relief, le montant et le nom.
        static VisualElement Offered(string id, int amount, string title)
        {
            var text = Ui.Col(2, Ui.Label("+" + Ui.Count(amount), 26, 700, "centre"), Ui.Label(title, 16, 700, "centre"));
            text.style.justifyContent = Justify.Center;
            var coin = new Piece3D(id, Fenetre.Low ? 76 : 124);
            var card = Fenetre.Low ? Ui.Row(12, coin, text) : Ui.Col(2, coin, text);
            card.style.justifyContent = Justify.Center;
            card.name = "cadeau-" + id;
            card.AddToClassList("fond");
            card.style.flexGrow = 1;
            card.style.flexBasis = 0;
            return card;
        }

        /// `gift` n'existe que si l'autorité vient de créditer le cadeau.
        void WelcomeWindow(Obj gift)
        {
            var w = ShowWindow("Bienvenue, " + Langue.Brut(Partie.Profile.S("name")), 520);
            if (gift != null)
                w.Body.Put(Ui.Label("Votre cadeau de bienvenue", 18, 700, "centre"), Ui.Row(12, Offered("yams", gift.I("coins"), "YAMS"), Offered("iams", gift.I("iams"), "IAMS")));
            var go = Ui.Button("C'est parti", CloseWindow, true);
            if (Fenetre.Low) w.Body.Put(go); // petit écran : le bouton d'abord, l'aide défile dessous
            w.Body.Put(Ui.Para("Cliquez au sol pour marcher, deux fois pour courir, " + (Appareil.Mobile ? "un banc pour vous asseoir et une personne" : "sur un banc pour vous asseoir et sur une personne") + " pour interagir.", 16, ""),
                Ui.Para(Appareil.Mobile ? "Glissez un doigt pour déplacer la vue, écartez ou tournez deux doigts pour zoomer et la faire tourner. Les mêmes commandes sont en bas à droite." : "Glissez avec le bouton gauche pour déplacer la vue, avec le bouton droit pour la faire tourner. Les mêmes commandes sont en bas à droite."),
                Ui.Para("Les YAMS se gagnent à la fontaine, avec le cadeau quotidien de YAM Shop et dans les événements. Les IAMS se gagnent aux mini-jeux. Tout se gagne en jouant, il n'y a aucun achat en argent réel."),
                Partie.Offline ? Ui.Para("Vous jouez hors ligne : les habitants sont des personnages automatiques.") : null,
                Fenetre.Low ? null : go);
        }

        public void WardrobeWindow()
        {
            var w = ShowWindow("YAM Fashion Studio", 960);
            var form = new StudioMode(false);
            w.Body.Put(form);
            form.Done += async (look, _) =>
            {
                if (!(await Partie.Act("set_look", new Obj { ["look"] = look })).B("ok")) return;
                if (form.Access != Partie.Profile.I("access")) await Partie.Act("set_access", new Obj { ["mode"] = form.Access }, true);
                World.Me?.Dress((Partie.Profile.O("look") ?? look).Copy());
                World.Me?.Mine();
                CloseWindow();
                Toast("Tenue enregistrée");
            };
        }

        public void StudioWindow()
        {
            var w = ShowWindow("YAM Avatar Studio", 900);
            var s = new StudioAvatar(w);
            w.Body.Put(s);
            s.Finished += t => { CloseWindow(); Toast(t); };
        }

        // --- Carte ----------------------------------------------------------------------------------------

        public async void Travel(string room)
        {
            if (_leaving) return;
            _leaving = true;
            try { await Formes.Ahead(Lieu.Files(room)); } finally { _leaving = false; }
            var res = await Partie.Act("travel", new Obj { ["room"] = room });
            if (!res.B("ok") && res.S("error") != "already_there") return;
            CloseWindow();
            Sons.Play("pop");
        }

        bool _leaving;

        void MapWindow() => MapWindow(Partie.World);

        /// Tous les mondes se visitent librement. Chaque ville a son propre tchat, dans sa langue.
        void MapWindow(string world)
        {
            var w = ShowWindow("Où aller ?", 560);
            w.Body.Put(Worlds(world, MapWindow), Ui.Para($"Dans ce monde, on discute surtout en {Langue.Brut(Langue.Name(world))}. Chaque lieu a son propre tchat. Votre compte, vos amis, vos maisons et vos monnaies vous suivent partout.", 14));
            var dots = new Dictionary<string, string> { ["city"] = "5b6fa8", ["plaza"] = "ff8f4f", ["cafe"] = "7d4a9c", ["garden"] = "6fae5a" };
            foreach (var r in Catalogue.Rooms.Where(r => Catalogue.World(r.Key) == world))
                w.Body.Put(Line(new Ilot(Catalogue.Col(dots.TryGetValue(Catalogue.Base(r.Key), out var c) ? c : "bfa2d2")), ((Obj)r.Value).S("name"), ((Obj)r.Value).S("about"), Go(r.Key)));
            w.Body.Put(Line(new Ilot(Catalogue.Col("3d8f88")), "Ma maison", "Votre intérieur, à aménager comme vous voulez.", Go("home:" + Partie.Me)));
            foreach (Obj l in Partie.Profile.L("lots") ?? new List<object>()) w.Body.Put(Line(new Ilot(Catalogue.Col(Modules.Outdoor(l) ? "8cc46a" : "e8b06a")), PlaceName(l), $"{Modules.Lands.O(l.S("land")).S("name")}, {l.I("w")} cases sur {l.I("h")}.", Go(Modules.PlaceId(Partie.Me, l.I("id")))));
            w.Body.Put(Ui.Button("Découvrir d'autres lieux dans YAM Explorer", () => ExplorerWindow()));
        }

        Button Go(string id)
        {
            bool here = Partie.Room.S("id") == id;
            var b = here ? Ui.Button("Ici", null) : Ui.Button("Y aller", () => Travel(id), true);
            b.SetEnabled(!here);
            b.style.minWidth = 92;
            return b;
        }

        /// Choix d'un monde, chacun nommé dans sa propre langue.
        VisualElement Worlds(string world, System.Action<string> pick)
        {
            foreach (var l in Langue.All) Polices.Need(l.name);
            return Ui.Segments(Langue.All.Select(l => (l.id, Langue.Brut(l.name))), world, pick, 40, width: 96);
        }

        /// Petit morceau de terrain, dessiné comme les cases du jeu.
        class Ilot : VisualElement
        {
            public Ilot(Color col)
            {
                this.Size(52, 44).Ghost();
                style.flexShrink = 0;
                generateVisualContent += c =>
                {
                    var p = c.painter2D;
                    void Face(Color f, params float[] q)
                    {
                        p.fillColor = f;
                        p.BeginPath();
                        for (int i = 0; i < q.Length; i += 2) { var v = new Vector2(26 + q[i], 6 + q[i + 1]); if (i == 0) p.MoveTo(v); else p.LineTo(v); }
                        p.ClosePath();
                        p.Fill();
                    }
                    Color Shade(float k) => k > 0 ? Calc.Light(col, k) : Calc.Dark(col, -k);
                    foreach (var (x, y) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
                    {
                        float ox = (x - y) * 12, oy = (x + y) * 6;
                        Face(Shade((x + y) % 2 == 0 ? 0.12f : -0.04f), ox, oy, ox + 12, oy + 6, ox, oy + 12, ox - 12, oy + 6);
                    }
                    Face(Shade(-0.2f), -24, 12, 0, 24, 0, 32, -24, 20);
                    Face(Shade(-0.32f), 24, 12, 0, 24, 0, 32, 24, 20);
                };
            }
        }

        static VisualElement Line(VisualElement lead, string title, string about, VisualElement action)
        {
            var row = Ui.Row(14, lead, Ui.Col(1, Ui.Label(title, 17, 700), Ui.Para(about, 14)).Grow(), action);
            return row.Class("fond");
        }

        // --- Porte-monnaie -----------------------------------------------------------------------

        void WalletWindow()
        {
            var w = ShowWindow("Porte-monnaie", 460);
            var list = Ui.Col(4);
            foreach (Obj e in Enumerable.Reverse(Partie.Profile.L("ledger") ?? new List<object>()).Take(20))
                list.Put(Ui.Row(8, Ui.Label(e.S("why"), 15), Ui.Spacer(), Ui.Label((e.I("delta") > 0 ? "+" : "-") + Ui.Count(Mathf.Abs(e.I("delta"))), 15, 700, e.I("delta") > 0 ? "bon" : "mal"), new Icone(e.S("cur") == "iams" ? "iams" : "coin", 18), new VisualElement().Size(6)));
            w.Body.Put(Ui.Row(10, new Icone("coin", 38), Roles.Purse("", 26, " YAMS"), Ui.Spacer(), new Icone("iams", 38), Roles.Purse("iams", 26, " IAMS")),
                Ui.Para($"Les YAMS se gagnent à la fontaine, avec le cadeau du jour de YAM Shop, dans les événements et en atteignant 2048 dans Fusion. Les IAMS se gagnent aux autres mini-jeux : {Partie.Profile.I("iams_today")} sur {Catalogue.GamesCap} aujourd'hui. Aucune des deux monnaies ne s'achète ni ne s'échange contre de l'argent."), Ui.Scroll(list, 240));
        }

        void EventsWindow()
        {
            var w = ShowWindow("Agenda", 580);
            for (int i = 0; i < 3; i++)
            {
                var ev = i == 0 && Partie.WorldEvent.S("id") != "" ? Partie.WorldEvent : Catalogue.EventAt(Partie.Now + i * Catalogue.EventLength); // le premier peut avoir été lancé par l'administrateur
                var when = i == 0 ? "En cours, encore " + Left(ev.F("ends_at")) : "Dans " + Left(ev.F("ends_at") - Catalogue.EventLength);
                VisualElement go = null;
                if (i == 0) go = Ui.Button("Participer", () => { if (ev.S("id") == "double") GamesWindow(); else Travel(Catalogue.Local(Partie.World, ev.S("id") == "dance" ? "cafe" : "garden")); }, true);
                w.Body.Put(Line(new Icone("star", 30, "prune"), ev.S("name"), $"{when}. {ev.S("about")}", go));
            }
            w.Body.Put(Ui.Para($"Gagné aujourd'hui dans les événements : {Partie.Profile.I("event_today")} sur {Catalogue.EventCap} YAMS."));
        }

        // --- Mini-jeux ----------------------------------------------------------------------------------------

        void GamesWindow()
        {
            var w = ShowWindow("Mini-jeux", 580);
            foreach (var g in Catalogue.Games)
            {
                var id = g.Key;
                w.Body.Put(Line(new Icone("game", 32, "prune"), ((Obj)g.Value).S("name"), ((Obj)g.Value).S("about"), Ui.Button("Jouer", () => PlayGame(id), true)));
            }
            w.Body.Put(Ui.Row(8, new Icone("iams", 26), Ui.Para($"Gagné aujourd'hui : {Partie.Profile.I("iams_today")} sur {Catalogue.GamesCap} IAMS. Au-delà, vous pouvez continuer pour le plaisir.").Grow()));
        }

        async void PlayGame(string id)
        {
            var res = await Partie.Act("game_start", new Obj { ["game"] = id });
            if (!res.B("ok")) return;
            var token = res.O("data").S("token");
            float started = Time.realtimeSinceStartup;
            var w = ShowWindow(Catalogue.Games.O(id).S("name"), id == "harvest" ? 640 : 760);
            if (id == "fusion") { PlayFusion(w, token); return; }
            async void Over(int score)
            {
                // On reste sous le plafond de vitesse que l'autorité vérifie.
                int most = (int)((Time.realtimeSinceStartup - started) * Catalogue.Games.O(id).F("rate") * 0.97);
                var end = await Partie.Act("game_finish", new Obj { ["token"] = token, ["score"] = Math.Min(score, most) });
                if (Window != w) return;
                Sons.Play("win");
                GameOver(id, score, end);
            }
            w.Body.Put(id == "harvest" ? (VisualElement)new Recolte(Over) : new Memo(Over));
        }

        void PlayFusion(Fenetre w, string token)
        {
            Fusions game = null;
            Task<Obj> paid = null;
            Task<Obj> Finish() => paid ??= Partie.Act("fusion_finish", new Obj { ["token"] = token, ["moves"] = game.Moves.ToString() });
            async void Won()
            {
                Sons.Play("win");
                await Finish();
            }
            async void Over()
            {
                var end = await Finish();
                if (Window == w) GameOver("fusion", game.Rules.Score, end);
            }
            game = new Fusions(token, Mathf.Clamp(Full.y - 190, 230, 392), Won, Over);
            w.Body.Put(game);
        }

        void GameOver(string id, int score, Obj end)
        {
            var w = ShowWindow("Partie terminée", 420);
            w.Body.Put(Ui.Label("Score : " + score, 30, 700));
            if (id == "fusion")
            {
                int won = end.O("data")?.I("gain") ?? 0;
                w.Body.Put(won > 0 ? Ui.Row(8, new Icone("coin", 26), Ui.Label($"+{won} YAMS", 20, 700)) : Ui.Para("Atteignez la tuile 2048 pour gagner 5 YAMS."));
            }
            else if (end.B("ok"))
            {
                w.Body.Put(Ui.Row(8, new Icone("iams", 26), Ui.Label($"+{end.O("data").I("gain")} IAMS", 20, 700)));
                if (end.O("data").I("left") <= 0) w.Body.Put(Ui.Para($"Vous avez atteint la limite de {Catalogue.GamesCap} IAMS du jour. Elle repart à zéro demain."));
            }
            w.Body.Put(Ui.Row(10, Ui.Button("Rejouer", () => PlayGame(id), true), Ui.Button("Fermer", CloseWindow)));
        }

        // --- Personnes et sécurité --------------------------------------------------------------------------------

        void PersonWindow(string pid)
        {
            if (!World.People.TryGetValue(pid, out var p)) return;
            var who = Langue.Brut(p.Name);
            var w = ShowWindow(who, 600);
            var acts = Ui.Col(8,
                Picture("wave", "Saluer", () => { CloseWindow(); World.Greet(pid); }, true),
                Ui.Flow(8).Put(HelpButton(pid, p).Concat(DuoButtons(pid, p.Bot)).ToArray()),
                Partie.Offline || p.Bot ? null : Ui.Button("Profil YAMIN", () => YaminWindow("profil", pid)),
                Ui.Button("Visiter sa maison", () => Travel("home:" + pid)),
                Ui.Button("Signaler", () => ReportWindow(pid, who)),
                Ui.Button("Bloquer", () => BlockPerson(pid, who)),
                Roles.Admin && !p.Bot ? Danger("Bannir", () => BanPlayerWindow(pid, p.Name)) : null).Grow();
            var stage = new VisualElement().Class("fond");
            stage.style.paddingLeft = stage.style.paddingRight = stage.style.paddingTop = stage.style.paddingBottom = 4;
            var s = new Scene(170, 210);
            s.Avatar.SetLook(p.Look);
            stage.Add(s);
            w.Body.Put(Ui.Row(18, stage, acts));
            if (p.Bot) w.Body.Put(Ui.Para("Personnage automatique du mode hors ligne.", 14));
        }

        /// msg : numéro du message visé, ou zéro pour la personne.
        void ReportWindow(string pid, string who, int msg = 0, string said = "")
        {
            var w = ShowWindow("Signaler " + who, 460);
            if (msg > 0) w.Body.Put(Ui.Para("« " + said + " »", 15, "").Class("fond"));
            w.Body.Put(Ui.Para("Les derniers messages de la salle sont joints au signalement. La personne n'est pas prévenue."));
            foreach (var r in Catalogue.Reasons)
                w.Body.Put(Ui.Button((string)r.Value, async () => { if ((await Partie.Act("report", msg > 0 ? new Obj { ["id"] = pid, ["reason"] = r.Key, ["msg"] = msg.ToString() } : new Obj { ["id"] = pid, ["reason"] = r.Key })).B("ok")) AfterReport(pid, who); }));
        }

        void AfterReport(string pid, string who)
        {
            var w = ShowWindow("Signalement enregistré", 440);
            w.Body.Put(Ui.Para(Partie.Offline ? "Hors ligne, il est seulement conservé sur cet appareil." : "YAM Administration l'a reçu. Une personne va le lire : personne n'est banni automatiquement."),
                Ui.Para($"Voulez-vous aussi bloquer {who} ?", 16, ""),
                Ui.Row(10, Ui.Button("Bloquer", async () => { await Partie.Act("block", new Obj { ["id"] = pid }); CloseWindow(); }, true), Ui.Button("Non merci", CloseWindow)));
        }

        public void SettingsWindow(int tab = 0, bool vip = false)
        {
            var w = ShowWindow("Sécurité et réglages", 640);
            w.Body.Put(Ui.Segments(new[] { (0, "Sécurité"), (1, "Affichage"), (4, "Interface"), (7, "Langue"), (2, "Accessibilité"), (6, "YAM Camera"), (5, "Compte"), (3, "À propos") }, tab, i => SettingsWindow(i)));
            if (tab == 0) SafetyTab(w.Body);
            else if (tab == 1) DisplayTab(w.Body);
            else if (tab == 2) AccessTab(w.Body);
            else if (tab == 4) ThemeTab(w.Body, vip);
            else if (tab == 5) AccountTab(w.Body);
            else if (tab == 6) CameraTab(w.Body);
            else if (tab == 7) LanguageTab(w.Body);
            else AboutTab(w.Body);
        }

        /// Chaque langue est écrite dans sa propre écriture, pour être reconnue par ceux qui la lisent.
        static Pile Languages(Action after)
        {
            foreach (var l in Langue.All) Polices.Need(l.name);
            var row = Ui.Segments(Langue.All.Select(l => (l.id, Langue.Brut(l.name))), Langue.Id, async id => { await Jeu.Speak(id); after(); }, 44, width: 96);
            row.name = "langues";
            return row;
        }

        void LanguageTab(Pile body)
        {
            body.Put(Ui.Label("Langue de l'interface", 16, 700), Languages(() => Jeu.Ecran.SettingsWindow(7)),
                Ui.Para("Tout le jeu passe dans cette langue. Vos amis, votre maison, vos YAMS, vos IAMS et votre YVIP ne changent pas.", 14),
                Ui.Label("Monde de départ", 16, 700), Worlds(Partie.Profile.S("world") != "" ? Partie.Profile.S("world") : "fr", async id => { await Partie.Act("set_world", new Obj { ["lang"] = id }); if (Window != null) SettingsWindow(7); }),
                Ui.Para("Vous arrivez sur la place de ce monde à chaque connexion. Les autres mondes se visitent librement avec la carte.", 14));
        }

        void SafetyTab(Pile body)
        {
            if (!Partie.Offline) body.Put(Ui.Para(Partie.Quiet ? "Avant 16 ans, le tchat et les messages privés sont fermés. Les gestes, les jeux et les maisons restent ouverts." : "Le tchat est modéré, et vos messages privés sont réservés à vos amis.", 15, ""));
            body.Put(DuoChoice());
            body.Put(Switch("Chat guidé", "Seulement des phrases prêtes à l'emploi, à l'envoi comme à la réception.", Partie.Profile.B("guided"), on => _ = Partie.Act("set_guided", new Obj { ["on"] = on })),
                Switch("Maison ouverte aux visites", (HomeNow == Partie.Profile.O("home") ? "" : PlaceName(HomeNow) + " : ") + "les personnes bloquées ne peuvent jamais entrer.", HomeNow.B("open"), on => _ = Partie.Act("home_open", new Obj { ["open"] = on })),
                Ui.Label("Personnes bloquées", 16, 700));
            var list = Ui.Col(6);
            foreach (var b in Partie.Profile.O("blocked"))
                list.Put(Ui.Row(8, Ui.Label((string)b.Value), Ui.Spacer(), Ui.Button("Débloquer", async () => { await Partie.Act("unblock", new Obj { ["id"] = b.Key }); SettingsWindow(); })));
            if (Partie.Profile.O("blocked").Count == 0) list.Put(Ui.Para("Personne pour le moment. Cliquez sur quelqu'un pour le bloquer ou le signaler.", 14));
            body.Put(Ui.Scroll(list, 130));
        }

        static VisualElement Choice<T>(string title, string key, T now, params (T, string)[] options) =>
            Ui.Col(4, Ui.Label(title, 16, 700), Ui.Segments(options, now, v => Reglages.Put(key, v)));

        void DisplayTab(Pile body)
        {
            string S(string k) => Reglages.S(k);
            body.Put(Ui.Row(10, Ui.Col(0, Ui.Label("Thème", 16, 700), Ui.Para(Ui.T.Name, 14)).Grow(), Ui.Button("Choisir un thème", () => SettingsWindow(4))),
                Choice("Caméra", "camera", S("camera"), ("iso", "Isométrique"), ("third", "Troisième personne")),
                Choice("Moment du jour", "daytime", S("daytime"), ("cycle", "Cycle lent"), ("jour", "Jour"), ("soir", "Soir"), ("nuit", "Nuit")),
                Choice("Qualité graphique", "quality", S("quality"), new[] { ("auto", $"Auto ({Qualite.Label(Qualite.Detected)})") }.Concat(Qualite.Levels.Select((l, i) => (l, Qualite.Label(i)))).ToArray()),
                Choice("Images par seconde", "fps", Reglages.I("fps"), Appareil.Mobile ? new[] { (30, "30"), (60, "60"), (120, "120") } : new[] { (60, "60"), (120, "120"), (0, "Sans limite") }),
                Appareil.Mobile ? Pref("Économiser la batterie", "Passe à 30 images par seconde quand il reste 20 % de batterie ou moins.", "battery")
                    : Pref("Synchronisation verticale", "Évite les déchirures de l'image. Limite aussi les images par seconde à celles de l'écran.", "vsync"),
                Pref("Afficher les images par seconde", "En haut à gauche de l'écran.", "show_fps"));
        }

        void AccessTab(Pile body)
        {
            body.Put(Ui.Button("Mon avatar : handicap et équipements", AccessWindow), Choice("Taille des boutons et des textes", "scale", Reglages.F("scale"), (1.0, "Normale"), (1.15, "Grande"), (1.3, "Très grande")),
                Pref("Sans animations ni clignotements", "Coupe les mouvements du décor et des thèmes, les transitions et l'animation d'ouverture.", "calm"),
                Pref("Interface opaque", "Remplace les effets de verre par un fond uni.", "opaque"),
                Pref("Conduire sans maintenir", "Un clic accélère, un clic freine, et le volant reste où vous le laissez.", "drive_latch"),
                Pref("Toujours courir", "Un double-clic au sol fait aussi courir.", "run"),
                Switch("Sons", "Petits effets sonores, contacts cartoon compris.", !Reglages.B("muted"), on => Reglages.Put("muted", !on)),
                Pref("Musique", "Island Discovery le jour, Cozy Night Loop la nuit, et les titres du lecteur musical.", "music"),
                Ui.Button("Ouvrir le lecteur musical", MusicWindow),
                Ui.Slider("Volume musique", 0, 1, (float)Reglages.F("music_volume"), v => Reglages.Put("music_volume", System.Math.Round(v, 2))),
                Ui.Slider("Jingle d'ouverture", 0, 1, (float)Reglages.F("jingle"), v => Reglages.Put("jingle", System.Math.Round(v, 2))),
                Ui.Para(Appareil.Mobile ? "Tout le jeu se fait avec un seul doigt : chaque geste à deux doigts a son bouton. Gardez le doigt posé sur un bouton pour lire son nom. Pour écrire, touchez un champ : le clavier de votre appareil s'ouvre." : "Tout le jeu se fait à la souris. Pour écrire sans clavier, utilisez le clavier visuel de votre système.", 14));
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (!Appareil.Leger) body.Put(Ui.Button("Ouvrir le clavier visuel de Windows", () =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("osk.exe") { UseShellExecute = true }); }
                catch (System.Exception e) { Debug.LogWarning(e.Message); Toast("Ouvrez-le avec les touches Windows + Ctrl + O."); }
            }));
#endif
        }

        void AboutTab(Pile body)
        {
            body.Put(Ui.Label($"YAM World v{Application.version} — Unity Edition", 20, 700),
                Ui.Para($"Développé par YAMWORLD, avec Unity {Application.unityVersion}.", 16, ""),
                Ui.Para("Modèles 3D : Bugatti Mistral par VTDAT23, Porsche 911 GT3 RS par TEJAZ_GTR et Mac Pro par Andrey 3D (CC BY 4.0), Volkswagen Taos par Ddiaz Design (CC BY-NC-SA 4.0). Modifiés par YAMWORLD. Liens dans docs/CREDITS.md.", 13),
                Ui.Para($"Carte graphique : {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})"),
                Ui.Para("Tout se gagne en jouant : il n'y a aucun achat en argent réel."),
                Partie.Offline ? Ui.Para("Vous jouez hors ligne. Votre partie est enregistrée sur cet appareil.") : null);
        }

        static VisualElement Pref(string title, string about, string key) => Switch(title, about, Reglages.B(key), on => Reglages.Put(key, on));

        static VisualElement Switch(string title, string about, bool on, Action<bool> changed) =>
            Ui.Row(10, Ui.Col(0, Ui.Label(title, 16, 700), Ui.Para(about, 14)).Grow(), new Bascule(on, changed) { name = title });

        // --- Maison -------------------------------------------------------------------------------------------------

        async void HomeAction()
        {
            if (!Partie.AtHome)
            {
                if (!(await Partie.Act("travel", new Obj { ["room"] = "home" })).B("ok")) return;
                CloseWindow();
            }
            StartEdit();
        }

        void BuildEdit()
        {
            _editScroll = new ScrollView(ScrollViewMode.Horizontal) { verticalScrollerVisibility = ScrollerVisibility.Hidden, mouseWheelScrollSize = 90 };
            _editScroll.style.height = 114;
            _editScroll.Add(_editList);
            _editBar = Pin(new Verre(_editScroll, 28, 12, 0.62f), 16, bottom: 16);
            _editBar.Show(false);
        }

        void StartEdit()
        {
            World.SetEditing(true);
            _editBar.Show(true);
            _chatBar.Show(false);
            _logPanel.Show(false);
            FillEdit();
        }

        void StopEdit()
        {
            World.SetEditing(false);
            _editBar.Show(false);
            _chatBar.Show(true);
        }

        /// Le lieu que l'on aménage : celui où l'on se trouve s'il est à soi, sinon la maison.
        static Obj HomeNow { get { var (owner, n) = Modules.ReadPlace(Partie.Room.S("id")); return owner == Partie.Me && Modules.LotOf(Partie.Profile, n) is Obj lot ? lot : Partie.Profile.O("home"); } }
        static string PlaceName(Obj h) => h.S("name") != "" ? Langue.Brut(h.S("name")) : "Chez " + Langue.Brut(Partie.Profile.S("name"));

        /// Le lieu est redessiné après un changement de dimensions : l'aménagement reprend ensuite.
        bool _goOn;

        /// Longueur et largeur du lieu, avec son plan.
        void SizeWindow()
        {
            var home = HomeNow;
            int least = Modules.M.I("HOME_MIN"), most = Modules.MaxSize(Partie.Profile, home), a = home.I("w"), b = home.I("h");
            var w = ShowWindow("Dimensions : " + PlaceName(home), 620);
            var pic = new VisualElement().Size(Fenetre.Low ? 210 : 270, Fenetre.Low ? 130 : 180);
            pic.style.flexShrink = 0;
            var side = Ui.Col(10).Grow();
            void Fill()
            {
                pic.Clear();
                pic.Add(new Plan(a, b, home.I("floor"), home.I("wall"), Modules.Outdoor(home)).Stretch());
                side.Clear();
                VisualElement Step(string text, int now, Action<int> set)
                {
                    var less = Ui.IconButton("minus", "Réduire : " + text, () => { set(now - 1); Fill(); }, "", 18);
                    var plus = Ui.IconButton("plus", "Agrandir : " + text, () => { set(now + 1); Fill(); }, "", 18);
                    less.SetEnabled(now > least);
                    plus.SetEnabled(now < most);
                    var l = Ui.Label($"{now} cases", 17, 700, "centre").Size(84);
                    return Ui.Row(8, Ui.Label(text, 15, 600).Size(80), less, l, plus);
                }
                var ok = Ui.Button("Appliquer", async () => { _goOn = World.Editing; if (!(await Partie.Act("home_size", new Obj { ["w"] = a, ["h"] = b })).B("ok")) { _goOn = false; return; } if (Window == w) CloseWindow(); Toast($"Nouvelles dimensions : {a} sur {b}"); }, true);
                ok.SetEnabled(a != home.I("w") || b != home.I("h"));
                side.Put(Step("Largeur", a, v => a = v), Step("Longueur", b, v => b = v), Ui.Para($"De {least} à {most} cases. Les meubles qui dépasseraient doivent d'abord être rangés.", 14), ok);
                if (home == Partie.Profile.O("home") && !Partie.Profile.B("bigger")) side.Put(Ui.Button("Agrandir ma maison", () => LandWindow("extension")));
            }
            Fill();
            w.Body.Put(Ui.Row(16, pic, side));
        }

        /// Le titre du lieu suit son nouveau nom.
        void Rename() { if (Partie.AtHome) _place.Words(PlaceName(HomeNow)); }

        /// Nom, catégorie et ouverture du lieu, tels que YAM Explorer les montre.
        void NameWindow()
        {
            var home = HomeNow;
            string name = home.S("name"), kind = home.S("kind", "maison");
            var w = ShowWindow("Nom et catégorie", 600);
            async void Save(string t, string k) { if ((await Partie.Act("home_name", new Obj { ["name"] = t, ["kind"] = k })).B("ok")) { (name, kind) = (t, k); Rename(); Toast("Lieu enregistré"); if (Window == w) NameWindow(); } }
            w.Body.Put(Ui.Label(PlaceName(home), 20, 700));
            if (Partie.Profile.B("guided") || Partie.Quiet) w.Body.Put(Ui.Para(Partie.Quiet ? "Choisissez un nom tout prêt." : "Le chat guidé est actif : choisissez un nom tout prêt."), Ui.Segments(Modules.M.L("PLACE_NAMES").Cast<string>().Select(t => (t, t)).Prepend(("", "Chez " + Langue.Brut(Partie.Profile.S("name")))), name, t => Save(t, kind), 38));
            else
            {
                var f = Ui.Field("Nom du lieu", 24, null).Grow();
                f.value = name;
                w.Body.Put(Ui.Row(6, f, Ui.Button("Enregistrer", () => Save(f.value.Trim(), kind), true)), Ui.Para("De 3 à 24 caractères, sans information personnelle. Vide : « Chez " + Langue.Brut(Partie.Profile.S("name")) + " ».", 14));
            }
            w.Body.Put(Ui.Label("Catégorie dans YAM Explorer", 16, 700), Ui.Segments(Modules.M.O("PLACE_KINDS").Select(e => (e.Key, (string)e.Value)), kind, k => Save(name, k), 38),
                Switch("Ouvert aux visites", "Fermé, le lieu disparaît de YAM Explorer pour les autres.", home.B("open"), on => _ = Partie.Act("home_open", new Obj { ["open"] = on })));
        }

        void FillEdit()
        {
            _editList.Clear();
            var home = HomeNow;
            _editList.Put(Ui.Col(6, Ui.Button("Terminer", StopEdit, true), Ui.IconButton("shop", "Acheter des meubles", () => Open("furniture"), "", 20)),
                Ui.Col(6, Ui.Button("Sol : " + ((Obj)Catalogue.Floors[home.I("floor")]).S("name"), () => Style(1, 0)), Modules.Outdoor(home) ? null : Ui.Button("Mur : " + ((Obj)Catalogue.Walls[home.I("wall")]).S("name"), () => Style(0, 1))),
                Ui.Col(6, Ui.Button($"Dimensions : {home.I("w")} x {home.I("h")}", SizeWindow), Ui.Button("Nom et catégorie", NameWindow)));
            var stock = Partie.Profile.O("furniture");
            foreach (var f in stock)
            {
                var id = f.Key;
                var b = Ui.Button("", () => { World.StartGhost(id); ShowEditItem(-1, id); }).Class("carte").Size(104, 98);
                b.Hint("Placer : " + Catalogue.Thing(id).S("name"));
                b.Add(Ui.Col(2, Apercu.Furniture(id, 90, 64), Ui.Label($"{Catalogue.Thing(id).S("name")} x{f.Value}", 12, 600, "centre").Class("une-ligne")).Ghost());
                _editList.Put(b);
            }
            _editList.Put(Ui.Para((stock.Count == 0 ? "Réserve vide. " : "") + "Cliquez sur un meuble de la pièce pour le déplacer.", 14).Size(170));
        }

        void ShowEditItem(int uid, string item)
        {
            _editList.Clear();
            _editList.Put(Apercu.Furniture(item, 110, 96), Ui.Col(2, Ui.Label(Catalogue.Thing(item).S("name"), 17, 700), Ui.Para("Cliquez dans la pièce pour poser. Le bouton Tourner change l'orientation.", 14)).Size(250),
                Ui.IconButton("rotate", "Tourner", World.RotateGhost, "Tourner"),
                uid < 0 ? null : Ui.IconButton("box", "Remettre dans la réserve", async () =>
                {
                    World.CancelGhost();
                    await Partie.Act("home_store", new Obj { ["uid"] = uid });
                    FillEdit();
                }, "Ranger"),
                Ui.IconButton("close", "Annuler", () => { World.CancelGhost(); FillEdit(); }, "Annuler"));
        }

        async void Style(int floor, int wall)
        {
            var h = HomeNow;
            // Le style suivant. Ceux du YVIP sont passés quand on n'est pas membre.
            int Next(List<object> l, int now, int step) { if (step == 0) return now; do now = (now + 1) % l.Count; while (((Obj)l[now]).B("vip") && !Yvip.On); return now; }
            if ((await Partie.Act("home_style", new Obj { ["floor"] = Next(Catalogue.Floors, h.I("floor"), floor), ["wall"] = Next(Catalogue.Walls, h.I("wall"), wall) })).B("ok")) FillEdit();
        }
    }
}
