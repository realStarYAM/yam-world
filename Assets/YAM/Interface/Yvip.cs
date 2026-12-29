using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Rôles envoyés par le serveur : ADMIN, puis YVIP, puis NORMAL. L'appareil les affiche, il ne les décide jamais : chaque action est revérifiée là-bas.
    public static class Roles
    {
        /// Hors ligne, personne n'est ADMIN.
        public static bool Admin => !Partie.Offline && Partie.Profile.S("role") == "admin";
        public static string Mine => Admin ? "admin" : Yvip.On ? "yvip" : "normal";
        public static int Have(string cur) => Admin ? int.MaxValue : Partie.Profile.I(cur == "iams" ? "iams" : "coins");
        public static string Sum(string cur) => Admin ? "illimités" : Ui.Count(Have(cur));
        /// Solde affiché : le symbole infini quand il est illimité. Il est dessiné, car la police du jeu ne l'a pas.
        public static VisualElement Purse(string cur, float size, string after = "")
        {
            if (!Admin) return Ui.Label(Sum(cur) + after, size, 700);
            var sign = new Icone("infini", size * 1.5f) { name = "solde infini" };
            return after == "" ? sign : Ui.Row(6, sign, Ui.Label(after.Trim(), size, 700)).Ghost();
        }
        public static string Name(string role) => role == "admin" ? "Badge ADMIN" : "Badge YVIP";

        static readonly Color Vert = Catalogue.Col("63e39a"), Or = Catalogue.Col("ffd36b"), Blanc = Color.white;

        /// Une ligne du tchat public : ADMIN en vert et or, YVIP en or, NORMAL en blanc.
        public static VisualElement Say(string role, string name, string text, float size)
        {
            if (role == "admin")
            {
                var who = Ui.Label(Langue.Brut(name), size, 700);
                var words = Ui.Label(text, size, 600);
                who.style.color = Or;
                words.style.color = Vert;
                var both = Ui.Row(6, new Icone("admin", size * 1.5f) { name = Name(role) }, Ui.Col(0, who, words).Grow());
                both.style.alignItems = Align.FlexStart;
                both.name = "tchat admin";
                return both;
            }
            var l = Ui.Label($"{Langue.Brut(name)} : {text}", size);
            l.style.color = role == "yvip" ? Or : Blanc;
            if (role != "yvip") { l.name = "tchat normal"; return l; }
            var row = Ui.Row(6, new Icone("yvip", size * 1.3f) { name = Name(role) }, l.Grow());
            row.style.alignItems = Align.FlexStart;
            row.name = "tchat yvip";
            return row;
        }

        public static readonly Obj AdminBubble = new Obj { ["a"] = "0f4a32", ["b"] = "e8b94a", ["ink"] = "ffe08a" };
    }

    /// État YVIP de la personne qui joue, lu dans le profil envoyé par l'autorité. Rien ici ne donne de droit.
    public static class Yvip
    {
        const float TryFor = 30;
        static float _tryEnd;
        public static string Trying { get; private set; } = "";
        /// Un aperçu vient de se terminer.
        public static bool Ended;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Trying = ""; Ended = false; }

        static Obj Own => Partie.Profile.O("vip") ?? new Obj();
        public static bool On => Roles.Admin || Modules.VipOn(Partie.Profile, Partie.Now);
        /// Temps restant, en toutes lettres.
        public static string Left => Roles.Admin ? "permanent et illimité" : "encore " + Many(Days, "jour");
        public static int Days => Modules.VipDays(Partie.Profile, Partie.Now);
        public static string Until => DateTimeOffset.FromUnixTimeSeconds(Own.I("until")).ToLocalTime().DateTime.Day(true, Langue.Id == "fr" ? " à " : " ");
        public static string Get(string key) => On ? Own.S(key) : "";
        public static string Bubble => Get("bubble");
        public static bool Pet => Partie.Profile.O("missions")?.L("active").Cast<Obj>().Any(a => Modules.Missions.O(a.S("id"))?.B("pet") == true) ?? false;
        /// Une mission de ce genre est-elle en cours ?
        public static bool Doing(string kind) => Partie.Profile.O("missions")?.L("active").Cast<Obj>().Any(a => Modules.Missions.O(a.S("id"))?.S("kind") == kind) ?? false;

        /// Thème doré affiché en ce moment, ou vide pour le thème habituel.
        public static string Skin
        {
            get
            {
                if (Trying != "" && Time.unscaledTime > _tryEnd) { Trying = ""; Ended = true; }
                return Trying != "" ? Trying : Get("theme");
            }
        }

        public static void Try(string id) { Trying = id; _tryEnd = Time.unscaledTime + TryFor; Ended = false; }
        public static void StopTry() => Trying = "";

        public static async Task<bool> Style(string key, string value)
        {
            string V(string k) => k == key ? value : Get(k);
            return (await Partie.Act("vip_style", new Obj { ["theme"] = V("theme"), ["bubble"] = V("bubble"), ["card"] = V("card") })).B("ok");
        }

        /// Choisit un thème ordinaire. Un thème doré en service est rendu.
        public static void Plain(string skin)
        {
            StopTry();
            Reglages.Put("skin", skin);
            if (Get("theme") != "") _ = Style("theme", "");
        }

        public static void Paint(VisualElement e, Obj look)
        {
            e.style.backgroundColor = Catalogue.Col(look.S("a"));
            e.style.color = Catalogue.Col(look.S("ink"));
            var edge = Catalogue.Col(look.S("b"));
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = edge;
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = 2;
        }

        public static string Many(int n, string what) => $"{Ui.Count(n)} {what}{(n > 1 ? "s" : "")}";

        /// Durée courte : « 2 j 5 h », « 3 h 07 », « 12 min », « 40 s ».
        public static string Wait(double seconds)
        {
            int s = (int)Math.Ceiling(Math.Max(0, seconds));
            return s >= 86400 ? $"{s / 86400} j {s % 86400 / 3600} h" : s >= 3600 ? $"{s / 3600} h {s % 3600 / 60:00}" : s >= 60 ? $"{s / 60} min" + (s < 600 && s % 60 > 0 ? $" {s % 60:00}" : "") : $"{s} s";
        }

        /// Ce qui vient d'être reçu, en toutes lettres.
        public static string Got(Obj g)
        {
            var l = new System.Collections.Generic.List<string>();
            if (g == null) return "";
            if (g.I("coins") > 0) l.Add(Ui.Count(g.I("coins")) + " YAMS");
            if (g.I("iams") > 0) l.Add(Ui.Count(g.I("iams")) + " IAMS");
            if (g.S("item") != "") l.Add(Catalogue.Article(g.S("item"))?.S("name") ?? "");
            if (g.I("vip") > 0) l.Add(Many(g.I("vip"), "jour") + " YVIP");
            return l.Count < 3 ? string.Join(" et ", l) : string.Join(", ", l.Take(l.Count - 1)) + " et " + l[l.Count - 1];
        }

        /// Image d'une récompense : pièce, objet ou médaillon.
        public static VisualElement Gift(Obj g, float px)
        {
            if (g.S("item") != "") return Hud.Still(g.S("item"), px * 1.2f, px);
            var i = new Icone(g.I("vip") > 0 ? "yvip" : g.I("coins") > 0 ? "coin" : "iams", px * 0.8f);
            var box = new VisualElement().Size(px * 1.2f, px).Ghost();
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.Add(i);
            return box;
        }
    }

    public partial class Hud
    {
        // --- Fenêtre YVIP --------------------------------------------------------------------------

        public void VipWindow(string tab = "statut")
        {
            var w = ShowWindow("YVIP", 720);
            w.Body.Put(VipState(), Ui.Segments(new[] { ("statut", "Formules"), ("plus", "Avantages"), ("style", "Mon style") }, tab, t => VipWindow(t), 40));
            if (tab == "plus") VipGains(w.Body);
            else if (tab == "style") VipLooks(w.Body);
            else VipPlans(w.Body);
        }

        static VisualElement VipState()
        {
            var text = Ui.Col(2, Ui.Label(Roles.Admin ? "YVIP permanent et illimité" : Yvip.On ? "Vous êtes membre YVIP" : "Vous n'êtes pas membre YVIP", 19, 700), Ui.Para(Roles.Admin ? "Compte ADMIN : le YVIP n'expire jamais." : Yvip.On ? $"Encore {Yvip.Many(Yvip.Days, "jour")}, jusqu'au {Yvip.Until}." : "Le YVIP s'obtient avec des YAMS gagnés en jouant, ou en récompense.")).Grow();
            text.name = "durée YVIP";
            return Ui.Row(14, new Icone(Roles.Admin ? "admin" : "yvip", Fenetre.Low ? 44 : 60), text, Purse()).Class("fond");
        }

        void VipPlans(Pile body)
        {
            if (Roles.Admin) { body.Put(Ui.Para("Rien à acheter : tous les avantages YVIP sont ouverts en permanence.")); return; }
            var grid = Ui.Flow(10);
            foreach (Obj plan in Modules.Yvip.L("plans"))
            {
                int days = plan.I("days"), price = plan.I("price");
                var name = Yvip.Many(days, "jour");
                var b = Ui.Button("", () => Confirm("Devenir YVIP ?", new Icone("yvip", 70), "YVIP, " + name, price, "", order => Partie.Act("vip_buy", new Obj { ["days"] = days, ["price"] = price, ["order"] = order }), "YVIP activé : " + name, () => VipWindow())).Class("carte").Size(124, 124);
                b.name = "YVIP " + name;
                b.Add(Ui.Col(4, Ui.Label(name, 18, 700, "centre"), Ui.Price(price), Ui.Label(days == 1 ? "pour essayer" : $"{(price / (double)days).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))} YAMS par jour", 12, 500, "doux").Class("centre")).Ghost());
                b.style.justifyContent = Justify.Center;
                grid.Put(b);
            }
            body.Put(Ui.Label(Yvip.On ? "Prolonger" : "Choisir une durée", 17, 700), grid,
                Ui.Para("Les durées s'ajoutent. À la fin, le badge, les thèmes et les styles YVIP s'arrêtent, mais les vêtements, meubles et gestes achetés restent à vous. Aucun paiement en argent réel."));
        }

        void VipGains(Pile body)
        {
            void Gain(string icon, string name, string about, string go, Action open) => body.Put(Line(new Icone(icon, 30, "prune"), name, about, go == "" ? null : Ui.Button(go, open)));
            Gain("yvip", "Badge doré", "À côté de votre nom dans le jeu et sur votre profil YAMIN.", "", null);
            Gain("palette", "Thèmes Liquid Glass Or et RGB Or", "Toute l'interface de YAM World et de YAMIN.", "Voir", () => SettingsWindow(4, true));
            Gain("chat", "Bulles de chat et cartes de profil", "Cinq couleurs de bulles et cinq cartes.", "Choisir", () => VipWindow("style"));
            Gain("calendar", "Cases YVIP des calendriers", "Une deuxième case chaque jour.", "Ouvrir", () => CalendarWindow("", true));
            Gain("target", "Missions spéciales", "Soirée de gala et Sentier doré.", "Voir", MissionsWindow);
            Gain("shop", "Rayon YVIP", "Vêtements, accessoires, meubles, salut royal et danse royale.", "Ouvrir", () => ShopWindow("yvip"));
            Gain("home", "Sol en marbre doré et murs champagne", "Pour votre maison et vos terrains.", "", null);
        }

        void VipLooks(Pile body)
        {
            void Row(string title, string key, string list, Func<Obj, VisualElement> show)
            {
                var grid = Ui.Flow(8);
                void Add(string id, string name, VisualElement pic)
                {
                    var b = Ui.Button("", async () => { if (await Yvip.Style(key, id)) VipWindow("style"); }).Class("carte").Pressed(Yvip.Get(key) == id).Size(116, 78);
                    b.name = $"{title} : {name}";
                    b.style.justifyContent = Justify.SpaceBetween;
                    b.Add(pic);
                    b.Add(Ui.Label(name, 13, 600, "centre"));
                    b.SetEnabled(Yvip.On || id == "");
                    grid.Put(b);
                }
                var none = Ui.Label("Aa", 15, 600).Class("parole");
                none.style.position = Position.Relative;
                Add("", "Habituel", key == "bubble" ? none : new VisualElement().Size(100, 34).Class("fond"));
                foreach (Obj x in Modules.Yvip.L(list)) Add(x.S("id"), x.S("name"), show(x));
                body.Put(Ui.Label(title, 17, 700), grid);
            }
            Row("Bulles de chat", "bubble", "bubbles", x =>
            {
                var l = Ui.Label("Bonjour !", 14, 600).Class("parole");
                l.style.position = Position.Relative;
                Yvip.Paint(l, x);
                return l.Ghost();
            });
            Row("Carte de profil YAMIN", "card", "cards", x => new Carte(x).Size(104, 36));
            body.Put(Ui.Row(10, Ui.Label("Thèmes de l'interface", 17, 700), Ui.Spacer(), Ui.Button("Thèmes YVIP", () => SettingsWindow(4, true))),
                Yvip.On ? null : Ui.Para("Tout le monde peut regarder. Les membres YVIP actifs peuvent choisir."));
        }

        /// Dernière étape d'un paiement : rien n'est dépensé avant « Confirmer ». Le numéro de commande empêche un double achat.
        void Confirm(string title, VisualElement pic, string name, int cost, string cur, Func<string, Task<Obj>> pay, string done, Action back, Action<Obj> paid = null)
        {
            var order = Guid.NewGuid().ToString("N");
            var unit = cur == "iams" ? "IAMS" : "YAMS";
            int have = Roles.Have(cur);
            var w = ShowWindow(title, 460);
            Button yes = null;
            yes = Ui.Button("Confirmer", async () =>
            {
                yes.SetEnabled(false);
                var res = await pay(order);
                if (res.B("ok")) { Sons.Play("coin"); Toast(done); }
                if (Window != w) return;
                if (res.B("ok") && paid != null) paid(res.O("data") ?? new Obj()); else back();
            }, true);
            yes.SetEnabled(have >= cost);
            var no = Ui.Button("Annuler", back);
            yes.style.minHeight = no.style.minHeight = 46;
            w.Body.Put(Ui.Row(14, pic, Ui.Col(4, Ui.Label(name, 18, 700), Ui.Row(8, Ui.Label("Prix :"), Ui.Price(cost, cur))).Grow()),
                Ui.Para(Roles.Admin ? $"Vos {unit} sont illimités." : have >= cost ? $"Votre solde passera de {Ui.Count(have)} à {Ui.Count(have - cost)} {unit}." : $"Il vous manque {Ui.Count(cost - have)} {unit}."), Ui.Row(10, yes, no));
        }

        // --- Réglages, Interface, Thèmes YVIP ----------------------------------------------------------

        /// Les deux thèmes dorés : tout le monde les essaie, les membres actifs les gardent. Le serveur vérifie ce droit.
        public static void VipThemes(Pile body)
        {
            var box = Ui.Col(10);
            box.name = "thèmes YVIP";
            void Fill()
            {
                box.Clear();
                box.Put(Ui.Row(10, new Icone("yvip", 34), Ui.Col(0, Ui.Label(Yvip.On ? "Membre YVIP, " + Yvip.Left : "Réservés aux membres YVIP actifs", 16, 700), Ui.Para(Yvip.On ? "Les deux thèmes sont déverrouillés." : "Vous pouvez les essayer pendant 30 secondes.", 14)).Grow(), Yvip.On ? null : Ui.Button("Découvrir YVIP", () => Jeu.Ecran.VipWindow())).Class("fond"));
                foreach (var t in global::Yam.Theme.Vips)
                {
                    bool used = Yvip.Get("theme") == t.Id, tried = Yvip.Trying == t.Id;
                    var pic = new VisualElement().Size(Fenetre.Low ? 150 : 190, 96);
                    pic.style.flexShrink = 0;
                    pic.Add(new ApercuTheme(t));
                    var see = Ui.Button(tried ? "Arrêter l'aperçu" : "Essayer", () => { if (tried) Yvip.StopTry(); else Yvip.Try(t.Id); Fill(); });
                    see.name = "Essayer " + t.Name;
                    var use = Ui.Button(used ? "Utilisé" : "Utiliser", async () => { Yvip.StopTry(); await Yvip.Style("theme", t.Id); Fill(); }, Yvip.On && !used);
                    use.name = "Utiliser " + t.Name;
                    use.SetEnabled(Yvip.On && !used);
                    box.Put(Ui.Row(12, pic, Ui.Col(6, Ui.Label(t.Name, 17, 700), Ui.Para(t.Metal ? "Verre translucide doré, bordures métalliques et reflets doux. Immobile, il ménage la batterie." : "Bordures lumineuses d'or, d'ambre et de champagne, qui tournent lentement.", 14), Ui.Flow(8, see, use)).Grow()).Class("fond"));
                }
                if (Yvip.Get("theme") != "") box.Put(Ui.Button("Revenir à mon thème habituel", async () => { Yvip.StopTry(); await Yvip.Style("theme", ""); Fill(); }));
            }
            // Activation, fin du YVIP ou fin de l'aperçu pendant que la page est ouverte.
            string seen = "";
            string State() => $"{Yvip.On} {Yvip.Days} {Yvip.Skin} {Yvip.Trying}";
            box.schedule.Execute(() => { if (seen == State()) return; seen = State(); Fill(); }).Every(300);
            seen = State();
            Fill();
            body.Put(box, Shine());
        }

        /// Réglages communs aux thèmes à bordures lumineuses.
        static VisualElement Shine() => Ui.Col(6, Ui.Slider("Intensité lumineuse", 0.2f, 1, (float)Reglages.F("eclat"), v => Reglages.Put("eclat", Math.Round(v, 2))),
            Pref("Bordures animées", "Les couleurs des thèmes RGB tournent lentement, un tour en 16 secondes. Jamais de clignotement ni de flash.", "anime"));
    }

    /// Carte de profil YVIP : dégradé et liseré, dessinés par le jeu.
    public class Carte : VisualElement
    {
        public Carte(Obj look)
        {
            Color a = Catalogue.Col(look.S("a")), b = Catalogue.Col(look.S("b"));
            pickingMode = PickingMode.Ignore;
            style.overflow = Overflow.Hidden;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 16;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 2;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = Color.Lerp(b, Color.white, 0.45f);
            var art = new VisualElement().Stretch().Ghost();
            art.generateVisualContent += c =>
            {
                float w = art.contentRect.width, h = art.contentRect.height;
                if (float.IsNaN(w) || w < 2) return;
                var m = c.Allocate(4, 6);
                m.SetNextVertex(new Vertex { position = new Vector3(0, 0, Vertex.nearZ), tint = a });
                m.SetNextVertex(new Vertex { position = new Vector3(w, 0, Vertex.nearZ), tint = Color.Lerp(a, b, 0.55f) });
                m.SetNextVertex(new Vertex { position = new Vector3(w, h, Vertex.nearZ), tint = b });
                m.SetNextVertex(new Vertex { position = new Vector3(0, h, Vertex.nearZ), tint = Color.Lerp(a, b, 0.35f) });
                foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) m.SetNextIndex(i);
            };
            Add(art);
        }
    }
}
