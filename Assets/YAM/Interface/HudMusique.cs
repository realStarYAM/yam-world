using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Fenêtre du lecteur musical et choix des thèmes.
    public partial class Hud
    {
        static string Mo(long bytes) => (bytes / 1e6f).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + " Mo";

        public void MusicWindow()
        {
            var r = Radio.Me;
            var w = ShowWindow("Musique", 640);
            Label name = Ui.Label("", 20, 700), genre = Ui.Label("", 14, 500, "doux"), time = Ui.Label("", 14, 600), said = Ui.Label("", 14, 600, "mal"), kept = Ui.Label("", 14, 500, "doux");
            (name.name, said.name, kept.name) = ("titre en cours", "message du lecteur", "taille du cache");
            var read = new VisualElement().Class("piste-lue");
            var bar = new VisualElement().Class("piste").Ghost();
            bar.Add(read);
            Button mix = null, again = null;
            var play = Ui.IconButton("play", "Lecture", r.Toggle, "", 26).Class("principal").Size(60);
            play.style.minHeight = 52;
            mix = Ui.IconButton("shuffle", "Lecture aléatoire", () => Reglages.Put("shuffle", mix.Pressed(!Reglages.B("shuffle")).ClassListContains("choisi")), "Aléatoire", 20);
            again = Ui.IconButton("repeat", "Lecture en boucle", () =>
            {
                Reglages.Put("repeat", Reglages.S("repeat") switch { "non" => "liste", "liste" => "titre", _ => "non" });
                Loop();
            }, " ", 20);
            void Loop()
            {
                var mode = Reglages.S("repeat");
                again.Q<Label>().Words(mode == "titre" ? "Ce titre" : mode == "liste" ? "La liste" : "Une fois");
                again.Pressed(mode != "non");
            }
            again.style.width = 104;
            Loop();
            mix.Pressed(Reglages.B("shuffle"));
            var keys = Ui.Row(Low_ ? 6 : 10, mix, Ui.IconButton("prev", "Précédent", r.Previous), play, Ui.IconButton("next", "Suivant", r.Next), again);
            keys.style.justifyContent = Justify.Center;
            var head = Ui.Col(8, Ui.Row(10, Ui.Col(0, name, genre).Grow(), time), bar, said, keys).Class("plein");

            var list = Ui.Col(6);
            var rows = new List<(Titre t, Button b, Icone i, Label here)>();
            foreach (var t in Radio.Titles)
            {
                var b = Ui.Button("", () => { if (r.Now == t && Radio.Holds) r.Toggle(); else r.Play(t); }).Class("titre");
                b.name = t.Name;
                var icon = new Icone("play", 20);
                var here = Ui.Label("", 12, 600, "doux");
                b.Add(Ui.Row(10, icon, Ui.Col(0, Ui.Label(Langue.Brut(t.Name), 15, 700).Class("une-ligne"), Ui.Label(t.Genre, 13, 500, "doux")).Grow(), here, Ui.Label(Titre.Clock(t.Seconds), 13, 600, "doux")).Ghost());
                rows.Add((t, b, icon, here));
                list.Put(b);
            }
            var calm = Ui.Button("Revenir à la musique d'ambiance", r.Stop);
            Button empty = null;
            empty = Ui.Button("Vider le cache", () => { Toast(CacheMusique.Clear() ? "Cache vidé." : "Un fichier est en cours de lecture. Réessayez à la fin du titre."); Show(); });

            w.Body.Put(head, Ui.Slider("Volume musique", 0, 1, (float)Reglages.F("music_volume"), v => Reglages.Put("music_volume", System.Math.Round(v, 2))), list, calm,
                Pref("Musique", "Coupez-la pour ne rien télécharger : ni le lecteur, ni l'ambiance ne jouent.", "music"),
                Pref("Musique en données mobiles", "Un titre pèse de 1,5 à 3,9 Mo. Sans cette option, le lecteur attend le Wi-Fi.", "music_mobile"),
                Ui.Row(10, Ui.Col(0, Ui.Label("Cache temporaire", 16, 700), kept).Grow(), empty),
                Ui.Para("Les titres sont lus sur Internet, un seul à la fois, quand vous lancez la lecture. Sans connexion, la musique d'ambiance continue.", 14));

            int version = -1;
            void Show()
            {
                name.Words(Langue.Brut(r.Now.Name));
                genre.Words(r.Now.Genre + (r.State == Radio.Etat.Chargement ? " · Chargement…" : r.State == Radio.Etat.Pause ? " · En pause" : ""));
                said.Words(r.Message);
                said.Show(r.Message != "");
                bool on = r.State == Radio.Etat.Lecture || r.State == Radio.Etat.Chargement;
                play.Q<Icone>().Kind = on ? "pause" : r.State == Radio.Etat.Erreur ? "rotate" : "play";
                play.name = on ? "Pause" : r.State == Radio.Etat.Pause ? "Reprendre" : r.State == Radio.Etat.Erreur ? "Réessayer" : "Lecture";
                foreach (var (t, b, i, here) in rows)
                {
                    bool now = t == r.Now && Radio.Holds;
                    b.Pressed(now);
                    i.Kind = now && r.State == Radio.Etat.Lecture ? "pause" : "play";
                    here.Words(CacheMusique.Has(t) ? "Gardé" : "");
                }
                calm.SetEnabled(r.State != Radio.Etat.Arret);
                kept.Words($"{Mo(CacheMusique.Size)} sur 10 Mo au plus");
                version = CacheMusique.Version;
                w.Query<Bascule>("Musique").First().Follow(Reglages.B("music")); // lancer un titre rallume la musique
            }
            void Tick()
            {
                time.Words($"{Titre.Clock(r.Position)} / {Titre.Clock(r.Now.Seconds)}");
                read.style.width = Length.Percent(100 * r.Position / r.Now.Seconds);
                if (version != CacheMusique.Version) Show();
            }
            Show();
            Tick();
            r.Changed += Show;
            w.RegisterCallback<DetachFromPanelEvent>(_ => r.Changed -= Show);
            w.schedule.Execute(Tick).Every(250);
        }

        static bool Low_ => Fenetre.Low;

        // --- Thèmes ------------------------------------------------------------------------------------

        void ThemeTab(Pile body, bool vip = false)
        {
            body.Put(Ui.Segments(new[] { (false, "Tous les thèmes"), (true, "Thèmes YVIP") }, vip, on => SettingsWindow(4, on), 40));
            if (vip) { VipThemes(body); body.Put(Pref("Sans animations ni clignotements", "Fige les décors des thèmes et coupe les mouvements, les transitions et l'animation d'ouverture.", "calm")); return; }
            var grid = Ui.Flow(8);
            var cards = new List<(Theme t, Button b)>();
            var color = Ui.Col(6);
            var classic = Ui.Col(4, Ui.Label("YAM Classic", 16, 700), Ui.Segments(new[] { ("clair", "Clair"), ("sombre", "Sombre"), ("auto", "Comme l'appareil") }, Reglages.S("theme"), v => Reglages.Put("theme", v)));
            void Mark()
            {
                foreach (var (t, b) in cards)
                {
                    bool on = t.Id == Reglages.S("skin") && Yvip.Get("theme") == "";
                    b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = on ? 4 : 1;
                    b.EnableInClassList("theme-choisi", on);
                }
                classic.Show(Reglages.S("skin") == "classic");
                color.Clear();
                if (Reglages.S("skin") == "rgb") { Hues(color); color.Put(Shine()); }
            }
            foreach (var t in global::Yam.Theme.All)
            {
                var b = Ui.Button("", () => { Yvip.Plain(t.Id); Mark(); }).Class("theme-carte");
                b.name = t.Name;
                b.Add(new ApercuTheme(t));
                cards.Add((t, b));
                grid.Put(b);
            }
            Mark();
            body.Put(grid, classic, color,
                Pref("Sans animations ni clignotements", "Fige les décors des thèmes et coupe les mouvements, les transitions et l'animation d'ouverture.", "calm"),
                Ui.Para("Le thème change toute l'interface et il est enregistré aussitôt.", 14));
        }
    }

    /// Aperçu d'un thème, avec ses vraies couleurs.
    public class ApercuTheme : VisualElement
    {
        public ApercuTheme(Theme t)
        {
            pickingMode = PickingMode.Ignore;
            this.Stretch();
            style.paddingLeft = style.paddingRight = 9;
            style.paddingTop = style.paddingBottom = 8;
            style.justifyContent = Justify.SpaceBetween;
            generateVisualContent += c =>
            {
                float w = contentRect.width + 18, h = contentRect.height + 16;
                var m = c.Allocate(4, 6);
                foreach (var (x, y) in new[] { (0f, 0f), (w, 0f), (w, h), (0f, h) }) m.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = y == 0 ? t.Tint : t.Tint2 });
                foreach (var i in new ushort[] { 0, 1, 2, 0, 2, 3 }) m.SetNextIndex(i);
                if (!t.Vip) return;
                // Thèmes dorés : la vraie bordure, tout autour.
                var p = c.painter2D;
                p.lineWidth = 4;
                Vector2 At(float k) { k = Mathf.Repeat(k, 1) * 2 * (w + h); return k < w ? new Vector2(k, 2) : k < w + h ? new Vector2(w - 2, k - w) : k < 2 * w + h ? new Vector2(2 * w + h - k, h - 2) : new Vector2(2, 2 * (w + h) - k); }
                for (int i = 0; i < 72; i++)
                {
                    Vector2 a = At(i / 72f), b = At((i + 1.05f) / 72), q = (a + b) * 0.5f - new Vector2(w, h) * 0.5f;
                    p.strokeColor = t.Edge(q, new Vector2(w, h));
                    p.BeginPath();
                    p.MoveTo(a);
                    p.LineTo(b);
                    p.Stroke();
                }
            };
            var name = Ui.Label(Langue.Brut(t.Name), 14, 700);
            name.style.color = t.Ink;
            VisualElement Chip(Color k, float wide, string text = "", Color ink = default)
            {
                var e = new VisualElement().Size(wide, 26).Ghost();
                e.style.backgroundColor = k;
                e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = Mathf.Clamp(9 * t.Radius, 1, 13);
                e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = 1;
                e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = new Color(t.Rim2.r, t.Rim2.g, t.Rim2.b, 0.8f);
                e.style.justifyContent = Justify.Center;
                if (text != "") { var l = Ui.Label(text, 13, 700, "centre"); l.style.color = ink; e.Add(l); }
                return e;
            }
            Add(name);
            Add(Ui.Row(5, Chip(t.Accent, 46, "Aa", t.OnAccent), Chip(t.Chosen, 30, "a", t.Ink), Chip(t.Full, 26)).Ghost());
        }
    }
}
