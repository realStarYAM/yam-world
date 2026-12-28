using System;
using System.Collections.Generic;
using System.Linq;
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
                case "games": GamesWindow(); break;
                case "events": EventsWindow(); break;
                case "dealer": DealerWindow(); break;
                case "garage": GarageWindow(); break;
                case "safety": SettingsWindow(); break;
                case "music": MusicWindow(); break;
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
            var w = ShowWindow("Bienvenue, " + Partie.Profile.S("name"), 520);
            if (gift != null)
                w.Body.Put(Ui.Label("Votre cadeau de bienvenue", 18, 700, "centre"), Ui.Row(12, Offered("yams", gift.I("coins"), "YAMS"), Offered("iams", gift.I("iams"), "IAMS")));
            var go = Ui.Button("C'est parti", CloseWindow, true);
            if (Fenetre.Low) w.Body.Put(go); // petit écran : le bouton d'abord, l'aide défile dessous
            w.Body.Put(Ui.Para("Cliquez au sol pour marcher, deux fois pour courir, " + (Appareil.Mobile ? "un banc pour vous asseoir et une personne" : "sur un banc pour vous asseoir et sur une personne") + " pour interagir.", 16, ""),
                Ui.Para(Appareil.Mobile ? "Glissez un doigt pour déplacer la vue, écartez ou tournez deux doigts pour zoomer et la faire tourner. Les mêmes commandes sont en bas à droite." : "Glissez avec le bouton gauche pour déplacer la vue, avec le bouton droit pour la faire tourner. Les mêmes commandes sont en bas à droite."),
                Ui.Para("Pour gagner des yams : cliquez sur la fontaine pour faire un vœu chaque jour. Tout se gagne en jouant, il n'y a aucun achat en argent réel."),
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

        async void Travel(string room)
        {
            var res = await Partie.Act("travel", new Obj { ["room"] = room });
            if (!res.B("ok") && res.S("error") != "already_there") return;
            CloseWindow();
            Sons.Play("pop");
        }

        void MapWindow()
        {
            var w = ShowWindow("Où aller ?", 560);
            var dots = new Dictionary<string, string> { ["city"] = "5b6fa8", ["plaza"] = "ff8f4f", ["cafe"] = "7d4a9c", ["garden"] = "6fae5a" };
            foreach (var r in Catalogue.Rooms)
                w.Body.Put(Line(new Ilot(Catalogue.Col(dots.TryGetValue(r.Key, out var c) ? c : "bfa2d2")), ((Obj)r.Value).S("name"), ((Obj)r.Value).S("about"), Go(r.Key)));
            w.Body.Put(Line(new Ilot(Catalogue.Col("3d8f88")), "Ma maison", "Votre intérieur, à aménager comme vous voulez.", Go("home:" + Partie.Me)));
        }

        Button Go(string id)
        {
            bool here = Partie.Room.S("id") == id;
            var b = here ? Ui.Button("Ici", null) : Ui.Button("Y aller", () => Travel(id), true);
            b.SetEnabled(!here);
            b.style.minWidth = 92;
            return b;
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

        // --- Boutique et porte-monnaie -----------------------------------------------------------------------

        void ShopWindow(float scroll = 0)
        {
            int coins = Partie.Profile.I("coins");
            var w = ShowWindow("Boutique de meubles", 700);
            var grid = Ui.Flow(10);
            foreach (var f in Catalogue.Furniture)
            {
                var id = f.Key;
                var def = (Obj)f.Value;
                int price = def.I("price"), owned = Partie.Profile.O("furniture").I(id);
                if (price <= 0) continue;
                ScrollView area = null;
                var b = Ui.Button("", async () =>
                {
                    if (!(await Partie.Act("buy", new Obj { ["item"] = id })).B("ok")) return;
                    Sons.Play("coin");
                    Toast("Ajouté à votre réserve : " + def.S("name"));
                    ShopWindow(Window?.Q<ScrollView>("rayon")?.scrollOffset.y ?? 0);
                }).Class("carte").Size(162, 150);
                bool can = price <= coins;
                b.Hint(can ? "Acheter : " + def.S("name") : $"Il manque {price - coins} yams");
                b.SetEnabled(can);
                b.Add(Ui.Col(2, Apercu.Furniture(id, 140, 86), Ui.Label(def.S("name") + (owned > 0 ? $" ({owned})" : ""), 14, 600, "centre"), Ui.Price(price)).Ghost());
                grid.Put(b);
            }
            var s = Ui.Scroll(grid, 400);
            s.name = "rayon";
            s.schedule.Execute(() => s.scrollOffset = new Vector2(0, scroll)).StartingIn(30);
            w.Body.Put(Ui.Para($"Vous avez {coins} yams. Les meubles achetés vont dans votre réserve, à placer depuis la maison."), s);
        }

        void WalletWindow()
        {
            var w = ShowWindow("Porte-monnaie", 460);
            var list = Ui.Col(4);
            foreach (Obj e in Enumerable.Reverse(Partie.Profile.L("ledger") ?? new List<object>()).Take(20))
                list.Put(Ui.Row(8, Ui.Label(e.S("why"), 15), Ui.Spacer(), Ui.Label((e.I("delta") > 0 ? "+" : "-") + Ui.Count(Mathf.Abs(e.I("delta"))), 15, 700, e.I("delta") > 0 ? "bon" : "mal"), new Icone(e.S("cur") == "iams" ? "iams" : "coin", 18), new VisualElement().Size(6)));
            w.Body.Put(Ui.Row(10, new Icone("coin", 38), Ui.Label($"{Ui.Count(Partie.Profile.I("coins"))} YAMS", 26, 700), Ui.Spacer(), new Icone("iams", 38), Ui.Label($"{Ui.Count(Partie.Profile.I("iams"))} IAMS", 26, 700)),
                Ui.Para("Les YAMS se gagnent en jouant. Aucune des deux monnaies ne s'achète ni ne s'échange contre de l'argent."), Ui.Scroll(list, 240));
        }

        void EventsWindow()
        {
            var w = ShowWindow("Agenda", 580);
            for (int i = 0; i < 3; i++)
            {
                var ev = Catalogue.EventAt(Partie.Now + i * Catalogue.EventLength);
                var when = i == 0 ? "En cours, encore " + Left(ev.F("ends_at")) : "Dans " + Left(ev.F("ends_at") - Catalogue.EventLength);
                VisualElement go = null;
                if (i == 0) go = Ui.Button("Participer", () => { if (ev.S("id") == "double") GamesWindow(); else Travel(ev.S("id") == "dance" ? "cafe" : "garden"); }, true);
                w.Body.Put(Line(new Icone("star", 30, "prune"), ev.S("name"), $"{when}. {ev.S("about")}", go));
            }
            w.Body.Put(Ui.Para($"Gagné aujourd'hui dans les événements : {Partie.Profile.I("event_today")} sur {Catalogue.EventCap} yams."));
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
            w.Body.Put(Ui.Para($"Gagné aujourd'hui : {Partie.Profile.I("games_today")} sur {Catalogue.GamesCap} yams. Au-delà, vous pouvez continuer pour le plaisir."));
        }

        async void PlayGame(string id)
        {
            var res = await Partie.Act("game_start", new Obj { ["game"] = id });
            if (!res.B("ok")) return;
            var token = res.O("data").S("token");
            float started = Time.realtimeSinceStartup;
            var w = ShowWindow(Catalogue.Games.O(id).S("name"), id == "harvest" ? 640 : 760);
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

        void GameOver(string id, int score, Obj end)
        {
            var w = ShowWindow("Partie terminée", 420);
            w.Body.Put(Ui.Label("Score : " + score, 30, 700));
            if (end.B("ok"))
            {
                w.Body.Put(Ui.Row(8, new Icone("coin", 26), Ui.Label($"+{end.O("data").I("gain")} yams", 20, 700)));
                if (end.O("data").I("left") <= 0) w.Body.Put(Ui.Para("Vous avez atteint le maximum de gains du jour. Il revient demain."));
            }
            w.Body.Put(Ui.Row(10, Ui.Button("Rejouer", () => PlayGame(id), true), Ui.Button("Fermer", CloseWindow)));
        }

        // --- Personnes et sécurité --------------------------------------------------------------------------------

        void PersonWindow(string pid)
        {
            if (!World.People.TryGetValue(pid, out var p)) return;
            var who = p.Name;
            var w = ShowWindow(who, 460);
            var acts = Ui.Col(8,
                Ui.Button("Saluer", () => { CloseWindow(); _ = Partie.Act("emote", new Obj { ["id"] = "wave" }); }, true),
                Ui.Button("Serrer la main", () => { CloseWindow(); World.ShakeHands(pid); }),
                Ui.Button("Visiter sa maison", () => Travel("home:" + pid)),
                Ui.Button("Signaler", () => ReportWindow(pid, who)),
                Ui.Button("Bloquer", async () =>
                {
                    if (!(await Partie.Act("block", new Obj { ["id"] = pid })).B("ok")) return;
                    CloseWindow();
                    Toast(who + " est bloqué. Vous ne vous voyez plus.");
                })).Grow();
            var stage = new VisualElement().Class("fond");
            stage.style.paddingLeft = stage.style.paddingRight = stage.style.paddingTop = stage.style.paddingBottom = 4;
            var s = new Scene(170, 210);
            s.Avatar.SetLook(p.Look);
            stage.Add(s);
            w.Body.Put(Ui.Row(18, stage, acts));
            if (p.Bot) w.Body.Put(Ui.Para("Personnage automatique du mode hors ligne.", 14));
        }

        /// Quelqu'un tend la main. On accepte, ou on laisse passer.
        void HandWindow(string pid, string who)
        {
            if (Window != null) { Toast(who + " vous tend la main."); return; }
            var w = ShowWindow(who + " vous tend la main", 420);
            w.Body.Put(Ui.Row(10, Ui.Button("Serrer la main", () => { CloseWindow(); World.ShakeHands(pid); }, true), Ui.Button("Non merci", CloseWindow)));
        }

        void ReportWindow(string pid, string who)
        {
            var w = ShowWindow("Signaler " + who, 460);
            w.Body.Put(Ui.Para("Les derniers messages de la salle sont joints au signalement. La personne n'est pas prévenue."));
            foreach (var r in Catalogue.Reasons)
                w.Body.Put(Ui.Button((string)r.Value, async () => { if ((await Partie.Act("report", new Obj { ["id"] = pid, ["reason"] = r.Key })).B("ok")) AfterReport(pid, who); }));
        }

        void AfterReport(string pid, string who)
        {
            var w = ShowWindow("Signalement enregistré", 440);
            w.Body.Put(Ui.Para(Partie.Offline ? "Hors ligne, il est seulement conservé sur cet appareil." : "Il est dans la file de l'équipe de modération."),
                Ui.Para($"Voulez-vous aussi bloquer {who} ?", 16, ""),
                Ui.Row(10, Ui.Button("Bloquer", async () => { await Partie.Act("block", new Obj { ["id"] = pid }); CloseWindow(); }, true), Ui.Button("Non merci", CloseWindow)));
        }

        public void SettingsWindow(int tab = 0)
        {
            var w = ShowWindow("Sécurité et réglages", 640);
            w.Body.Put(Ui.Segments(new[] { (0, "Sécurité"), (1, "Affichage"), (4, "Thèmes"), (2, "Accessibilité"), (3, "À propos") }, tab, i => SettingsWindow(i)));
            if (tab == 0) SafetyTab(w.Body);
            else if (tab == 1) DisplayTab(w.Body);
            else if (tab == 2) AccessTab(w.Body);
            else if (tab == 4) ThemeTab(w.Body);
            else AboutTab(w.Body);
        }

        void SafetyTab(Pile body)
        {
            body.Put(Switch("Chat guidé", "Seulement des phrases prêtes à l'emploi, à l'envoi comme à la réception.", Partie.Profile.B("guided"), on => _ = Partie.Act("set_guided", new Obj { ["on"] = on })),
                Switch("Maison ouverte aux visites", "Les personnes bloquées ne peuvent jamais entrer.", Partie.Profile.O("home").B("open"), on => _ = Partie.Act("home_open", new Obj { ["open"] = on })),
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
            body.Put(Choice("Taille des boutons et des textes", "scale", Reglages.F("scale"), (1.0, "Normale"), (1.15, "Grande"), (1.3, "Très grande")),
                Pref("Sans animations ni clignotements", "Coupe les mouvements du décor et des thèmes, les transitions et l'animation d'ouverture.", "calm"),
                Pref("Interface opaque", "Remplace les effets de verre par un fond uni.", "opaque"),
                Pref("Conduire sans maintenir", "Un clic accélère, un clic freine, et le volant reste où vous le laissez.", "drive_latch"),
                Pref("Toujours courir", "Un double-clic au sol fait aussi courir.", "run"),
                Switch("Sons", "Petits effets sonores, contacts cartoon compris.", !Reglages.B("muted"), on => Reglages.Put("muted", !on)),
                Pref("Musique", "Island Discovery le jour, Cozy Night Loop la nuit, et les titres du lecteur musical.", "music"),
                Ui.Button("Ouvrir le lecteur musical", MusicWindow),
                Ui.Slider("Volume musique", 0, 1, (float)Reglages.F("music_volume"), v => Reglages.Put("music_volume", System.Math.Round(v, 2))),
                Pref("Réactions vocales", "Les avatars préviennent devant un obstacle et sursautent quand un fauteuil roulant les frôle, avec sous-titres.", "voices"),
                Ui.Slider("Volume des voix", 0, 1, (float)Reglages.F("voice_volume"), v => Reglages.Put("voice_volume", System.Math.Round(v, 2))),
                Ui.Col(4, Ui.Label("Voix de mon avatar", 16, 700), VoiceChoice(Partie.Profile.O("look"))),
                Ui.Slider("Jingle d'ouverture", 0, 1, (float)Reglages.F("jingle"), v => Reglages.Put("jingle", System.Math.Round(v, 2))),
                Ui.Para(Appareil.Mobile ? "Tout le jeu se fait avec un seul doigt : chaque geste à deux doigts a son bouton. Gardez le doigt posé sur un bouton pour lire son nom. Pour écrire, touchez un champ : le clavier de votre appareil s'ouvre." : "Tout le jeu se fait à la souris. Pour écrire sans clavier, utilisez le clavier visuel de votre système.", 14));
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (!Appareil.Mobile) body.Put(Ui.Button("Ouvrir le clavier visuel de Windows", () =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("osk.exe") { UseShellExecute = true }); }
                catch (System.Exception e) { Debug.LogWarning(e.Message); Toast("Ouvrez-le avec les touches Windows + Ctrl + O."); }
            }));
#endif
        }

        /// Profil vocal de notre avatar, que l'on entend en le choisissant.
        public static VisualElement VoiceChoice(Obj look) => Ui.Segments(new[] { ("auto", "Selon l'avatar"), ("F", "Féminine"), ("M", "Masculine") }, Reglages.S("voice"), v =>
        {
            Reglages.Put("voice", v);
            Jeu.Voix.Sample(v == "auto" ? Tenues.Voice(look) : v);
        }, 36);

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

        void FillEdit()
        {
            _editList.Clear();
            var home = Partie.Profile.O("home");
            _editList.Put(Ui.Col(6, Ui.Button("Terminer", StopEdit, true), Ui.IconButton("shop", "Acheter des meubles", () => Open("shop"), "", 20)),
                Ui.Col(6, Ui.Button("Sol : " + ((Obj)Catalogue.Floors[home.I("floor")]).S("name"), () => Style(1, 0)), Ui.Button("Mur : " + ((Obj)Catalogue.Walls[home.I("wall")]).S("name"), () => Style(0, 1))));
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
            var h = Partie.Profile.O("home");
            if ((await Partie.Act("home_style", new Obj { ["floor"] = (h.I("floor") + floor) % Catalogue.Floors.Count, ["wall"] = (h.I("wall") + wall) % Catalogue.Walls.Count })).B("ok")) FillEdit();
        }
    }
}
