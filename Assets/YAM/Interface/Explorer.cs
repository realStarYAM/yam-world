using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Petit plan en relief d'un lieu : ses dimensions, son sol et ses murs, sans charger de décor.
    public class Plan : VisualElement
    {
        public Plan(int w, int h, int floor, int wall, bool outdoor)
        {
            pickingMode = PickingMode.Ignore;
            style.flexShrink = 0;
            generateVisualContent += c =>
            {
                float W = contentRect.width, H = contentRect.height;
                if (float.IsNaN(W) || W < 8) return;
                var p = c.painter2D;
                var f = (Obj)Catalogue.Floors[Mathf.Clamp(floor, 0, Catalogue.Floors.Count - 1)];
                Color a = Catalogue.Col(f.S("a")), b = Catalogue.Col(f.S("b")), side = Catalogue.Col(((Obj)Catalogue.Walls[Mathf.Clamp(wall, 0, Catalogue.Walls.Count - 1)]).S("a"));
                float up = outdoor ? 0.35f : 2.1f, k = Mathf.Min(W / (w + h) * 0.98f, (H - 4) / ((w + h) * 0.5f + up + 0.7f));
                var top = new Vector2(W * 0.5f + (h - w) * 0.5f * k, 2 + up * k);
                Vector2 At(float x, float y, float z = 0) => top + new Vector2((x - y) * k, (x + y) * 0.5f * k - z * k);
                void Face(Color col, params Vector2[] q) { p.fillColor = col; p.BeginPath(); p.MoveTo(q[0]); for (int i = 1; i < q.Length; i++) p.LineTo(q[i]); p.ClosePath(); p.Fill(); }
                Face(Calc.Dark(b, 0.25f), At(0, h), At(w, h), At(w, h, -0.6f), At(0, h, -0.6f));
                Face(Calc.Dark(b, 0.38f), At(w, h), At(w, 0), At(w, 0, -0.6f), At(w, h, -0.6f));
                Face(b, At(0, 0), At(w, 0), At(w, h), At(0, h));
                for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) if ((x + y) % 2 == 0) Face(a, At(x, y), At(x + 1, y), At(x + 1, y + 1), At(x, y + 1));
                var wood = Catalogue.Col("f6e2c4");
                if (!outdoor) { Face(Calc.Light(side, 0.1f), At(0, 0), At(w, 0), At(w, 0, up), At(0, 0, up)); Face(Calc.Dark(side, 0.06f), At(0, 0), At(0, h), At(0, h, up), At(0, 0, up)); return; }
                p.strokeColor = wood;
                p.lineWidth = Mathf.Max(1, k * 0.12f);
                foreach (var (from, to) in new[] { (At(0, 0, up), At(w, 0, up)), (At(0, 0, up), At(0, h, up)) }) { p.BeginPath(); p.MoveTo(from); p.LineTo(to); p.Stroke(); }
                for (int x = 0; x <= w; x++) { p.BeginPath(); p.MoveTo(At(x, 0)); p.LineTo(At(x, 0, up)); p.Stroke(); }
                for (int y = 0; y <= h; y++) { p.BeginPath(); p.MoveTo(At(0, y)); p.LineTo(At(0, y, up)); p.Stroke(); }
            };
        }
    }

    /// YAM Explorer : tous les lieux, avec recherche, favoris, historique, aperçu et concours de la semaine.
    public partial class Hud
    {
        static readonly (string id, string name)[] Atlas =
        {
            ("populaires", "Populaires"), ("nouveaux", "Nouveautés"), ("officiels", "Officiels"), ("miens", "Mes maisons"), ("evenements", "Événements"), ("concours", "Concours"), ("favoris", "Favoris"), ("historique", "Historique"),
        };

        static string KindName(string kind) => kind == "officiel" ? "Officiel" : Modules.M.O("PLACE_KINDS").S(kind, "Maison");

        /// Couleurs du plan d'un lieu officiel.
        static Plan Map(Obj e) => e.B("official") ? new Plan(9, 7, e.B("out") ? 6 : 1, 0, e.B("out")) : new Plan(e.I("w"), e.I("h"), e.I("floor"), e.I("wall"), e.B("out"));

        public void ExplorerWindow(string tab = "populaires", string text = "", string kind = "")
        {
            var w = ShowWindow("YAM Explorer", 860);
            var list = Ui.Flow(10);
            list.name = "lieux";
            var head = Ui.Col(8);
            int turn = 0;
            TextField find = null;
            Pile tabs = null;

            async void Load()
            {
                int mine = ++turn;
                list.Clear();
                head.Clear();
                list.Put(Ui.Para("Chargement…"));
                var r = await Partie.Act("explorer", new Obj { ["tab"] = tab, ["text"] = text, ["kind"] = kind });
                if (mine != turn || Window != w) return;
                list.Clear();
                if (!r.B("ok")) { list.Put(Ui.Button("Réessayer", Load)); return; }
                var d = r.O("data");
                if (tab == "concours") Contest_(head, d);
                if (tab == "miens") head.Put(Ui.Row(10, Ui.Para($"{Partie.Profile.L("lots").Count} terrain(s) sur {Modules.M.I("LOTS_MAX")}, en plus de votre maison.").Grow(), Ui.Button("Créer un nouveau lieu", () => ShopWindow("terrains"), true)));
                foreach (Obj e in d.L("places")) list.Put(PlaceCard(e, () => PlaceWindow(e.S("id"), () => ExplorerWindow(tab, text, kind))));
                if (d.L("places").Count == 0) list.Put(Ui.Para(tab == "favoris" ? "Ouvrez la fiche d'un lieu et touchez « Ajouter aux favoris » pour le garder ici." : tab == "evenements" ? "Aucun événement en ce moment." : tab == "concours" ? "Personne ne participe encore cette semaine. Et si c'était vous ?" : tab == "recherche" ? "Aucun lieu ne porte ce nom." : "Rien à afficher pour le moment."));
                if (d.B("more")) list.Put(Ui.Para("Seuls les 40 premiers lieux sont affichés. Précisez votre recherche."));
            }

            void Search()
            {
                text = find.value.Trim();
                if (text == "" && tab != "recherche") return;
                tab = text == "" ? "populaires" : "recherche";
                foreach (var c in tabs.Children()) ((Button)c).Pressed(text == "" && c == tabs[0]);
                Load();
            }

            find = Ui.Field("Chercher un lieu ou une personne", 24, Search).Grow();
            find.value = text;
            tabs = Ui.Segments(Atlas, tab, t => { tab = t; text = ""; find.value = ""; Load(); }, 38);
            var kinds = Ui.Segments(new[] { ("", "Toutes") }.Concat(Modules.M.O("PLACE_KINDS").Select(e => (e.Key, (string)e.Value))), kind, k => { kind = k; Load(); }, 34);
            w.Body.Put(Ui.Row(6, find, Ui.IconButton("search", "Chercher", Search, "", 20)), tabs, kinds, head, list);
            Load();
        }

        /// Un lieu du jeu est traduit ; le nom choisi par une personne reste tel quel.
        static string Named(Obj e) => e.B("official") ? e.S("name") : Title(e.S("name"));
        static string Title(string name) => name.StartsWith("Chez ") ? "Chez " + Langue.Brut(name.Substring(5)) : Langue.Brut(name);
        /// Lieu cité par une publication ou une invitation.
        public static string Place(string name) => Catalogue.Rooms.Any(r => (r.Value as Obj)?.S("name") == name) ? name : Title(name);
        static string RoomTitle => Partie.Room.S("owner") == "" ? Partie.RoomName : Title(Partie.RoomName);

        static Button PlaceCard(Obj e, Action open)
        {
            var b = Ui.Button("", open).Class("carte").Size(196, 176).Hint("Voir : " + Named(e));
            var pic = Map(e).Size(170, 88);
            pic.style.alignSelf = Align.Center;
            var tags = Ui.Row(6, new Icone("friends", 16), Ui.Label(e.I("count").ToString(), 13, 700), Ui.Spacer(), e.B("event") ? new Icone("star", 16, "prune") : null, e.B("contest") ? Ui.Row(3, new Icone("cup", 16, "prune"), Ui.Label(e.I("votes").ToString(), 13, 700)) : null, e.B("fav") ? new Icone("heart", 15) : null, Ui.Label(KindName(e.S("kind")), 12, 600, "doux"));
            b.Add(Ui.Col(3, pic, Ui.Label(Named(e), 15, 700).Class("une-ligne"), Ui.Label("par " + Langue.Brut(e.S("by")), 12, 500, "doux").Class("une-ligne"), tags).Ghost());
            return b;
        }

        /// Fiche d'un lieu : aperçu en relief avec ses vrais meubles, puis le choix d'y aller.
        public async void PlaceWindow(string id, Action back)
        {
            var r = await Partie.Act("place_view", new Obj { ["id"] = id });
            if (!r.B("ok")) return;
            var d = r.O("data");
            var e = d.O("place");
            var w = ShowWindow(Named(e), 720);
            float wide = Fenetre.Low ? 270 : 370, high = Fenetre.Low ? 180 : 260;
            VisualElement pic;
            if (d.O("home") is Obj home) pic = Apercu.Place(e.S("id") + e.I("items") + home.I("w") + home.I("h") + home.I("floor") + home.I("wall") + Json.Write(d.L("items")).GetHashCode(), home, d.L("items"), wide, high);
            else { pic = Map(e).Size(wide, high); }
            pic.name = "aperçu du lieu";
            var stage = new VisualElement().Class("fond");
            stage.style.flexShrink = 0;
            stage.Add(pic);
            bool here = Partie.Room.S("id") == id;
            var go = Ui.Button(here ? "Vous y êtes" : "Y aller", () => Travel(id), true);
            go.SetEnabled(!here);
            go.style.minHeight = 46;
            var side = Ui.Col(8, Ui.Label("par " + Langue.Brut(e.S("by")), 15, 600, "doux"), Ui.Row(6, new Icone("friends", 20), Ui.Label(e.I("count") == 0 ? "Personne en ce moment" : Yvip.Many(e.I("count"), "personne") + " en ce moment", 15, 700))).Grow();
            if (e.S("about") != "") side.Put(Ui.Para(e.S("about")));
            if (!e.B("official")) side.Put(Ui.Para($"{KindName(e.S("kind"))} · {e.I("w")} cases sur {e.I("h")} · {Yvip.Many(e.I("items"), "objet")} · {Yvip.Many(e.I("visits"), "visite")}", 14));
            if (e.B("event")) side.Put(Ui.Row(6, new Icone("star", 20, "prune"), Ui.Label("Événement en cours : " + Partie.WorldEvent.S("name"), 14, 700)));
            side.Put(go);
            bool fav = e.B("fav");
            side.Put(Ui.Button(fav ? "Retirer des favoris" : "Ajouter aux favoris", async () => { if ((await Partie.Act("place_fav", new Obj { ["id"] = id, ["on"] = !fav })).B("ok") && Window == w) PlaceWindow(id, back); }));
            if (e.B("contest") && !e.B("mine"))
            {
                var vote = Ui.Button(e.B("voted") ? "Vous avez voté" : "Voter pour ce lieu", async () => { if ((await Partie.Act("contest_vote", new Obj { ["id"] = id })).B("ok")) { Sons.Play("win"); if (Window == w) PlaceWindow(id, back); } });
                vote.SetEnabled(!e.B("voted"));
                side.Put(vote);
            }
            if (e.B("contest")) side.Put(Ui.Label($"Concours : {Yvip.Many(e.I("votes"), "vote")}", 14, 700, "prune"));
            side.Put(Ui.Button("Retour", back));
            var row = Ui.Row(16, stage, side);
            row.style.alignItems = Align.FlexStart;
            w.Body.Put(row);
        }

        void Contest_(Pile head, Obj d)
        {
            var c = Modules.Contest;
            bool own = Partie.AtHome, done = Partie.Profile.O("contest").I("entry") == d.I("week");
            double end = (d.I("week") * 7.0 + 4) * Modules.Day - Partie.Now; // la semaine change le lundi
            var enter = Ui.Button(done ? "Vous participez" : "Participer avec ce lieu", async () =>
            {
                var r = await Partie.Act("contest_enter");
                if (!r.B("ok")) return;
                Sons.Play("win");
                Toast("Participation enregistrée : " + Yvip.Got(r.O("data").O("got")), "coin");
                ExplorerWindow("concours");
            }, true);
            enter.SetEnabled(own && !done);
            head.Put(Ui.Row(12, new Icone("cup", 34, "prune"), Ui.Col(2, Ui.Label($"Thème de la semaine : {c.L("themes")[d.I("theme")]}", 17, 700), Ui.Para($"Rendez-vous dans un de vos lieux, ouvert et décoré d'au moins {c.I("min_items")} objets. Participer rapporte {c.I("reward")} YAMS, une fois par semaine. Il vous reste {Yvip.Many(d.I("left"), "vote")}.", 14), Countdown(() => "Fin dans " + Yvip.Wait(end), 13)).Grow(), enter).Class("fond"));
        }
    }
}
