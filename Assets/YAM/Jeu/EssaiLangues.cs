using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Une langue à la fois (--langue) : chaque fenêtre et chacun de ses onglets sont ouverts, photographiés, et tout texte resté en français est noté.
    public partial class EssaiInterface
    {
        static readonly string[] Panes = { "map", "wardrobe", "shop", "games", "events", "safety", "music", "menu", "yvip", "calendar", "wheel", "missions", "explorer", "dealer", "garage", "studio" };

        static void Press(Button b) { using var e = NavigationSubmitEvent.GetPooled(); e.target = b; b.SendEvent(e); }

        /// Rangée d'onglets : la première rangée de boutons à texte de la fenêtre.
        static List<Button> Tabs() => H.Window?.Query<Pile>().ToList().FirstOrDefault(p => p.childCount > 1 && p.Children().All(c => c is Button b && b.text != "" && !b.ClassListContains("principal")))?.Children().Cast<Button>().ToList() ?? new List<Button>();

        IEnumerator Tongue()
        {
            var id = Langue.Id;
            bool photos = !Options.Has("sansphoto");
            _check(id == Options.Get("langue"), "langue chargée : " + id);
            yield return new WaitForSeconds(1.5f);
            H.Toast("Lieu enregistré");
            yield return _shot(id + "-monde");
            int seen = 0;
            foreach (var pane in Panes)
            {
                H.Open(pane);
                yield return new WaitForSeconds(0.5f);
                _check(H.Window != null, "fenêtre : " + pane);
                if (H.Window == null) continue;
                int n = Mathf.Max(1, Tabs().Count);
                for (int i = 0; i < n && H.Window != null; i++)
                {
                    var tabs = Tabs();
                    if (i < tabs.Count) Press(tabs[i]);
                    yield return new WaitForSeconds(0.2f);
                    seen++;
                    if (H.Window == null) break;
                    // Rien ne sort de la fenêtre, dans aucune langue.
                    var box = H.Window.Q<Verre>().worldBound;
                    foreach (var l in H.Window.Query<Label>().ToList().Where(l => l.text.Length > 1 && l.worldBound.width > 1))
                        if (l.worldBound.xMin < box.xMin - 1 || l.worldBound.xMax > box.xMax + 1) _check(false, $"texte hors de la fenêtre {pane} {i} : {l.text}");
                    if (photos && i == 0) yield return _shot(id + "-" + pane);
                }
                H.CloseWindow();
            }
            if (id != "fr")
            {
                // Tous les textes des données, même ceux qu'aucune fenêtre n'a montrés aujourd'hui.
                foreach (var f in new[] { "catalogue", "modules", "vehicules", "ville" }) Walk(Json.Parse(File.ReadAllText(Path.Combine(Catalogue.Root, f + ".json"))), "");
                File.WriteAllLines(Path.Combine(Options.Get("essai"), "restes.txt"), Langue.Missing.OrderBy(t => t).Select(t => t.Replace("\n", "\\n")));
                Debug.Log($"YAM langue {id} : {seen} pages, {Langue.Missing.Count} texte(s) sans traduction");
                _check(Ui.Font().HasCharacter(id == "ar" ? 'م' : id == "ja" ? '友' : 'é', true, true), "caractères de la langue " + id);
                _check(Polices.Drawable && (id != "ar" && id != "ja" || Polices.Ready.Contains(id)), "polices de secours reliées au moteur de texte");
            }
            // Un pseudonyme ou un message garde sa forme, même s'il ressemble à un mot du jeu.
            _check(Langue.T("Bienvenue, " + Langue.Brut("Boutique")).Contains("Boutique") && Langue.T(Langue.Brut("Fermer")) == "Fermer", "texte d'une personne jamais traduit");
        }

        static readonly HashSet<string> Said = new HashSet<string> { "name", "about", "text", "title", "desc", "hint", "season", "by", "label", "note" };
        static void Walk(object o, string key)
        {
            if (o is Obj d) foreach (var e in d) { if (e.Key != "CHAT") Walk(e.Value, e.Key); } // le filtre du tchat n'est jamais affiché
            else if (o is List<object> l) foreach (var e in l) Walk(e, key);
            else if (o is string s && (Said.Contains(key) || s.Contains(' '))) Langue.T(s);
        }

        /// Visite les six mondes par la carte : chaque lieu s'affiche, se parcourt et garde ses habitants.
        IEnumerator Worldwide()
        {
            Reglages.Put("music", false);
            int coins = Partie.Profile.I("coins"), slow = 0;
            foreach (var w in Catalogue.Worlds.Skip(1).Append("fr"))
                foreach (var place in new[] { "plaza", "city", "cafe", "garden" })
                {
                    var id = Catalogue.Local(w, place);
                    if (Partie.Room.S("id") != id)
                    {
                        H.Open("map");
                        yield return new WaitForSeconds(0.15f);
                        Press(H.Window.Query<Button>().ToList().First(b => b.text == Langue.Brut(Langue.Name(w)) || Langue.Strip(b.text) == Langue.Name(w)));
                        yield return new WaitForSeconds(0.15f);
                        if (w == "ar" && place == "city") yield return _shot("carte-" + w);
                        var rows = H.Window.Query<Button>().ToList().Where(b => b.text == Langue.T("Y aller") || b.text == Langue.T("Ici")).ToList();
                        int at = new[] { "plaza", "city", "cafe", "garden" }.ToList().IndexOf(place);
                        _check(rows.Count >= 5, "carte du monde " + w);
                        Press(rows[at]);
                        for (float t = 0; t < 12 && Partie.Room.S("id") != id; t += Time.deltaTime) yield return null;
                    }
                    yield return new WaitForSeconds(0.9f);
                    bool there = Partie.Room.S("id") == id;
                    _check(there && W.Place.City == (place == "city") && W.Place.Furniture.Count == Catalogue.Rooms.O(id).L("objects").Count, "lieu affiché : " + id);
                    if (!there) continue;
                    _check(H.Root.Query<Label>().ToList().Any(l => l.text == Langue.T(Catalogue.Rooms.O(id).S("name"))), "nom affiché : " + id);
                    _check(W.People.Count > 1, $"habitants à {id} : {W.People.Count - 1}");
                    // Tout ce qui sert est à portée de marche.
                    foreach (var o in W.Place.Furniture.Values.Where(f => f.Item == "fontaine" || f.Item == "etal" || f.Item == "arche" || f.Item == "borne" || f.Item == "panneau" || f.Item == "jukebox" || f.Item == "culture").ToList())
                    {
                        var r = o.Area;
                        if (Approche.Best(W.Grid, Vector2Int.RoundToInt(W.Me.Pos), r, Vector2Int.zero).Count == 0) _check(false, $"{o.Item} hors d'atteinte à {id}");
                    }
                    // Vitesse sur une demi-seconde, une fois le lieu chargé ; une seule image ne prouve rien.
                    float pace = 0;
                    for (int go = 0; go < 6 && pace < 30; go++)
                    {
                        float from = Time.realtimeSinceStartup;
                        int seen = Time.frameCount;
                        while (Time.realtimeSinceStartup - from < 0.5f) yield return null;
                        pace = (Time.frameCount - seen) / (Time.realtimeSinceStartup - from);
                        if (pace < 30) Debug.Log($"YAM voyage {id} : {pace:0} images/s, mesure {go + 1}");
                    }
                    if (pace < 30) slow++;
                    yield return _shot("lieu-" + id.Replace(':', '-'));
                }
            _check(Partie.Profile.I("coins") == coins, "monnaies inchangées");
            _check(slow == 0, $"lieux lents : {slow}");
        }

        /// Change de langue en pleine partie et revient : la partie reste la même.
        IEnumerator Switching()
        {
            int coins = Partie.Profile.I("coins");
            foreach (var l in Langue.All.Select(l => l.id).Append("fr"))
            {
                var t = Jeu.Speak(l);
                while (!t.IsCompleted) yield return null;
                yield return new WaitForSeconds(0.6f);
                _check(t.Exception == null && Langue.Id == l && Reglages.S("langue") == l, "passage en " + l + " " + t.Exception?.GetBaseException().Message);
                H.SettingsWindow(7);
                yield return _shot("choix-" + l);
                H.CloseWindow();
                _check(Partie.Profile.I("coins") == coins && W.People.Count > 0, "partie inchangée en " + l);
            }
        }
    }
}
