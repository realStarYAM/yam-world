using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// YAM Avatar Studio : bibliothèque, importation, aperçu à 360°, expressions, mouvements et fiche de licence.
    public class StudioAvatar : VisualElement
    {
        public event Action<string> Finished;

        static readonly string[] Tabs = { "Bibliothèque", "Expressions", "Gestes", "Fiche", "VRoid Hub" }, Models = { ".vrm", ".glb", ".gltf" };
        static readonly (string, string)[] Moods = { ("", "Neutre"), ("happy", "Joie"), ("relaxed", "Détente"), ("surprised", "Surprise"), ("sad", "Tristesse"), ("angry", "Colère"), ("blink", "Yeux fermés") };
        static readonly (string, string)[] Moves = { ("", "Repos"), ("walk", "Marche"), ("run", "Course"), ("dance", "Danse"), ("sit", "Assis"), ("wave", "Salut"), ("laugh", "Rire"), ("clap", "Bravo"), ("love", "Cœur"), ("jump", "Saut"), ("sad", "Triste"), ("sleep", "Sommeil"), ("hello", "Coucou"), ("bigwave", "Grand salut"), ("point", "Montrer"), ("dance_swing", "Swing"), ("dance_hiphop", "Hip-hop"), ("dance_gangnam", "Gangnam"), ("dance_uprock", "Break debout"), ("dance_footwork", "Break au sol"), ("dance_freeze", "Break figure"), ("dance_breakend", "Break final") };

        public readonly Scene Stage;
        public Bibliotheque.Fiche Chosen { get; private set; } // fiche affichée dans l'aperçu
        public bool Busy { get; private set; }
        readonly Fenetre _window;
        readonly Pile _tabs = Ui.Flow(6), _body = Ui.Col(10);
        readonly ScrollView _scroll;
        readonly Button _use;
        readonly Label _status = Ui.Para("", 14), _title = Ui.Label("", 18, 700, "centre");
        int _tab;
        bool _gone;
        string _asked = "", _move = "";

        public StudioAvatar(Fenetre window)
        {
            _window = window;
            RegisterCallback<DetachFromPanelEvent>(_ => _gone = true);
            style.flexDirection = FlexDirection.Row;
            Stage = new Scene(Fenetre.Low ? 330 : 370, Fenetre.Low ? Hud.View.y - 210 : Mathf.Clamp(Hud.View.y - 300, 240, 420));
            var frame = new VisualElement().Class("fond");
            frame.style.paddingLeft = frame.style.paddingRight = frame.style.paddingTop = frame.style.paddingBottom = 6;
            frame.Add(Stage);
            var left = Ui.Col(8, frame, _title, StudioMode.Tools(Stage, false));
            left.style.marginRight = 20;
            Add(left);
            _use = Ui.Button("", WearIt, true);
            _use.style.minHeight = 48;
            _scroll = Ui.Scroll(_body, 330);
            Add(Ui.Col(10, _tabs, _scroll, _status, _use).Grow());
            Stage.Avatar.SetLook(Partie.Profile.O("look"));
            Chosen = Mine();
            Refresh();
            var active = Reglages.S("model");
            if (active == "") return;
            if (Bibliotheque.Find(active) is Bibliotheque.Fiche e) Select(e);
            else if (File.Exists(active)) ImportFile(active, true); // modèle choisi avec la v0.1
        }

        static Bibliotheque.Fiche Mine() => new Bibliotheque.Fiche { Id = "moi", Name = "Mon personnage YAM", Kind = "YAM", Look = Partie.Profile.O("look"), Demo = true };

        public void ShowTab(int i)
        {
            _tab = i;
            _asked = "";
            Refresh();
            _scroll.scrollOffset = Vector2.zero;
        }

        static bool Worn(Bibliotheque.Fiche e) => e.File_ != "" ? e.File_ == Reglages.S("model") : Reglages.S("model") == "" && Obj.Same(e.Look, Partie.Profile.O("look"));

        void Say(string text, bool bad = false)
        {
            _status.text = text;
            _status.EnableInClassList("mal", bad);
            _status.EnableInClassList("doux", !bad);
        }

        void Refresh()
        {
            _tabs.Clear();
            for (int i = 0; i < Tabs.Length; i++)
            {
                int k = i;
                var b = Ui.Button(Tabs[i], () => ShowTab(k)).Pressed(i == _tab);
                b.style.minHeight = 40;
                _tabs.Put(b);
            }
            _body.Clear();
            new Action[] { Library, Faces, Gestures, Sheet, HubTab }[_tab]();
            _title.text = Chosen.Name;
            _use.SetEnabled(!Busy && !Worn(Chosen));
            _use.text = Busy ? "Chargement…" : Worn(Chosen) ? "Avatar porté" : "Porter cet avatar";
        }

        // --- Bibliothèque --------------------------------------------------------------------------------

        void Browse() => Choix.Ask("Importer un avatar", Models, f => ImportFile(f));

        void Library()
        {
            var pick = Ui.Button("Importer un VRM, GLB ou glTF", Browse, true);
            pick.SetEnabled(!Busy);
            _body.Put(Ui.Flow(8, pick, Ui.Button("Enregistrer ma tenue", () =>
            {
                var e = Bibliotheque.AddLook(Partie.Profile.O("look"), "Tenue du " + DateTime.Now.ToString("yyyy-MM-dd"));
                if (e == null) { Say("Enregistrement impossible.", true); return; }
                Say("Tenue enregistrée dans la bibliothèque.");
                Select(e);
            })));
            var grid = Ui.Flow(8);
            foreach (var e in new[] { Mine() }.Concat(Bibliotheque.Entries()).Concat(Bibliotheque.Demos())) grid.Put(Card(e));
            _body.Put(grid);
        }

        Button Card(Bibliotheque.Fiche e)
        {
            var b = Ui.Button("", () => Select(e)).Class("carte").Size(112, 128).Pressed(e.Id == Chosen.Id).Hint(e.Name);
            b.userData = e.Id;
            VisualElement pic;
            if (e.Look != null) pic = Apercu.Person(e.Look, 96, 76, 0.95f, 78, true);
            else if (Apercu.Saved(Bibliotheque.ThumbPath(e)) is Texture2D t) pic = Ui.Picture(t, 96, 76);
            else
            {
                pic = new Icone("person", 60, "doux");
                pic.style.height = 76;
                pic.style.alignSelf = Align.Center;
            }
            b.Add(Ui.Col(1, pic, Ui.Label(e.Name, 12, 600, "centre").Class("une-ligne"), Ui.Label(Worn(e) ? "Porté" : e.Kind, 11, 600, Worn(e) ? "bon" : "doux").Class("centre")).Ghost());
            return b;
        }

        /// Lit et vérifie le fichier avant de le copier : la bibliothèque ne contient que des avatars utilisables.
        public async void ImportFile(string path, bool worn = false)
        {
            if (Busy) return;
            Busy = true;
            Say($"Lecture de {Path.GetFileName(path)}…");
            Refresh();
            var bad = await Stage.Avatar.Use(path);
            Busy = false;
            if (_gone) return;
            Bibliotheque.Fiche e = null;
            if (bad == "")
            {
                var d = Stage.Avatar.Body.M.Data;
                e = Bibliotheque.Add(path, d.Title, d.Kind == "" ? "glTF" : d.Kind);
                bad = e.Error;
            }
            if (bad != "")
            {
                Say(bad, true);
                Select(Chosen);
                return;
            }
            Say(e.Known ? e.Name + " est déjà dans la bibliothèque." : e.Name + " ajouté à la bibliothèque.");
            if (worn) Reglages.Put("model", e.File_);
            Select(e);
        }

        public async void Select(Bibliotheque.Fiche e)
        {
            if (Busy) return;
            _asked = _move = "";
            Chosen = e;
            Stage.Avatar.Preview = "";
            Stage.Act("");
            if (e.File_ == "")
            {
                Stage.Avatar.SetLook(e.Look);
                _ = Stage.Avatar.Use("");
                Refresh();
                return;
            }
            Busy = true;
            Refresh();
            var bad = await Stage.Avatar.Use(e.File_);
            Busy = false;
            if (_gone) return;
            if (bad != "")
            {
                Say(bad, true);
                Chosen = Mine();
                Stage.Avatar.SetLook(Chosen.Look);
            }
            Refresh();
            if (bad == "" && !File.Exists(Bibliotheque.ThumbPath(e))) Apercu.Portrait(e.File_, _ => { if (!_gone && _tab == 0 && !Busy) Refresh(); });
        }

        async void WearIt()
        {
            if (Chosen.File_ != "")
            {
                Reglages.Put("model", Chosen.File_);
                Finished?.Invoke(Chosen.Name + " est votre avatar");
                return;
            }
            if (!Obj.Same(Chosen.Look, Partie.Profile.O("look")) && !(await Partie.Act("set_look", new Obj { ["look"] = Chosen.Look })).B("ok"))
            {
                Say("Cette tenue ne peut plus être portée.", true);
                return;
            }
            Reglages.Put("model", "");
            Finished?.Invoke("Personnage YAM porté");
        }

        // --- Expressions et mouvements -----------------------------------------------------------------------

        Corps Model => Chosen.File_ != "" ? Stage.Avatar.Body : null;

        void Faces()
        {
            var m = Model;
            _body.Put(Ui.Segments(Moods, Stage.Avatar.Preview, id => Stage.Avatar.Preview = id, 46, id => id == "" || (m == null ? id == "happy" || id == "sad" || id == "blink" : m.Face.Has(id)), 112));
            if (m == null) _body.Put(Ui.Para("Votre avatar YAM change d'expression avec vos gestes. Les avatars importés peuvent en proposer davantage.", 14));
            else _body.Put(Ui.Button("Faire parler", () => Stage.Avatar.Talk(3)), Ui.Para("En jeu, l'avatar cligne des yeux naturellement, remue les lèvres quand vous parlez et change d'expression avec vos gestes. Les boutons grisés sont absents de ce modèle.", 14));
        }

        void Gestures() => _body.Put(Ui.Segments(Moves, _move, id => { _move = id; Stage.Act(id); }, 46, null, 112), Ui.Para("Les mouvements s'adaptent à la taille et au squelette de chaque avatar.", 14));

        // --- Fiche ---------------------------------------------------------------------------------------------

        static Pile Line(string a, string b)
        {
            var r = Ui.Row(10, Ui.Label(a, 14, 700).Size(160), Ui.Para(b, 14, "").Grow());
            r.style.alignItems = Align.FlexStart;
            return r;
        }

        void Sheet()
        {
            var m = Model;
            if (!Chosen.Demo)
            {
                TextField edit = null;
                void Save()
                {
                    Bibliotheque.Rename(Chosen, edit.value);
                    Chosen = Bibliotheque.Entries().First(e => e.Id == Chosen.Id);
                    Say("Nom enregistré.");
                    Refresh();
                }
                edit = Ui.Field("Nom", 40, Save).Grow();
                edit.value = Chosen.Name;
                _body.Put(Ui.Row(6, edit, Ui.Button("Renommer", Save)));
            }
            if (m == null) _body.Put(Ui.Para("Avatar YAM en 3D, personnalisable dans le YAM Fashion Studio (bouton Tenue).", 15));
            else
            {
                var d = m.M.Data;
                _body.Put(Line("Format", d.Kind == "" ? "glTF" : d.Kind));
                if (d.Author != "") _body.Put(Line("Auteur", d.Author));
                foreach (var (a, b) in d.Rules) _body.Put(Line(a, b));
                if (d.Kind == "") _body.Put(Ui.Para("Ce format ne contient pas de licence. Vérifiez vos droits auprès de l'auteur.", 14));
                else if (d.OnlyAuthor) _body.Put(Ui.Para("L'auteur limite l'usage de cet avatar. Portez-le seulement si vous en êtes l'auteur ou si vous avez son accord.", 14, "mal"));
                _body.Put(Line("Contenu", $"{d.Materials.Count} matériaux MToon, {m.SpringCount} chaînes Spring Bones, {d.Expressions.Count} expressions"));
            }
            if (Chosen.Demo) return;
            if (_asked == Chosen.Id)
                _body.Put(Ui.Para($"Supprimer « {Chosen.Name} » de la bibliothèque ? Cette copie sera effacée, votre fichier d'origine ne sera pas touché.", 14, "mal"),
                    Ui.Row(8, Ui.Button("Oui, supprimer", Delete), Ui.Button("Garder", () => { _asked = ""; Refresh(); })));
            else _body.Put(Ui.Button("Supprimer de la bibliothèque", () =>
            {
                _asked = Chosen.Id;
                Refresh();
                // La question doit être visible sans avoir à défiler.
                _scroll.schedule.Execute(() => _scroll.scrollOffset = new Vector2(0, 9999)).StartingIn(60);
            }));
        }

        void Delete()
        {
            var e = Chosen;
            if (Worn(e) && e.File_ != "") Reglages.Put("model", "");
            Bibliotheque.Remove(e);
            Say(e.Name + " supprimé de la bibliothèque.");
            Select(Mine());
            ShowTab(0);
        }

        void HubTab() => _body.Put(Ui.Para("La connexion directe à VRoid Hub n'est pas encore active : elle demande une inscription développeur auprès de pixiv.", 15, ""),
            Ui.Para("En attendant : ouvrez VRoid Hub, téléchargez un avatar au format VRM quand son auteur l'autorise, puis importez le fichier dans la bibliothèque. Un avatar créé avec VRoid Studio s'exporte aussi en VRM.", 15),
            Ui.Button("Ouvrir VRoid Hub dans le navigateur", () => Application.OpenURL("https://hub.vroid.com/en")), Ui.Button("Importer le fichier VRM", Browse, true));
    }
}
