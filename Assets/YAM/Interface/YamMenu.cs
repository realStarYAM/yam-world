using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// YAM Menu : toutes les fonctions du jeu, rangées en cinq catégories. Il ouvre ce qui existe, sans rien refaire.
    public partial class Hud
    {
        class Entry
        {
            public string Id, Icon, Name, Words;
            public Action Go; // null : la fonction n'existe pas encore
        }

        (string id, string name, Entry[] items)[] _menu;

        (string id, string name, Entry[] items)[] Menu()
        {
            Entry E(string id, string icon, string name, Action go, string words = "") => new Entry { Id = id, Icon = icon, Name = name, Go = go, Words = words };
            return _menu ??= new[]
            {
                ("affaires", "Mes affaires", new[]
                {
                    E("dressing", "shirt", "Dressing", () => Open("wardrobe"), "tenue vêtements habits studio fashion"), E("inventaire", "bag", "Inventaire", () => ShopWindow("mine"), "achats objets"),
                    E("atelier", "hammer", "Atelier de fabrication", null, "créer objets"), E("animaux", "paw", "Animaux de compagnie", null, "chien chat"),
                    E("maisons", "home", "Mes maisons", () => ExplorerWindow("miens"), "lieux terrains visiter"), E("amenager", "box", "Aménager ma maison", () => Open("home"), "meubles décorer sol murs dimensions"), E("studio", "person", "YAM Avatar Studio", () => Open("studio"), "vrm glb importer vroid"), E("garage", "garage", "Garage", () => Open("garage"), "voiture fauteuil roulant véhicules"),
                }),
                ("social", "Social", new[]
                {
                    E("amis", "friends", "Amis et meilleurs amis", () => YaminWindow("amis"), "demandes"), E("historique", "book", "Historique du chat", HistoryWindow, "messages"), E("liens", "heart", "YAM Links", () => YaminWindow("liens"), "famille jumeau frère sœur lien amitié"), E("prive", "lock", "Chat privé", () => YaminWindow("prive"), "conversation"),
                    E("rapide", "chat", "Chat rapide", () => { CloseWindow(); if (Partie.Quiet) Toast(NoChat); else if (!_phrases.Shown()) Toggle("phrases"); }, "phrases"), E("messagerie", "mail", "Messagerie", () => YaminWindow("messages"), "messages courrier"), E("yamin", "yamin", "YAMIN", () => YaminWindow(), "réseau social fil publications"),
                }),
                ("explorer", "Explorer", new[]
                {
                    E("explorer", "search", "YAM Explorer", () => ExplorerWindow(), "lieux maisons populaires nouveautés favoris historique recherche"), E("carte", "map", "Carte du monde", () => Open("map"), "voyager lieux"), E("hasard", "dice", "Destination aléatoire", Anywhere, "voyager surprise"), E("precedent", "back", "Lieu précédent", Return, "retour"), E("agenda", "star", "Agenda", () => Open("events"), "événements"),
                    E("concours", "cup", "Concours", () => ExplorerWindow("concours"), "votes lieux semaine"), E("classements", "podium", "Classements", null, "scores"), E("collections", "gem", "Collections", CollectionsWindow, "vêtements meubles objets de saison"), E("actualites", "news", "Actualités", () => YaminWindow("actus"), "annonces nouvelles"), E("quetes", "scroll", "Journal des quêtes", MissionsWindow, "missions en cours"), E("defis", "target", "Défis quotidiens", MissionsWindow, "missions du jour"),
                    E("camera", "photo", "YAM Camera", CameraMode, "photo appareil capture"), E("albums", "album", "Mes albums", () => YaminWindow("albums"), "photos"),
                }),
                ("boutique", "Boutique et récompenses", new[]
                {
                    E("shop", "shop", "YAM Shop", () => Open("shop"), "acheter boutique"), E("marche", "market", "Marché entre joueurs", null, "vendre"), E("terrains", "home", "Terrains et maisons", () => ShopWindow("terrains"), "acheter agrandir"), E("recompense", "gift", "Récompense quotidienne", DailyWindow, "cadeau"), E("missions", "check", "Centre de missions IAMS", MissionsWindow, "yam missions quêtes"), E("yvip", "crown", "YVIP", () => VipWindow(), "premium membre avantages thèmes or"), E("calendrier", "calendar", "YAM Calendar", () => CalendarWindow(), "cadeaux quotidiens saison hiver ramadan"), E("roue", "wheel", "YAM Wheel", WheelWindow, "tour gratuit"),
                    E("cinquante", "coin", "50 YAMS gratuits par jour", TakeGift, "cadeau pièces"), E("echanges", "swap", "Demandes d'échanges", null, "troc"), E("jeux", "game", "Mini-jeux", () => Open("games"), "2048 fusion mémoire récolte"),
                }),
                ("compte", "Mon compte", new[]
                {
                    E("profil", "person", "Mon profil", () => YaminWindow("profil"), "yamin bannière biographie"), E("notifications", "bell", "Notifications", () => YaminWindow("avis")), E("aide", "help", "Aide et assistance", HelpWindow, "comment jouer"),
                    E("confidentialite", "shield", "Confidentialité", () => SettingsWindow(0), "sécurité bloquer chat guidé"), E("langue", "chat", "Langue", () => SettingsWindow(7), "monde langue ville pays"), E("accessibilite", "access", "Accessibilité", () => SettingsWindow(2), "taille animations sons"), E("themes", "palette", "Thèmes", () => SettingsWindow(4), "interface rgb couleurs liquid glass sombre clair or yvip"),
                    E("musique", "note", "Lecteur musical", () => Open("music"), "radio sons"), E("reglages", "gear", "Réglages", () => SettingsWindow(1), "affichage qualité caméra"), E("deconnexion", "exit", "Déconnexion", LeaveWindow, "quitter compte"),
                }.Concat(Roles.Admin ? new[] { E("admin", "admin", "YAM Administration", () => AdminWindow(), "administration signalements bannir joueurs sanctions événements récompenses journal modération") } : new Entry[0]).ToArray()),
            };
        }

        static string Plain(string t) => new string(t.Normalize(System.Text.NormalizationForm.FormD).Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();

        public void MenuWindow()
        {
            var w = ShowWindow("YAM Menu", 860);
            var pins = Reglages.Mine("menu_epingles", new List<object>()).OfType<string>().ToList();
            var shut = Reglages.Mine("menu_replies", new List<object>()).OfType<string>().ToList();
            var body = Ui.Col(Fenetre.Low ? 6 : 10);
            var all = Menu().SelectMany(c => c.items).ToList();
            float wide = Mathf.Min(860, View.x - 90), cell = (wide - 14 - 2 * 8) / 3;
            string wanted = "";

            VisualElement Card(Entry e)
            {
                bool on = pins.Contains(e.Id), soon = e.Go == null;
                var b = Ui.Button("", () => { CloseWindow(); e.Go?.Invoke(); });
                b.style.minHeight = 52;
                b.style.flexGrow = 1;
                b.style.flexShrink = 1;
                b.style.flexBasis = 0;
                b.style.justifyContent = Justify.Center;
                b.style.paddingRight = 6;
                b.style.unityTextAlign = Ui.Aligned;
                var name = Ui.Label(e.Name, 14, 600);
                b.Add(Ui.Row(8, new Icone(e.Icon, 24, soon ? "" : "prune"), Ui.Col(0, name, soon ? Ui.Label("Bientôt", 12, 700, "doux") : null).Grow()).Ghost());
                b.name = e.Name;
                b.SetEnabled(!soon);
                var row = Ui.Row(4, b).Size(cell);
                if (soon) return row;
                Button pin = null;
                pin = Ui.IconButton("pin", (on ? "Désépingler : " : "Épingler : ") + e.Name, () =>
                {
                    if (!pins.Remove(e.Id)) pins.Add(e.Id);
                    Reglages.SetMine("menu_epingles", pins.Cast<object>().ToList());
                    pin.schedule.Execute(Fill);
                }, "", 16).Pressed(on);
                pin.style.width = 40;
                return row.Put(pin);
            }

            void Fill()
            {
                body.Clear();
                var words = Plain(wanted).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length > 0)
                {
                    var found = Ui.Flow(8);
                    foreach (var c in Menu()) foreach (var e in c.items) if (words.All(Plain(e.Name + " " + e.Words + " " + c.name).Contains)) found.Put(Card(e));
                    body.Put(found.childCount > 0 ? found : (VisualElement)Ui.Para("Aucune fonction ne porte ce nom."));
                    return;
                }
                if (pins.Count > 0)
                {
                    var mine = Ui.Flow(8);
                    foreach (var id in pins) if (all.FirstOrDefault(e => e.Id == id) is Entry e) mine.Put(Card(e));
                    body.Put(Ui.Label("Mes raccourcis", 16, 700), mine);
                }
                foreach (var (id, name, items) in Menu())
                {
                    bool open = !shut.Contains(id);
                    var head = Ui.Button("", () =>
                    {
                        if (!shut.Remove(id)) shut.Add(id);
                        Reglages.SetMine("menu_replies", shut.Cast<object>().ToList());
                        body.schedule.Execute(Fill);
                    });
                    head.style.justifyContent = Justify.Center;
                    head.style.minHeight = 44;
                    head.Add(Ui.Row(8, new Icone(open ? "down" : "right", 18), Ui.Label(name, 17, 700), Ui.Spacer(), Ui.Label(items.Count(e => e.Go != null).ToString(), 13, 600, "doux")).Ghost());
                    head.name = "Catégorie " + name;
                    body.Put(head);
                    if (!open) continue;
                    var grid = Ui.Flow(8);
                    foreach (var e in items) grid.Put(Card(e));
                    body.Put(grid);
                }
            }

            var find = Ui.Field("Rechercher une fonction", 40, null);
            find.RegisterValueChangedCallback(e => { wanted = e.newValue; Fill(); });
            Fill();
            w.Body.Put(find, body);
        }

        // --- Petites fonctions ajoutées pour le menu ---

        string _here = "", _before = "";

        void Been(string room)
        {
            if (room == _here || room == "") return;
            (_before, _here) = (_here, room);
        }

        void Anywhere()
        {
            var all = Catalogue.Rooms.Keys.Where(r => Catalogue.World(r) == Partie.World).Append("home:" + Partie.Me).Where(r => r != Partie.Room.S("id")).ToList();
            Travel(all[UnityEngine.Random.Range(0, all.Count)]);
        }

        void Return()
        {
            if (_before == "") Toast("Vous n'avez pas encore changé de lieu.");
            else Travel(_before);
        }

        readonly List<(DateTime t, Obj from, string text)> _said = new List<(DateTime, Obj, string)>();

        /// Ce qui s'est dit depuis l'ouverture du jeu. Rien n'est écrit sur l'appareil.
        public void OpenHistory() => HistoryWindow();

        void HistoryWindow()
        {
            var w = ShowWindow("Historique du chat", 560);
            var l = Ui.Col(6);
            foreach (var (t, from, text) in _said) { var at = Ui.Label($"{t:HH:mm}", 13); at.style.color = new Color(1, 1, 1, 0.7f); var row = Ui.Row(8, at, ChatLine(from, text, 15).Grow()); row.style.alignItems = Align.FlexStart; l.Put(row); }
            l.Class("tchat");
            var s = Ui.Scroll(l, 380);
            s.schedule.Execute(() => s.scrollOffset = new Vector2(0, 99999)).StartingIn(40);
            w.Body.Put(_said.Count > 0 ? s : (VisualElement)Ui.Para("Personne n'a encore parlé depuis l'ouverture du jeu."), Ui.Para("Les 100 derniers messages, effacés quand vous fermez le jeu.", 14));
        }

        async void TakeGift()
        {
            if (!GiftReady) { Toast("Cadeau déjà reçu aujourd'hui. Revenez demain."); return; }
            await Partie.Act("shop_gift");
        }

        void DailyWindow()
        {
            var w = ShowWindow("Récompense quotidienne", 520);
            var left = TimeSpan.FromSeconds(86400 - Partie.Now % 86400);
            Button take = null;
            take = Ui.Button(GiftReady ? $"Recevoir {Catalogue.ShopGift} YAMS" : "Reçu aujourd'hui", async () => { take.SetEnabled(false); await Partie.Act("shop_gift"); if (Window == w) DailyWindow(); }, GiftReady);
            take.SetEnabled(GiftReady);
            take.name = "recevoir";
            w.Body.Put(Line(new Icone("coin", 34), $"{Catalogue.ShopGift} YAMS", GiftReady ? "Votre cadeau du jour est prêt." : $"Prochain cadeau dans {(int)left.TotalHours} h {left.Minutes:00}.", take),
                Line(new Icone("calendar", 30, "prune"), "YAM Calendar", "Une case à ouvrir chaque jour.", Ui.Button("Ouvrir", () => CalendarWindow())),
                Line(new Icone("wheel", 30, "prune"), "YAM Wheel", WheelReady ? "Votre tour gratuit est prêt." : "Tour du jour déjà fait.", Ui.Button("Voir", WheelWindow)),
                Line(new Icone("check", 30, "prune"), "YAM Missions", $"{Partie.Profile.O("missions").L("active").Count} en cours.", Ui.Button("Voir", MissionsWindow)),
                Line(new Icone("game", 30, "prune"), "Mini-jeux", $"{Partie.Profile.I("iams_today")} sur {Catalogue.GamesCap} IAMS gagnés aujourd'hui.", Ui.Button("Jouer", GamesWindow)),
                Line(new Icone("star", 30, "prune"), "Événements", $"{Partie.Profile.I("event_today")} sur {Catalogue.EventCap} YAMS gagnés aujourd'hui.", Ui.Button("Agenda", EventsWindow)));
        }

        /// Ce que l'on possède dans chaque famille d'objets, et comment obtenir le reste.
        public void OpenCollections() => CollectionsWindow();

        void CollectionsWindow()
        {
            var w = ShowWindow("Collections", 760);
            var all = Catalogue.Wear.Keys.Concat(Catalogue.Furniture.Keys).Concat(Catalogue.Moves.Keys).ToList();
            void Set(string name, IEnumerable<string> ids, string how, string go, Action open)
            {
                var l = ids.ToList();
                int had = l.Count(id => Profil.Count(Partie.Profile, id) > 0 || Placed(id));
                var grid = Ui.Flow(6);
                foreach (var id in l)
                {
                    bool mine = Profil.Count(Partie.Profile, id) > 0 || Placed(id);
                    var pic = Still(id, 70, 48);
                    pic.style.opacity = mine ? 1 : 0.35f;
                    var cell = Ui.Col(1, pic, Ui.Label(Catalogue.Article(id).S("name"), 11, 600, "centre").Class("une-ligne"), new Icone(mine ? "check" : "lock", 13, mine ? "bon" : "doux")).Size(84, 88).Class("fond");
                    cell.style.paddingLeft = cell.style.paddingRight = cell.style.paddingTop = cell.style.paddingBottom = 5;
                    cell.style.alignItems = Align.Center;
                    grid.Put(cell);
                }
                w.Body.Put(Ui.Row(10, Ui.Col(2, Ui.Label($"{name} : {had} sur {l.Count}", 17, 700), Progress(had / (float)Mathf.Max(1, l.Count), 220), Ui.Para(how, 14)).Grow(), Ui.Button(go, open)), grid);
            }
            // Un meuble posé quitte la réserve, il compte quand même.
            bool Placed(string id) => Partie.Profile.L("lots").Cast<Obj>().Prepend(Partie.Profile.O("home")).Any(h => h.L("items").Cast<Obj>().Any(i => i.S("item") == id));
            Set("Objets de saison", all.Where(id => Catalogue.Article(id).S("gift") != ""), "Dernière case des calendriers saisonniers.", "Calendriers", () => CalendarWindow());
            Set("Collection YVIP", all.Where(Modules.VipItem), "Rayon YVIP de la boutique.", "Rayon YVIP", () => ShopWindow("yvip"));
            Set("YAM Streetwear", Catalogue.Wear.Where(e => ((Obj)e.Value).S("set") == "street").Select(e => e.Key), "Rayon YAM Streetwear.", "Voir", () => ShopWindow("street"));
        }

        void HelpWindow()
        {
            var w = ShowWindow("Aide et assistance", 620);
            VisualElement Part(string title, string text) => Ui.Col(2, Ui.Label(title, 17, 700), Ui.Para(text, 15, ""));
            w.Body.Put(Part("Se déplacer", "Cliquez au sol pour marcher, deux fois pour courir. " + (Appareil.Mobile ? "Glissez un doigt pour déplacer la vue, deux doigts pour zoomer et tourner." : "Glissez avec le bouton droit pour tourner la vue.") + " Les mêmes commandes sont en bas à droite."),
                Part("Rencontrer", "Touchez une personne pour la saluer, voir son profil, la bloquer ou la signaler."),
                Part("Gagner des YAMS et des IAMS", "Cadeau du jour, calendriers, roue gratuite, missions, événements, fontaine et mini-jeux. Rien ne s'achète avec de l'argent réel."),
                Part("Trouver un lieu", "YAM Explorer range les maisons ouvertes, les lieux officiels, vos favoris et le concours de la semaine."),
                Part("Photographier", "Le bouton appareil photo ouvre YAM Camera. L'interface n'apparaît jamais sur la photo."),
                Part("Un problème avec quelqu'un", "Bloquez et signalez depuis sa fiche. En danger ou harcelé, parlez-en à un adulte de confiance."),
                Ui.Flow(8, Ui.Button("Accessibilité", () => SettingsWindow(2)), Ui.Button("Confidentialité", () => SettingsWindow(0)), Ui.Button("Réglages", () => SettingsWindow(1))));
        }

        void LeaveWindow()
        {
            var w = ShowWindow("Déconnexion", 500);
            if (Partie.Offline)
            {
                w.Body.Put(Ui.Para("Vous jouez hors ligne : aucun compte n'est connecté. Votre partie est enregistrée sur cet appareil.", 16, ""), Ui.Button("Fermer", CloseWindow, true));
                return;
            }
            bool sure = false;
            Button forget = null;
            forget = Ui.Button("Oublier ce compte sur cet appareil", async () =>
            {
                if (!sure) { sure = true; forget.Words("J'ai ma clé de secours, continuer"); return; }
                await Partie.GoLocal();
                Compte.Forget();
                CloseWindow();
                if (Partie.Profile.S("name") == "") CreatorWindow();
            });
            w.Body.Put(Ui.Para("Votre partie est enregistrée sur le serveur. Se déconnecter garde votre compte prêt sur cet appareil.", 16, ""),
                Ui.Button("Se déconnecter", async () => { await Partie.GoLocal(); CloseWindow(); if (Partie.Profile.S("name") == "") CreatorWindow(); }, true),
                forget, Ui.Para("Sur un appareil partagé, oubliez le compte. Sans votre clé de secours ni un autre appareil relié, vous ne pourriez plus le retrouver.", 14), Ui.Button("Rester connecté", CloseWindow));
        }
    }
}
