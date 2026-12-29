using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// YAMIN, le réseau social de YAM World. Tout vient du serveur, qui décide de ce que chacun peut voir ; ici, on affiche et on demande.
    public partial class Yamin : Pile
    {
        static readonly (string id, string icon, string name)[] Tabs =
        {
            ("fil", "home", "Fil"), ("amis", "friends", "Amis"), ("liens", "heart", "Liens"), ("messages", "chat", "Messages"), ("avis", "bell", "Notifications"),
            ("profil", "person", "Profil"), ("albums", "album", "Albums"), ("actus", "news", "Actualités"),
        };
        public static readonly (string id, string icon, string name)[] Reactions = { ("coeur", "heart", "J'adore"), ("rire", "laugh", "Drôle"), ("bravo", "clap", "Bravo"), ("wow", "wow", "Waouh"), ("soutien", "support", "Soutien") };
        static readonly Dictionary<string, (string name, string color)> States = new Dictionary<string, (string, string)>
        {
            ["en_ligne"] = ("En ligne", "3fae5a"), ["absent"] = ("Absent", "e0a030"), ["occupe"] = ("Occupé", "d6453d"), ["invisible"] = ("Invisible", "8a8a94"), ["hors_ligne"] = ("Hors ligne", "8a8a94"),
        };

        /// Nouveautés non lues : notifications, messages, demandes d'amis.
        public static int Notes, Mails, Asks, Ties;

        readonly Hud _hud;
        readonly Pile _nav, _page = Ui.Col(12);
        int _turn;
        string _talk = "";
        Action<Obj> _heard;
        public string Tab { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Notes = Mails = Asks = Ties = 0;

        public Yamin(Hud hud) : base(false, Fenetre.Low ? 8 : 14)
        {
            _hud = hud;
            name = "yamin";
            _nav = Ui.Flow(6);
            Put(_nav, _page);
        }

        static float Wide => Mathf.Min(880, Hud.View.x - 90);

        // --- Navigation ------------------------------------------------------------------------------

        void Nav()
        {
            _nav.Clear();
            foreach (var (id, icon, text) in Tabs)
            {
                int n = id == "avis" ? Notes : id == "messages" ? Mails : id == "amis" ? Asks : id == "liens" ? Ties : 0;
                _nav.Put(Chip(icon, text, () => Go(id), n, Tab == id));
            }
            _nav.Put(Chip("map", "YAM World", _hud.CloseWindow, 0, false), Chip("shop", "YAM Shop", () => _hud.Open("shop"), 0, false));
        }

        /// Bouton de navigation : icône et nom, icône seule sur un petit écran.
        static Button Chip(string icon, string text, Action go, int n, bool on)
        {
            var b = Ui.Button("", go).Pressed(on);
            var row = Ui.Row(6, new Icone(icon, 20));
            if (!Fenetre.Low) row.Put(Ui.Label(text, 14, 600));
            if (n > 0) row.Put(Badge(n));
            row.style.flexGrow = 1;
            row.style.justifyContent = Justify.Center;
            b.Add(row.Ghost());
            b.style.minWidth = 44;
            b.style.paddingLeft = b.style.paddingRight = 10;
            b.Hint(n > 0 ? $"{text} ({n})" : text);
            b.name = text;
            return b;
        }

        public static Label Badge(int n)
        {
            var l = Ui.Label(n > 99 ? "99+" : n.ToString(), 12, 700, "centre");
            l.style.backgroundColor = Catalogue.Col("c62f3e");
            l.style.color = Color.white;
            l.style.minWidth = 20;
            l.style.height = 20;
            l.style.paddingLeft = l.style.paddingRight = 5;
            l.style.borderTopLeftRadius = l.style.borderTopRightRadius = l.style.borderBottomLeftRadius = l.style.borderBottomRightRadius = 10;
            return l;
        }

        public void Go(string tab, string arg = "")
        {
            _turn++;
            _talk = "";
            _heard = null;
            Tab = tab == "publier" ? "fil" : tab == "prive" ? "messages" : tab == "reglages" ? "profil" : tab == "bloques" ? "amis" : tab;
            Nav();
            _page.Clear();
            if (Partie.Offline && Tab != "albums" && Tab != "actus") { Alone(); return; }
            switch (tab)
            {
                case "amis": Friends(); break;
                case "liens": if (arg == "") Links(); else LinkAsk(arg); break;
                case "bloques": Blocked_(); break;
                case "messages": if (arg == "") Talks(); else Talk(arg); break;
                case "prive": Talks(true); break;
                case "avis": News(); break;
                case "profil": Profile(arg); break;
                case "albums": Albums(); break;
                case "actus": Official(); break;
                case "publier": Compose(arg); break;
                case "reglages": Options_(); break;
                default: Wall(arg == "" ? "tous" : arg); break;
            }
        }

        /// Hors ligne : ce qui manque, et comment l'ouvrir.
        void Alone()
        {
            _page.Put(new Banniere(4, Wide, Fenetre.Low ? 60 : 110),
                Ui.Label("YAMIN relie les personnes qui jouent en ligne", 20, 700),
                Ui.Para("Amis, messages, publications et profils sont gardés par le serveur, avec le même compte que YAM World. Hors ligne, YAM Camera et l'album de cet appareil restent disponibles.", 16, ""));
            if (Compte.Has) _page.Put(Ui.Button("Se connecter à mon compte", _hud.Online, true));
            else if (Compte.Server != "") _page.Put(Ui.Button("Jouer en ligne", () => _hud.OnlineWindow(), true));
            else _page.Put(Ui.Para("Le jeu en ligne n'est pas encore ouvert dans cette version."));
        }

        /// Demande au serveur. Null si elle est refusée, le jeu a alors déjà affiché pourquoi, ou si la page a changé entre-temps.
        async Task<Obj> Ask(string action, params (string, object)[] fields)
        {
            int mine = _turn;
            var p = new Obj();
            foreach (var (k, v) in fields) p[k] = v;
            var r = await Partie.Act("yamin_" + action, p);
            return r.B("ok") && mine == _turn && panel != null ? r.O("data") : null;
        }

        /// Une page : un mot d'attente, puis son contenu.
        async Task<Obj> Open(string action, params (string, object)[] fields)
        {
            int mine = _turn;
            var wait = Ui.Para("Chargement…");
            _page.Put(wait);
            var d = await Ask(action, fields);
            if (mine != _turn) return null;
            wait.RemoveFromHierarchy();
            if (d == null) _page.Put(Ui.Para("Cette page n'a pas pu s'afficher."), Ui.Button("Réessayer", () => Go(Tab)));
            return d;
        }

        // --- Petites pièces ------------------------------------------------------------------------------

        static string Many(int n, string what) => $"{n} {what}{(n > 1 ? "s" : "")}";

        static string Ago(int t)
        {
            double s = Math.Max(0, Partie.Now - t);
            if (s < 60) return "à l'instant";
            if (s < 3600) return $"il y a {(int)(s / 60)} min";
            if (s < 86400) return $"il y a {(int)(s / 3600)} h";
            return s < 7 * 86400 ? $"il y a {(int)(s / 86400)} j" : DateTimeOffset.FromUnixTimeSeconds(t).ToLocalTime().DateTime.Day();
        }

        VisualElement Face(Obj who, float px)
        {
            var box = new VisualElement().Size(px, px).Ghost();
            box.style.flexShrink = 0;
            box.style.borderTopLeftRadius = box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = px * 0.5f;
            box.style.overflow = Overflow.Hidden;
            box.style.backgroundColor = new Color(Tint.r, Tint.g, Tint.b, 0.25f);
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            if (who.S("id") == "") box.Add(new Icone("yamin", px * 0.66f));
            else if (who.S("id") == Partie.Me && Reglages.S("model") is string path && path != "" && Modele.Exists(path) && !VroidHub.Is(path)) Apercu.Portrait(path, t => box.Add(Ui.Picture(t, px, px)));
            else if (who.O("visage")?.Count > 0) Apercu.Face(who.O("visage"), t => box.Add(Ui.Picture(t, px, px)));
            return box;
        }

        /// Couleur de YAMIN : la teinte choisie avec le thème RGB, sinon celle du thème.
        static Color Tint => Ui.T.Rgb && Theme.Hue is Color c ? c : Ui.T.Accent;

        static VisualElement State(string id)
        {
            if (!States.TryGetValue(id, out var s)) return null;
            var dot = new VisualElement().Size(11, 11);
            dot.style.backgroundColor = Catalogue.Col(s.color);
            dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius = dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 6;
            return Ui.Row(5, dot, Ui.Label(s.name, 13, 500, "doux")).Ghost();
        }

        /// Visage et nom, à toucher pour voir le profil.
        Button Who(Obj who, string under = "")
        {
            bool shown = who.S("presence") != "" && under == "";
            var text = Ui.Col(1, Named(who, 16), shown ? Ui.Row(8, State(who.S("presence")), Ui.Label("Niveau " + who.I("niveau"), 13, 500, "doux")) : Ui.Label(under != "" ? under : "Niveau " + who.I("niveau"), 13, 500, "doux"));
            var b = Ui.Button("", who.S("id") == "" ? (Action)null : () => Go("profil", who.S("id")));
            b.style.backgroundColor = Color.clear;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 0;
            b.style.paddingLeft = b.style.paddingRight = 0;
            b.style.minHeight = 48;
            b.style.justifyContent = Justify.Center;
            b.style.unityTextAlign = Ui.Aligned;
            b.Add(Ui.Row(10, Face(who, 44), text).Ghost());
            return b.Hint(who.S("id") == "" ? Langue.Brut(who.S("nom")) : "Profil de " + Langue.Brut(who.S("nom")));
        }

        /// Bouton qui demande confirmation au deuxième appui, sans ouvrir de fenêtre.
        static Button Twice(string text, Action action)
        {
            bool sure = false;
            Button b = null;
            b = Ui.Button(text, () =>
            {
                if (sure) { action(); return; }
                sure = true;
                b.Words("Confirmer ?");
                b.schedule.Execute(() => { sure = false; b.Words(text); }).StartingIn(4000);
            });
            b.name = text;
            return b;
        }

        static TextField Writing(string hint, int max)
        {
            var f = Ui.Field(hint, max, null).Class("champ-long");
            f.multiline = true;
            return f;
        }

        /// Chat guidé : seulement les phrases prêtes.
        static VisualElement Phrases(Action<string> pick)
        {
            var l = Ui.Flow(6);
            foreach (var q in Catalogue.Quick) { var b = Ui.Button(q, () => pick(q)); b.style.minHeight = 38; l.Put(b); }
            return l;
        }

        static VisualElement Card(params VisualElement[] items) => Ui.Col(8, items).Class("fond");

        void Report(string kind, string id, string who, Action back)
        {
            _turn++;
            _page.Clear();
            _page.Put(Ui.Label("Signaler " + who, 20, 700), Ui.Para("Une personne de l'équipe de modération lira le contenu exact. L'auteur n'est pas prévenu."));
            foreach (var r in Catalogue.Reasons)
                _page.Put(Ui.Button((string)r.Value, async () => { if (await Ask("signaler", ("genre", kind), ("id", id), ("raison", r.Key)) != null) { Partie.Say("Signalement envoyé"); back(); } }));
            _page.Put(Ui.Button("Annuler", back));
        }

        // --- Fil d'actualité ---------------------------------------------------------------------------------

        async void Wall(string which)
        {
            _page.Put(Ui.Row(8, Ui.Button("Publier", () => Go("publier"), true), Ui.Button("Prendre une photo", _hud.CameraMode), Ui.Spacer(), Ui.Segments(new[] { ("tous", "Tout le monde"), ("amis", "Mes amis") }, which, v => Go("fil", v), 40)));
            await Feed(_page, which, true);
        }

        /// Publications d'un fil, avec la suite à la demande.
        async Task Feed(Pile to, string which, bool page = false, int before = 0)
        {
            var d = page && before == 0 ? await Open("fil", ("genre", which), ("avant", before)) : await Ask("fil", ("genre", which), ("avant", before));
            if (d == null) return;
            int last = 0;
            foreach (Obj p in d.L("publications")) { to.Put(Post(p)); last = p.I("id"); }
            if (last == 0 && before == 0) to.Put(Card(Ui.Para(which == "amis" ? "Vos amis n'ont encore rien publié." : which == "officiel" ? "Aucune annonce pour le moment." : "Rien à afficher pour le moment.")));
            if (!d.B("suite")) return;
            Button more = null;
            more = Ui.Button("Voir la suite", async () => { more.RemoveFromHierarchy(); await Feed(to, which, false, last); });
            to.Put(more);
        }

        VisualElement Post(Obj p, bool inside = false)
        {
            var card = Ui.Col(8).Class("fond");
            var talk = Ui.Col(8);
            talk.Show(false);
            int id = p.I("id");
            card.name = "publication " + id;
            if (id == 0) { card.Put(Ui.Para("Cette publication n'est plus disponible.")); return card; }
            var who = p.O("auteur");
            var when = Ago(p.I("t")) + (p.B("officiel") ? " · Officiel" : p.S("visible") == "amis" ? " · Amis" : "");
            var top = Ui.Row(8, Who(who, when), Ui.Spacer());
            if (!inside && p.B("moi")) top.Put(Twice("Effacer", async () => { if (await Ask("effacer", ("genre", "publication"), ("id", id)) != null) { card.RemoveFromHierarchy(); Partie.Say("Publication effacée"); } }));
            else if (!inside && !p.B("officiel")) top.Put(Ui.IconButton("shield", "Signaler cette publication", () => { var (tab, back) = (Tab, who.S("id")); Report("publication", id.ToString(), "cette publication", () => Go(tab, tab == "profil" ? back : "")); }, "", 20));
            card.Put(top);
            if (p.S("texte") != "") card.Put(Ui.Label(Langue.Dit(p.S("texte")), 16));
            if (p.S("photo") != "")
            {
                float k = Mathf.Min(Mathf.Min(620, Wide - 60) / Mathf.Max(1, p.I("large")), (Fenetre.Low ? 210 : 380f) / Mathf.Max(1, p.I("haut")));
                card.Put(new Photo(p.S("photo"), p.I("large") * k, p.I("haut") * k) { name = "photo de " + who.S("nom") }, Ui.Row(6, new Icone("photo", 16, "doux"), Ui.Label("YAM Camera" + (p.S("lieu") != "" ? " · " + Hud.Place(p.S("lieu")) : ""), 13, 500, "doux")));
            }
            if (p.O("origine") is Obj from) card.Put(Post(from, true));
            if (inside) return card;
            var acts = Ui.Flow(6);
            var pick = Ui.Flow(6);
            pick.Show(false);
            void Acts()
            {
                acts.Clear();
                pick.Clear();
                var all = p.O("reactions");
                var mine = Reactions.FirstOrDefault(r => r.id == p.S("mienne"));
                int sum = all.Sum(e => Obj.Int(e.Value));
                acts.Put(Act(mine.icon ?? "heart", (mine.name ?? "Réagir") + (sum > 0 ? $" ({sum})" : ""), () => pick.Show(!pick.Shown()), mine.id != null, "Réagir"),
                    Act("chat", "Commenter" + (p.I("commentaires") > 0 ? $" ({p.I("commentaires")})" : ""), () => { talk.Show(!talk.Shown()); if (talk.Shown()) Comments(); }, false, "Commenter"));
                if (p.S("visible") == "tous") acts.Put(Act("share", "Partager" + (p.I("partages") > 0 ? $" ({p.I("partages")})" : ""), Share, false, "Partager"));
                foreach (var (rid, icon, text) in Reactions)
                {
                    int n = all.I(rid);
                    pick.Put(Act(icon, text + (n > 0 ? $" ({n})" : ""), async () =>
                    {
                        string was = p.S("mienne"), now = was == rid ? "" : rid;
                        pick.Show(false);
                        if (await Ask("reagir", ("id", id), ("genre", now)) == null) return;
                        if (was != "") all[was] = Math.Max(0, all.I(was) - 1);
                        if (now != "") all[now] = all.I(now) + 1;
                        p["mienne"] = now;
                        Acts();
                    }, p.S("mienne") == rid, text));
                }
            }
            async void Share()
            {
                if (await Ask("publier", ("texte", ""), ("photo", ""), ("partage", id), ("visible", "tous")) == null) return;
                p["partages"] = p.I("partages") + 1;
                Acts();
                Partie.Say("Partagé sur votre profil");
            }
            async void Comments()
            {
                talk.Clear();
                var d = await Ask("commentaires", ("id", id));
                if (d == null) return;
                p["commentaires"] = d.L("commentaires").Count;
                Acts();
                foreach (Obj c in d.L("commentaires"))
                {
                    var a = c.O("auteur");
                    var row = Ui.Row(8, Who(a, Ago(c.I("t"))), Ui.Label(Langue.Dit(c.S("texte")), 15).Grow());
                    if (c.B("moi") || p.B("moi")) row.Put(Twice("Effacer", async () => { if (await Ask("effacer", ("genre", "commentaire"), ("id", c.I("id"))) != null) Comments(); }));
                    if (!c.B("moi")) row.Put(Ui.IconButton("shield", "Signaler ce commentaire", () => Report("commentaire", c.I("id").ToString(), "ce commentaire", () => Go("fil")), "", 18));
                    talk.Put(row);
                }
                async void Say(string t)
                {
                    if (t.Trim() == "" || await Ask("commenter", ("id", id), ("texte", t)) == null) return;
                    Comments();
                }
                if (Partie.Quiet) { talk.Put(Ui.Para(Hud.NoChat, 14)); return; }
                if (Partie.Profile.B("guided")) { talk.Put(Phrases(Say)); return; }
                TextField f = null;
                f = Ui.Field("Écrire un commentaire", 400, () => Say(f.value)).Grow();
                talk.Put(Ui.Row(6, f, Ui.IconButton("send", "Envoyer le commentaire", () => Say(f.value), "", 20)));
            }
            Acts();
            card.Put(acts, pick, talk);
            return card;
        }

        static Button Act(string icon, string text, Action go, bool on, string name)
        {
            var b = Ui.Button("", go).Pressed(on);
            b.Add(Ui.Row(6, new Icone(icon, 20), Ui.Label(text, 14, 600)).Ghost());
            b.style.justifyContent = Justify.Center;
            b.name = name;
            return b;
        }

        // --- Publier ----------------------------------------------------------------------------------------------

        void Compose(string photo)
        {
            string seen = "tous", text = "";
            _page.Put(Ui.Label("Nouvelle publication", 20, 700));
            Button go = null;
            async void Send(string t)
            {
                if (t.Trim() == "" && photo == "") { Partie.Say("Écrivez quelques mots ou ajoutez une photo.", "error"); return; }
                go.SetEnabled(false);
                var d = await Ask("publier", ("texte", t), ("photo", photo), ("partage", 0), ("visible", seen));
                go.SetEnabled(true);
                if (d == null) return;
                Sons.Play("win");
                Partie.Say("Publié sur YAMIN");
                Go("fil");
            }
            go = Ui.Button("Publier", () => Send(text), true);
            go.style.minWidth = 140;
            if (photo != "") _page.Put(new Photo(photo, Fenetre.Low ? 210 : 360, Fenetre.Low ? 120 : 210) { name = "photo choisie" });
            if (Partie.Quiet) _page.Put(Ui.Para("Avant 16 ans, une photo se publie sans texte."));
            else if (Partie.Profile.B("guided"))
            {
                var chosen = Ui.Label("Choisissez une phrase", 16, 600);
                _page.Put(Ui.Para("Chat guidé actif : choisissez une phrase, ou publiez la photo seule."), chosen, Phrases(t => { text = t; chosen.Words(t); }));
            }
            else
            {
                var f = Writing("Que se passe-t-il dans votre monde ?", 400);
                f.RegisterValueChangedCallback(e => text = e.newValue);
                _page.Put(f);
            }
            _page.Put(Ui.Row(8, Ui.Label("Visible par", 15, 600), Ui.Segments(new[] { ("tous", "Tout le monde"), ("amis", "Mes amis") }, seen, v => seen = v, 40)),
                Ui.Row(8, go, Ui.Button(photo == "" ? "Ajouter une photo" : "Choisir une autre photo", () => Go("albums")), Ui.Button("Annuler", () => Go("fil"))),
                Ui.Para("Seules les photos prises avec YAM Camera peuvent être publiées. N'écrivez ni adresse, ni numéro, ni nom d'école.", 14));
        }

        // --- Amis ----------------------------------------------------------------------------------------------------

        async void Friends()
        {
            var found = Ui.Col(8);
            TextField f = null;
            async void Search()
            {
                if (f.value.Trim() == "") return;
                var r = await Ask("chercher", ("nom", f.value));
                if (r == null) return;
                found.Clear();
                foreach (Obj g in r.L("gens")) found.Put(Ui.Row(8, Who(g), Ui.Spacer(), Ui.Button("Voir le profil", () => Go("profil", g.S("id")))).Class("fond"));
                if (found.childCount == 0) found.Put(Ui.Para("Personne ne porte ce nom, ou cette personne ne veut pas être trouvée."));
            }
            f = Ui.Field("Chercher un nom", 20, Search).Grow();
            _page.Put(Ui.Row(6, f, Ui.Button("Chercher", Search, true)), found);
            var d = await Open("amis");
            if (d == null) return;
            Asks = d.L("recues").Count;
            Nav();
            if (Asks > 0) _page.Put(Ui.Label($"Demandes reçues ({Asks})", 17, 700));
            foreach (Obj g in d.L("recues"))
                _page.Put(Ui.Row(8, Who(g), Ui.Spacer(), Ui.Button("Accepter", async () => { if (await Ask("repondre", ("id", g.S("id")), ("oui", true)) != null) Go("amis"); }, true), Ui.Button("Refuser", async () => { if (await Ask("repondre", ("id", g.S("id")), ("oui", false)) != null) Go("amis"); })).Class("fond"));
            var all = d.L("amis").Cast<Obj>().ToList();
            bool Here(Obj a) => a.S("presence") != "hors_ligne" && a.S("presence") != "";
            void Group(string name, IEnumerable<Obj> l, bool always = false)
            {
                var got = l.ToList();
                if (got.Count == 0 && !always) return;
                _page.Put(Ui.Label($"{name} ({got.Count})", 17, 700));
                foreach (var g in got) _page.Put(Friend(g));
            }
            Group("Meilleurs amis", all.Where(a => a.B("proche")));
            Group("Amis en ligne", all.Where(a => !a.B("proche") && Here(a)));
            Group("Amis hors ligne", all.Where(a => !a.B("proche") && !Here(a)));
            if (d.L("amis").Count == 0) _page.Put(Ui.Para("Cherchez un nom ci-dessus, ou touchez une personne dans le monde 3D puis « Profil YAMIN »."));
            if (d.L("envoyees").Count > 0) _page.Put(Ui.Label("Demandes envoyées", 17, 700));
            foreach (Obj g in d.L("envoyees")) _page.Put(Ui.Row(8, Who(g, "En attente"), Ui.Spacer(), Ui.Button("Annuler la demande", async () => { if (await Ask("retirer", ("id", g.S("id"))) != null) Go("amis"); })).Class("fond"));
            _page.Put(Ui.Flow(8, Ui.Button("YAM Links", () => Go("liens")), Ui.Button("Personnes bloquées", () => Go("bloques"))));
        }

        VisualElement Friend(Obj g)
        {
            var id = g.S("id");
            var row = Ui.Row(8, Who(g), Ui.Spacer());
            if (g.B("rejoindre")) row.Put(Ui.Button("Rejoindre", () => Join(id), true));
            if (g.S("presence") != "hors_ligne" && !Fenetre.Low) row.Put(Ui.Button("Inviter ici", () => Invite(g)));
            row.Put(Ui.Button("Message", () => Go("messages", id)), Star(id, g.B("proche"), () => Go("amis")));
            return row.Class("fond");
        }

        Button Star(string id, bool on, Action done) => Ui.IconButton("star", on ? "Retirer des meilleurs amis" : "Mettre dans mes meilleurs amis", async () => { if (await Ask("proche", ("id", id), ("oui", !on)) != null) done(); }, "", 20).Pressed(on);

        async void Join(string id)
        {
            var d = await Ask("rejoindre", ("id", id));
            if (d == null) return;
            if (d.S("lieu") == Partie.Room.S("id")) { Partie.Say("Vous êtes déjà au même endroit."); return; }
            _hud.Travel(d.S("lieu"));
        }

        // --- Messages ---------------------------------------------------------------------------------------------------

        async void Talks(bool last = false)
        {
            if (Partie.Quiet) { _page.Put(Card(Ui.Para(Hud.NoChat))); return; }
            _heard = _ => Go("messages");
            var d = await Open("conversations");
            if (d == null) return;
            var l = d.L("conversations").Cast<Obj>().ToList();
            Mails = l.Sum(c => c.I("nouveaux"));
            Nav();
            if (last && l.FirstOrDefault(c => c.S("dernier") != "") is Obj now) { Go("messages", now.S("id")); return; }
            if (l.Count == 0) { _page.Put(Card(Ui.Para("Les messages privés s'échangent entre amis. Ajoutez d'abord une personne."), Ui.Button("Voir mes amis", () => Go("amis"), true))); return; }
            foreach (var c in l)
            {
                var id = c.S("id");
                var text = c.S("dernier") == "" ? "Aucun message" : (c.B("de_moi") ? "Vous : " : "") + Langue.Dit(c.S("dernier"));
                var row = Ui.Row(10, Face(c, 44), Ui.Col(1, Ui.Row(8, Named(c, 16), State(c.S("presence"))), Ui.Label(text, 14, c.I("nouveaux") > 0 ? 700 : 500, "doux").Class("une-ligne")).Grow(), c.I("t") > 0 ? Ui.Label(Ago(c.I("t")), 13, 500, "doux") : null, c.I("nouveaux") > 0 ? Badge(c.I("nouveaux")) : null);
                var b = Ui.Button("", () => Go("messages", id));
                b.style.paddingTop = b.style.paddingBottom = 8;
                b.style.alignItems = Align.Stretch;
                b.style.unityTextAlign = Ui.Aligned;
                b.Add(row.Ghost());
                _page.Put(b.Hint("Conversation avec " + Langue.Brut(c.S("nom"))));
            }
        }

        async void Talk(string id)
        {
            _talk = id;
            if (Partie.Quiet) { _page.Put(Card(Ui.Para(Hud.NoChat))); return; }
            var d = await Open("messages", ("id", id), ("avant", 0));
            if (d == null) return;
            CountAgain();
            var list = Ui.Col(6);
            var area = Ui.Scroll(list, 360);
            async void Seen() { if (await Ask("messages", ("id", id), ("avant", 0)) != null) CountAgain(); }
            void End() => area.schedule.Execute(() => area.scrollOffset = new Vector2(0, 99999)).StartingIn(40);
            VisualElement Bubble(Obj m)
            {
                bool mine = m.B("moi");
                var t = Ui.Label(Langue.Dit(m.S("texte")), 16).Class("mot", mine ? "mot-moi" : "");
                var col = Ui.Col(2, t, Ui.Label(Ago(m.I("t")), 12, 500, "doux"));
                col.style.alignItems = mine ? Align.FlexEnd : Align.FlexStart;
                if (mine) return col;
                var row = Ui.Row(4, col, Ui.IconButton("shield", "Signaler ce message", () => Report("message", m.I("id").ToString(), "ce message", () => Go("messages", id)), "", 16));
                return row;
            }
            void Fill(Obj from, bool before)
            {
                int at = 0;
                foreach (Obj m in from.L("messages")) { var b = Bubble(m); b.style.marginTop = 6; if (before) list.Insert(at++, b); else list.Add(b); }
                if (!from.B("suite")) return;
                int first = ((Obj)from.L("messages")[0]).I("id");
                Button older = null;
                older = Ui.Button("Messages plus anciens", async () => { older.RemoveFromHierarchy(); if (await Ask("messages", ("id", id), ("avant", first)) is Obj more) Fill(more, true); });
                list.Insert(0, older);
            }
            Fill(d, false);
            var hello = Ui.Para("Dites bonjour !");
            if (list.childCount == 0) list.Put(hello);
            async void Say(string t)
            {
                if (t.Trim() == "" || !(await Ask("ecrire", ("id", id), ("texte", t)) is Obj r)) return;
                r["moi"] = true;
                hello.RemoveFromHierarchy();
                var b = Bubble(r);
                b.style.marginTop = 6;
                list.Add(b);
                if (_field != null) _field.value = "";
                End();
            }
            _heard = m =>
            {
                if (m.S("id") != id) return;
                hello.RemoveFromHierarchy();
                var b = Bubble(new Obj { ["id"] = m.I("n"), ["texte"] = m.S("texte"), ["t"] = m.I("t") });
                b.style.marginTop = 6;
                list.Add(b);
                End();
                Seen();
            };
            _page.Put(Ui.Row(8, Ui.IconButton("left", "Toutes les conversations", () => Go("messages")), Who(d.O("ami"))), area);
            _field = null;
            if (Partie.Profile.B("guided")) _page.Put(Phrases(Say));
            else
            {
                _field = Ui.Field("Écrire un message privé", 400, () => Say(_field.value)).Grow();
                _page.Put(Ui.Row(6, _field, Ui.IconButton("send", "Envoyer le message privé", () => Say(_field.value), "", 20)));
            }
            End();
        }

        TextField _field;

        // --- Notifications ------------------------------------------------------------------------------------------------

        async void News()
        {
            var d = await Open("avis");
            if (d == null) return;
            Notes = 0;
            Nav();
            _hud.ShowNews();
            if (d.L("avis").Count == 0) _page.Put(Card(Ui.Para("Aucune notification pour le moment.")));
            foreach (Obj a in d.L("avis"))
            {
                var who = a.O("de");
                var kind = a.S("genre");
                var row = Ui.Row(8, Who(who, Says(kind) + ", " + Ago(a.I("t"))), Ui.Spacer());
                if (!a.B("lu")) row.Put(Ui.Label("Nouveau", 13, 700, "prune"));
                row.Put(kind == "demande" ? Ui.Button("Répondre", () => Go("amis"), true) : kind == "lien" ? Ui.Button("Répondre", () => Go("liens"), true) : kind == "lien_oui" ? Ui.Button("Voir", () => Go("liens")) : kind == "ami" ? Ui.Button("Écrire", () => Go("messages", who.S("id"))) : Ui.Button("Voir", () => One(a.I("cible"))));
                _page.Put(row.Class("fond"));
            }
        }

        public static string Says(string kind) => kind switch
        {
            "demande" => "vous demande en ami", "ami" => "a accepté votre demande", "reaction" => "a réagi à votre publication", "commentaire" => "a commenté votre publication", "partage" => "a partagé votre publication", "lien" => "vous propose un lien", "lien_oui" => "a accepté votre lien", "invitation" => "vous invite", _ => "vous a écrit",
        };

        /// Une de mes publications, seule.
        async void One(int id)
        {
            _turn++;
            _page.Clear();
            var d = await Open("fil", ("genre", Partie.Me), ("avant", id + 1));
            if (d == null) return;
            _page.Put(Ui.Button("Retour aux notifications", () => Go("avis")), d.L("publications").Cast<Obj>().FirstOrDefault(p => p.I("id") == id) is Obj p ? Post(p) : Card(Ui.Para("Cette publication n'est plus disponible.")));
        }

        // --- Profils ---------------------------------------------------------------------------------------------------------

        async void Profile(string id)
        {
            var d = await Open("profil", ("id", id));
            if (d == null) return;
            bool me = d.B("moi");
            id = d.S("id");
            var top = new Banniere(d.I("banniere"), Wide, Fenetre.Low ? 70 : 130);
            var text = Ui.Col(3, Named(d, 24), d.S("role") == "admin" ? Ui.Label(me ? "ADMIN · YVIP permanent" : "ADMIN", 14, 700, "prune") : me && d.I("jours") > 0 ? Ui.Label($"YVIP : encore {Many(d.I("jours"), "jour")}", 14, 700, "prune") : null, Ui.Row(10, State(me ? d.S("statut") : d.S("presence")), Ui.Label("Niveau " + d.I("niveau"), 14, 700, "prune"), d.B("ouvert") ? Ui.Label($"{Many(d.I("amis"), "ami")} · {Many(d.I("publications"), "publication")}", 14, 500, "doux") : null));
            var acts = Ui.Flow(8);
            if (me) acts.Put(Ui.Button("Modifier mon profil", () => Go("reglages"), true), Ui.Button("Changer d'avatar", () => _hud.Open("studio")), Ui.Button("Handicap et équipements", () => _hud.AccessWindow()), Ui.Button("Mes albums", () => Go("albums")), Ui.Button("Mes liens", () => Go("liens")), Ui.Button("Mon YVIP", () => _hud.VipWindow()));
            else
            {
                void Then(string a, params (string, object)[] f) => _ = Next(a, f);
                async Task Next(string a, (string, object)[] f) { if (await Ask(a, f) != null) Go("profil", id); }
                if (d.B("ami"))
                {
                    if (d.B("rejoindre")) acts.Put(Ui.Button("Rejoindre", () => Join(id), true));
                    acts.Put(Ui.Button("Message", () => Go("messages", id)), Star(id, d.B("proche"), () => Go("profil", id)), Ui.Button("Proposer un lien", () => Go("liens", id)), d.S("presence") != "hors_ligne" ? Ui.Button("Inviter ici", () => Invite(d)) : null, Twice("Retirer de mes amis", () => Then("retirer", ("id", id))));
                }
                else if (d.S("demande") == "recue") acts.Put(Ui.Button("Accepter sa demande", () => Then("repondre", ("id", id), ("oui", true)), true));
                else if (d.S("demande") == "envoyee") acts.Put(Ui.Button("Annuler ma demande", () => Then("retirer", ("id", id))));
                else acts.Put(Ui.Button("Ajouter en ami", () => Then("demander", ("id", id)), true));
                acts.Put(Ui.Button("Signaler", () => Report("profil", id, Langue.Brut(d.S("nom")), () => Go("profil", id))), Twice("Bloquer", async () => { if (await Ask("bloquer", ("id", id)) != null) { Partie.Say(Langue.Brut(d.S("nom")) + " est bloqué. Vous ne vous voyez plus."); Go("amis"); } }));
                if (Roles.Admin) acts.Put(Hud.Danger("Bannir", () => Jeu.Ecran.BanPlayerWindow(id, d.S("nom"))));
            }
            VisualElement body;
            var path = Reglages.S("model");
            if (me && !Fenetre.Low)
            {
                // Son propre avatar, importé ou non, en vrai. Les autres voient l'avatar YAM : un fichier VRM ne quitte jamais l'appareil.
                var s = new Scene(170, 220) { name = "mon avatar" };
                s.Avatar.SetLook(Partie.Profile.O("look"));
                if (path != "" && Modele.Exists(path)) { s.Avatar.SetStyle(Penderie.LoadStyle(path)); _ = s.Avatar.Use(path); }
                body = Ui.Row(16, s, Ui.Col(10, text, d.S("bio") != "" ? Ui.Label(Langue.Dit(d.S("bio")), 16) : Ui.Para("Ajoutez quelques mots sur vous."), acts).Grow());
            }
            else body = Ui.Col(10, Ui.Row(12, Face(d, 64), text), d.S("bio") != "" ? Ui.Label(Langue.Dit(d.S("bio")), 16) : null, acts);
            var card = body.Class("fond");
            if (Modules.Vip("cards", d.S("carte")) is Obj paint) card = Painted(body, paint);
            _page.Put(top, card);
            Ties_(d.L("liens"));
            if (!d.B("ouvert")) { _page.Put(Card(Ui.Para("Ce profil est réservé à ses amis."))); return; }
            _page.Put(Ui.Label("Publications", 17, 700));
            await Feed(_page, id);
        }

        async void Options_()
        {
            var d = await Open("profil", ("id", ""));
            if (d == null) return;
            async void Save()
            {
                if (await Ask("regler", ("bio", d.S("bio")), ("banniere", d.I("banniere")), ("statut", d.S("statut")), ("trouvable", d.B("trouvable")), ("demandes", d.B("demandes")), ("rejoindre", d.B("rejoindre")), ("profil", d.S("profil"))) == null) return;
                Partie.Say("Profil enregistré");
            }
            VisualElement Yes(string title, string about, string key) => Ui.Row(10, Ui.Col(0, Ui.Label(title, 16, 700), Ui.Para(about, 14)).Grow(), new Bascule(d.B(key), on => { d[key] = on; Save(); }) { name = title });
            var bans = Ui.Flow(8);
            void Bans()
            {
                bans.Clear();
                for (int i = 0; i < Banniere.Count; i++)
                {
                    int k = i;
                    var b = Ui.Button("", () => { d["banniere"] = k; Bans(); Save(); }).Pressed(d.I("banniere") == k);
                    if (k >= Banniere.Free) { var gold = new Icone("yvip", 18); gold.style.position = Position.Absolute; (gold.style.top, gold.style.right) = (2, 2); b.SetEnabled(Yvip.On); b.RegisterCallback<AttachToPanelEvent>(_ => { gold.RemoveFromHierarchy(); b.Add(gold); }); }
                    b.style.paddingLeft = b.style.paddingRight = b.style.paddingTop = b.style.paddingBottom = 5;
                    b.Add(new Banniere(k, 116, 44));
                    b.name = "Bannière " + (k + 1);
                    bans.Put(b);
                }
            }
            Bans();
            _page.Put(Ui.Row(8, Ui.IconButton("left", "Retour à mon profil", () => Go("profil")), Ui.Label("Modifier mon profil", 20, 700)), Ui.Label("Statut", 16, 700), Ui.Segments(new[] { "en_ligne", "absent", "occupe", "invisible" }.Select(s => (s, States[s].name)), d.S("statut"), s => { d["statut"] = s; Save(); }, 40), Ui.Para("Occupé : les nouvelles arrivent sans message à l'écran. Invisible : vos amis vous voient hors ligne.", 14), Ui.Label("Biographie", 16, 700));
            if (Partie.Quiet) _page.Put(Ui.Para(Hud.NoChat, 14));
            else if (Partie.Profile.B("guided")) _page.Put(Ui.Para("Le chat guidé est actif : la biographie se choisit parmi les phrases prêtes."), Phrases(t => { d["bio"] = t; Save(); }));
            else
            {
                var bio = Writing("Quelques mots sur vous", 160);
                bio.value = d.S("bio");
                _page.Put(bio, Ui.Row(0, Ui.Button("Enregistrer la biographie", () => { d["bio"] = bio.value; Save(); }, true)));
            }
            _page.Put(Ui.Label("Bannière", 16, 700), bans, Ui.Label("Confidentialité", 18, 700),
                Ui.Col(4, Ui.Label("Qui voit mon profil et mes publications", 16, 700), Ui.Segments(new[] { ("tous", "Tout le monde"), ("amis", "Mes amis seulement") }, d.S("profil"), v => { d["profil"] = v; Save(); }, 40)),
                Yes("On peut me trouver par mon nom", "Dans la recherche de YAMIN.", "trouvable"), Yes("Accepter les demandes d'amis", "Personne d'autre ne peut vous écrire en privé.", "demandes"), Yes("Mes amis peuvent me rejoindre", "Ils arrivent dans le lieu où vous êtes, si vous êtes en ligne ou absent.", "rejoindre"),
                Ui.Label("Apparence", 18, 700));
            Hud.Looks(_page);
        }

        // --- Albums --------------------------------------------------------------------------------------------------------------

        async void Albums()
        {
            float w = Fenetre.Low ? 148 : 200, h = w * 0.62f;
            var files = Photos.Local();
            _page.Put(Ui.Row(8, Ui.Button("Prendre une photo", _hud.CameraMode, true), Ui.Spacer(), Ui.Para(Partie.Offline ? $"{files.Count} sur {Photos.Place} photos" : "")));
            if (!Partie.Offline)
            {
                var d = await Open("album");
                if (d == null) return;
                var all = d.L("photos").Cast<Obj>().ToList();
                _page.Put(Ui.Para($"Vos albums YAMIN : {all.Count} sur {d.I("place")} photos. Elles restent privées tant qu'elles ne sont pas publiées."));
                foreach (var g in all.GroupBy(p => p.S("album")).OrderBy(g => g.Key, StringComparer.CurrentCulture))
                {
                    var grid = Ui.Flow(8);
                    foreach (var p in g) grid.Put(Tile(new Photo(p.S("id"), w - 12, h), "Photo du " + Day(p.I("t")), () => View_(p)));
                    _page.Put(Ui.Label(g.Key == "" ? "Mes photos" : g.Key, 17, 700), grid);
                }
                if (all.Count == 0) _page.Put(Card(Ui.Para("Vos photos YAM Camera apparaîtront ici.")));
                if (files.Count == 0) return;
                _page.Put(Ui.Label("Album de cet appareil", 17, 700));
            }
            if (files.Count == 0) { _page.Put(Card(Ui.Para("L'album de cet appareil est vide. Prenez une photo, puis choisissez « Mes albums »."))); return; }
            var local = Ui.Flow(8);
            foreach (var f in files) local.Put(Tile(Photo.FromFile(f, w - 12, h), "Photo de l'appareil", () => ViewFile(f)));
            _page.Put(local, Ui.Para("Ces photos restent sur cet appareil et ne peuvent pas être publiées ensuite : YAMIN n'accepte que les photos envoyées juste après la prise.", 14));
        }

        static string Day(int t) => DateTimeOffset.FromUnixTimeSeconds(t).ToLocalTime().DateTime.Day(true);

        static Button Tile(VisualElement pic, string name, Action go)
        {
            var b = Ui.Button("", go);
            b.style.paddingLeft = b.style.paddingRight = b.style.paddingTop = b.style.paddingBottom = 5;
            b.Add(pic);
            return b.Hint(name);
        }

        /// Les photos vivent en JPEG ; « Mon appareil » donne toujours un PNG.
        static async void Export(byte[] jpg, string name)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
            string bad = jpg != null && t.LoadImage(jpg) ? await Appareil.Garder(name + ".png", t.EncodeToPNG()) : "Photo indisponible.";
            UnityEngine.Object.Destroy(t);
            Partie.Say(bad == "" ? Appareil.Lieu : bad, bad == "" ? "info" : "error");
        }

        void View_(Obj p)
        {
            _turn++;
            _page.Clear();
            var id = p.S("id");
            float k = Mathf.Min(Mathf.Min(640, Wide - 40) / Mathf.Max(1, p.I("large")), (Fenetre.Low ? 170 : 380f) / Mathf.Max(1, p.I("haut")));
            var name = Ui.Field("Nom de l'album", 24, null).Size(220);
            name.value = p.S("album");
            var people = string.Join(", ", p.L("gens").OfType<string>().Take(8));
            _page.Put(Ui.Row(8, Ui.IconButton("left", "Retour aux albums", () => Go("albums")), Ui.Label(p.S("lieu") + ", " + Day(p.I("t")), 17, 700)), new Photo(id, p.I("large") * k, p.I("haut") * k) { name = "photo ouverte" },
                people != "" ? Ui.Para("Présents : " + people, 14) : null,
                Ui.Flow(8, Ui.Button("Publier", () => Go("publier", id), true), Ui.Button("Mon appareil", async () => Export(await Photos.Get(id), "YAM-World-" + DateTimeOffset.FromUnixTimeSeconds(p.I("t")).ToLocalTime().ToString("yyyy-MM-dd-HH-mm-ss"))), Twice("Effacer", async () => { if (await Ask("jeter", ("id", id)) != null) Go("albums"); })),
                Partie.Profile.B("guided") ? null : Ui.Row(6, name, Ui.Button("Ranger dans cet album", async () => { if (await Ask("ranger", ("id", id), ("album", name.value)) != null) { Partie.Say("Photo rangée"); Go("albums"); } })),
                Ui.Para("Effacer une photo efface aussi vos publications qui la montrent.", 14));
        }

        void ViewFile(string file)
        {
            _turn++;
            _page.Clear();
            _page.Put(Ui.IconButton("left", "Retour aux albums", () => Go("albums")), Photo.FromFile(file, Mathf.Min(600, Wide - 40), Fenetre.Low ? 170 : 340), Ui.Flow(8, Ui.Button("Mon appareil", () => Export(System.IO.File.Exists(file) ? System.IO.File.ReadAllBytes(file) : null, System.IO.Path.GetFileNameWithoutExtension(file)), true), Twice("Effacer", () => { Photos.Drop(file); Go("albums"); })));
        }

        // --- Actualités ---------------------------------------------------------------------------------------------------------------

        async void Official()
        {
            _page.Put(Ui.Label("Événements YAM World", 18, 700));
            for (int i = 0; i < 3; i++)
            {
                var ev = Catalogue.EventAt(Partie.Now + i * Catalogue.EventLength);
                int min = (int)Math.Ceiling(Math.Max(0, ev.F("ends_at") - (i == 0 ? 0 : Catalogue.EventLength) - Partie.Now) / 60);
                _page.Put(Ui.Row(10, new Icone("star", 26, "prune"), Ui.Col(1, Ui.Label(ev.S("name"), 16, 700), Ui.Para(i == 0 ? $"En cours, encore {min} min" : $"Dans {min} min", 14)).Grow(), i == 0 ? Ui.Button("Voir l'agenda", () => _hud.Open("events"), true) : null).Class("fond"));
            }
            _page.Put(Ui.Label("Annonces officielles", 18, 700));
            if (Partie.Offline) { _page.Put(Card(Ui.Para("Les annonces s'affichent en ligne."))); return; }
            await Feed(_page, "officiel");
        }

        // --- Nouvelles reçues pendant que la fenêtre est ouverte ---------------------------------------------------------------------------

        async void CountAgain() { await Count(); if (panel != null) Nav(); }

        public static async Task Count()
        {
            if (Partie.Offline || Partie.Profile.S("name") == "") { Notes = Mails = Asks = Ties = 0; Jeu.Ecran?.ShowNews(); return; }
            var r = await Partie.Act("yamin_nombre", null, true);
            if (!r.B("ok")) return;
            var d = r.O("data");
            (Notes, Mails, Asks, Ties) = (d.I("avis"), d.I("messages"), d.I("demandes"), d.I("liens"));
            Jeu.Ecran?.ShowNews();
        }

        /// Vrai si la nouvelle est déjà visible dans cette page.
        public bool Hear(Obj d)
        {
            bool here = d.S("genre") == "message" && _talk != "" && _talk == d.S("id");
            if (!here) CountAgain(); // sinon la conversation compte elle-même, une fois le message lu
            if (d.S("genre") == "message") _heard?.Invoke(d);
            return here;
        }
    }

    /// Bannières de profil, dessinées par le jeu : douze motifs originaux, et trois dorés pour les membres YVIP.
    public class Banniere : VisualElement
    {
        static readonly (string a, string b, string c)[] Sets =
        {
            ("7d4a9c", "ff9a5c", "ffe3c2"), ("0b7399", "7fe0d8", "ffffff"), ("2f8f4e", "c9e26a", "fff6cf"), ("b0305c", "ffb3c7", "fff0f5"), ("33206b", "8a5cf0", "ffd86b"), ("d9762b", "ffd27a", "7a2f1c"),
            ("16213f", "3f6fd1", "bfe0ff"), ("5a2b1c", "c98a55", "ffe9cc"), ("0e4d4a", "3fb59a", "ffe27a"), ("3b3b46", "9a9aa8", "ffffff"), ("a62b8a", "ff8ad8", "7ad8ff"), ("1c5b2f", "7ab84a", "ff9a5c"),
            ("8a5a12", "f3cf6b", "fff8e0"), ("b5742a", "ffe3a8", "fffdf2"), ("2a1d08", "c98f2a", "ffe6a6"),
        };
        /// Les suivantes sont réservées aux membres YVIP.
        public const int Free = 12;
        public static int Count => Sets.Length;

        public Banniere(int k, float w, float h)
        {
            k = Mathf.Clamp(k, 0, Count - 1);
            this.Size(w, h).Ghost();
            style.maxWidth = Length.Percent(100);
            style.flexShrink = 0;
            style.overflow = Overflow.Hidden;
            float r = Mathf.Min(18, h * 0.25f);
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = r;
            var art = new VisualElement().Stretch().Ghost();
            art.generateVisualContent += c => Draw(c, k);
            Add(art);
        }

        static void Draw(MeshGenerationContext c, int k)
        {
            float w = c.visualElement.contentRect.width, h = c.visualElement.contentRect.height;
            if (float.IsNaN(w) || w < 4) return;
            Color a = Catalogue.Col(Sets[k].a), b = Catalogue.Col(Sets[k].b), ink = Catalogue.Col(Sets[k].c);
            var m = c.Allocate(4, 6);
            m.SetNextVertex(new Vertex { position = new Vector3(0, 0, Vertex.nearZ), tint = a });
            m.SetNextVertex(new Vertex { position = new Vector3(w, 0, Vertex.nearZ), tint = Color.Lerp(a, b, 0.7f) });
            m.SetNextVertex(new Vertex { position = new Vector3(w, h, Vertex.nearZ), tint = b });
            m.SetNextVertex(new Vertex { position = new Vector3(0, h, Vertex.nearZ), tint = Color.Lerp(a, b, 0.3f) });
            foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) m.SetNextIndex(i);
            var p = c.painter2D;
            p.lineCap = LineCap.Round;
            float u = h / 100;
            var rnd = new System.Random(k * 31 + 7);
            float R() => (float)rnd.NextDouble();
            Color Soft(float t) => new Color(ink.r, ink.g, ink.b, t);
            int n = Mathf.Clamp((int)(w / (26 * u)), 5, 60);
            void Dot(float x, float y, float r, Color q) { p.fillColor = q; p.BeginPath(); p.Arc(new Vector2(x, y), r, 0, 360); p.Fill(); }
            void Ring(float x, float y, float r, Color q, float t) { p.strokeColor = q; p.lineWidth = t; p.BeginPath(); p.Arc(new Vector2(x, y), r, 0, 360); p.Stroke(); }
            void Wave(float y, float tall, float len, Color q, float t)
            {
                p.strokeColor = q;
                p.lineWidth = t;
                p.BeginPath();
                p.MoveTo(new Vector2(0, y));
                for (float x = 0; x <= w + 8; x += 8) p.LineTo(new Vector2(x, y + Mathf.Sin(x / (len * u)) * tall * u));
                p.Stroke();
            }
            void Tri(float x, float y, float s, Color q) { p.fillColor = q; p.BeginPath(); p.MoveTo(new Vector2(x, y - s)); p.LineTo(new Vector2(x + s, y + s)); p.LineTo(new Vector2(x - s, y + s)); p.ClosePath(); p.Fill(); }
            switch (k % 6)
            {
                case 0: for (int i = 0; i < n; i++) Dot(R() * w, R() * h, (4 + 14 * R()) * u, Soft(0.12f + 0.25f * R())); break;
                case 1: for (int i = 0; i < 5; i++) Wave((20 + i * 17) * u, 7, 16 + 3 * i, Soft(0.5f - i * 0.07f), 4 * u); break;
                case 2: for (float x = 0; x < w + 30 * u; x += 34 * u) Tri(x, 82 * u, (18 + 14 * R()) * u, Soft(0.18f + 0.2f * R())); Dot(w * 0.82f, 28 * u, 13 * u, Soft(0.7f)); break;
                case 3: for (int i = 0; i < n; i++) Ring(R() * w, R() * h, (6 + 16 * R()) * u, Soft(0.2f + 0.25f * R()), 3 * u); break;
                case 4: for (int i = 0; i < n * 2; i++) Dot(R() * w, R() * h, (1 + 2.2f * R()) * u, Soft(0.4f + 0.5f * R())); Ring(w * 0.75f, 46 * u, 22 * u, Soft(0.7f), 4 * u); Dot(w * 0.75f, 46 * u, 13 * u, Soft(0.55f)); break;
                default: for (float x = 12 * u; x < w; x += 26 * u) for (float y = 14 * u; y < h; y += 26 * u) Dot(x, y, 4.5f * u, Soft(0.28f)); Wave(60 * u, 14, 30, Soft(0.6f), 6 * u); break;
            }
        }
    }

    /// YAMIN dans l'interface du jeu.
    public partial class Hud
    {
        Label _news;

        public void YaminWindow(string tab = "fil", string arg = "")
        {
            EndCamera();
            Apercu.TrimFaces();
            var w = ShowWindow("YAMIN", 880);
            var y = new Yamin(this);
            w.Body.Put(y);
            y.Go(tab, arg);
        }

        public void ShowNews()
        {
            if (_news == null) return;
            int n = Yamin.Notes + Yamin.Mails + Yamin.Asks + Yamin.Ties;
            _news.Words(n > 99 ? "99+" : n.ToString());
            _news.Show(n > 0);
        }

        /// Une nouvelle de YAMIN arrive pendant le jeu.
        void OnYamin(Obj d)
        {
            if (d.S("genre") == "invitation") { InviteWindow(d); return; }
            if (Window?.Q<Yamin>() is Yamin open) { if (open.Hear(d)) return; }
            else _ = Yamin.Count();
            if (!d.B("calme")) Partie.Say(d.S("genre") == "message" ? $"{Langue.Brut(d.S("nom"))} : {Langue.Dit(d.S("texte"))}" : $"{Langue.Brut(d.S("nom"))} {Yamin.Says(d.S("genre"))}");
        }

        /// Clair, sombre ou RGB, avec sa couleur. Le même choix vaut pour YAM World, YAMIN et YAM Shop.
        public static void Looks(Pile body)
        {
            var rgb = Ui.Col(6);
            void Colors() { rgb.Clear(); if (Reglages.S("skin") == "rgb") Hues(rgb); }
            Colors();
            body.Put(Ui.Segments(new[] { ("verre", "Liquid Glass clair"), ("verre_sombre", "Liquid Glass sombre"), ("rgb", "RGB personnalisé") }, Reglages.S("skin"), v => { Yvip.Plain(v); Colors(); }, 40), rgb,
                Ui.Label("Thèmes YVIP", 16, 700));
            VipThemes(body);
            body.Put(
                Pref("Sans animations ni clignotements", "Coupe les mouvements du décor et des thèmes, et les transitions.", "calm"));
        }

        /// Couleur du thème RGB : arc-en-ciel, ou la sienne par trois curseurs.
        static void Hues(Pile box)
        {
            void Colors()
            {
                box.Clear();
                bool own = Reglages.S("teinte") != "";
                var now = own ? Catalogue.Col(Reglages.S("teinte")) : new Color(0.44f, 0.3f, 0.96f);
                box.Put(Switch("Arc-en-ciel", "Les contours changent lentement de couleur. Désactivé, vous choisissez la vôtre.", !own, on => { Reglages.Put("teinte", on ? "" : ColorUtility.ToHtmlStringRGB(now).ToLowerInvariant()); Colors(); }));
                if (!own) return;
                foreach (var (name, i) in new[] { ("Rouge", 0), ("Vert", 1), ("Bleu", 2) })
                    box.Put(Ui.Slider(name, 0, 255, now[i] * 255, v => { now[i] = v / 255; Reglages.Put("teinte", ColorUtility.ToHtmlStringRGB(now).ToLowerInvariant()); }));
            }
            Colors();
        }
    }
}
