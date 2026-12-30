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
        readonly float _tall;
        readonly Button _use;
        readonly Label _status = Ui.Para("", 14), _title = Ui.Label("", 18, 700, "centre");
        int _tab;
        bool _gone;
        string _asked = "", _move = "";

        public StudioAvatar(Fenetre window)
        {
            _window = window;
            RegisterCallback<DetachFromPanelEvent>(_ => { _gone = true; VroidHub.Changed -= HubChanged; });
            VroidHub.Changed += HubChanged;
            style.flexDirection = Ui.Across;
            Stage = new Scene(Fenetre.Low ? 330 : 370, Fenetre.Low ? Hud.View.y - 210 : Mathf.Clamp(Hud.View.y - 300, 240, 420));
            var frame = new VisualElement().Class("fond");
            frame.style.paddingLeft = frame.style.paddingRight = frame.style.paddingTop = frame.style.paddingBottom = 6;
            frame.Add(Stage);
            var left = Ui.Col(8, frame, _title, StudioMode.Tools(Stage, false));
            if (Langue.Rtl) left.style.marginLeft = 20; else left.style.marginRight = 20;
            Add(left);
            _use = Ui.Button("", WearIt, true);
            _use.style.minHeight = 48;
            _scroll = Ui.Scroll(_body, 330);
            _tall = _scroll.style.height.value.value;
            Add(Ui.Col(10, _tabs, _scroll, _status, _use).Grow());
            Stage.Avatar.SetLook(Partie.Profile.O("look"));
            Chosen = Mine();
            Refresh();
            var active = Reglages.S("model");
            if (active == "") return;
            if (VroidHub.Is(active)) Select(Bibliotheque.Hub(active));
            else if (Bibliotheque.Find(active) is Bibliotheque.Fiche e) Select(e);
            else if (File.Exists(active)) ImportFile(active, true); // modèle choisi avec la v0.1
        }

        static Bibliotheque.Fiche Mine() => new Bibliotheque.Fiche { Id = "moi", Name = "Mon personnage YAM", Kind = "YAM", Look = Partie.Profile.O("look"), Demo = true };

        public void ShowTab(int i)
        {
            _tab = i;
            _asked = "";
            _look = null;
            Refresh();
            _scroll.scrollOffset = Vector2.zero;
        }

        static bool Worn(Bibliotheque.Fiche e) => e.File_ != "" ? e.File_ == Reglages.S("model") : Reglages.S("model") == "" && Obj.Same(e.Look, Partie.Profile.O("look"));

        void Say(string text, bool bad = false)
        {
            _status.Words(text);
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
            _title.Words(Bibliotheque.Called(Chosen));
            _use.SetEnabled(!Busy && !Worn(Chosen));
            // Petit écran : quand le bouton ne sert pas, sa place revient à la liste.
            bool wide = Fenetre.Low && _tab == 4 && !Busy && Worn(Chosen);
            _use.Show(!wide);
            if (Fenetre.Low) _scroll.style.height = _tall + (wide ? 58 : 0);
            _use.Words(Busy ? VroidHub.Progress > 0 ? $"Téléchargement {VroidHub.Progress * 100:0} %" : "Chargement…" : Worn(Chosen) ? "Avatar porté" : "Porter cet avatar");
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
            var b = Ui.Button("", () => Select(e)).Class("carte").Size(112, 128).Pressed(e.Id == Chosen.Id).Hint(Bibliotheque.Called(e));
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
            b.Add(Ui.Col(1, pic, Ui.Label(Bibliotheque.Called(e), 12, 600, "centre").Class("une-ligne"), Ui.Label(Worn(e) ? "Porté" : e.Kind, 11, 600, Worn(e) ? "bon" : "doux").Class("centre")).Ghost());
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
            Say(e.Known ? Bibliotheque.Called(e) + " est déjà dans la bibliothèque." : Bibliotheque.Called(e) + " ajouté à la bibliothèque.");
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
            Stage.Avatar.SetLook(Partie.Profile.O("look"));
            var steps = schedule.Execute(() => { if (Busy && VroidHub.Progress > 0) _use.Words($"Téléchargement {VroidHub.Progress * 100:0} %"); }).Every(100);
            var bad = await Stage.Avatar.Use(e.File_);
            steps.Pause();
            Busy = false;
            if (_gone) return;
            if (bad != "")
            {
                Say(bad, true);
                Chosen = Mine();
                Stage.Avatar.SetLook(Chosen.Look);
            }
            Refresh();
            if (VroidHub.Is(e.File_))
            {
                if (bad == "") { Chosen = Bibliotheque.Hub(e.File_); Refresh(); }
                return;
            }
            if (bad == "" && !File.Exists(Bibliotheque.ThumbPath(e))) Apercu.Portrait(e.File_, _ => { if (!_gone && _tab == 0 && !Busy) Refresh(); });
        }

        async void WearIt()
        {
            if (Chosen.File_ != "")
            {
                Reglages.Put("model", Chosen.File_);
                VroidHub.Worn(Chosen.File_);
                Finished?.Invoke(Bibliotheque.Called(Chosen) + " est votre avatar");
                return;
            }
            if (!Obj.Same(Chosen.Look, Partie.Profile.O("look")) && !(await Partie.Act("set_look", new Obj { ["look"] = Chosen.Look })).B("ok"))
            {
                Say("Cette tenue ne peut plus être portée.", true);
                return;
            }
            Reglages.Put("model", "");
            VroidHub.Worn("");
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
                if (VroidHub.Get(Chosen.File_) is ModeleHub h) { if (h.Author != "" && h.Author != d.Author) _body.Put(Line("Auteur sur VRoid Hub", h.Author)); Terms(h); }
                else foreach (var (a, b) in d.Rules) _body.Put(Line(a, b));
                if (d.Kind == "") _body.Put(Ui.Para("Ce format ne contient pas de licence. Vérifiez vos droits auprès de l'auteur.", 14));
                else if (d.OnlyAuthor && !VroidHub.Is(Chosen.File_)) _body.Put(Ui.Para("L'auteur limite l'usage de cet avatar. Portez-le seulement si vous en êtes l'auteur ou si vous avez son accord.", 14, "mal"));
                _body.Put(Line("Contenu", $"{d.Materials.Count} matériaux MToon, {m.SpringCount} chaînes Spring Bones, {d.Expressions.Count} expressions"));
            }
            if (Chosen.Demo) return;
            if (_asked == Chosen.Id)
                _body.Put(Ui.Para($"Supprimer « {Bibliotheque.Called(Chosen)} » de la bibliothèque ? Cette copie sera effacée, votre fichier d'origine ne sera pas touché.", 14, "mal"),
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
            Say(Bibliotheque.Called(e) + " supprimé de la bibliothèque.");
            Select(Mine());
            ShowTab(0);
        }

        // --- VRoid Hub -----------------------------------------------------------------------------------------

        string _list = "miens", _hubText = "";
        ModeleHub _look; // avatar dont les conditions sont affichées
        List<ModeleHub> _found;
        object _next;
        int _hidden, _ask;
        bool _loading, _woken;

        void HubChanged() { if (!_gone && _tab == 4 && !Busy) Refresh(); }

        void HubTab()
        {
            if (!_woken && VroidHub.Source != null && !VroidHub.Source.Configured) { _woken = true; schedule.Execute(VroidHub.Wake); } // le serveur n'avait peut-être pas répondu
            if (VroidHub.Source == null || !VroidHub.Source.Configured)
                _body.Put(Ui.Para(VroidHub.Source != null && VroidHub.Source.Missing != "" ? VroidHub.Source.Missing : "La connexion directe à VRoid Hub n'est pas encore ouverte.", 15, ""),
                    Ui.Para("Vous pouvez ouvrir VRoid Hub, télécharger un avatar au format VRM quand son auteur l'autorise, puis importer le fichier dans la bibliothèque. Un avatar créé avec VRoid Studio s'exporte aussi en VRM.", 15),
                    OpenHub(), Ui.Button("Importer le fichier VRM", Browse, true));
            else if (VroidHub.Waiting) HubWaiting();
            else if (!VroidHub.Connected) HubLogin();
            else if (_look != null) HubTerms(_look);
            else HubList();
        }

        static Button OpenHub() => Ui.Button("Ouvrir VRoid Hub dans le navigateur", () => Navigateur.Open("https://hub.vroid.com/en"));

        void HubLogin()
        {
            _body.Put(Ui.Para("Portez vos avatars VRoid Hub sans les télécharger à la main.", 16, ""),
                Ui.Para("La connexion se fait sur le site de pixiv, dans votre navigateur. YAM World ne voit jamais votre mot de passe.", 15),
                Ui.Button(VroidHub.Source.Saved ? "Retrouver mon compte" : "Se connecter avec pixiv", HubConnect, true), OpenHub());
        }

        async void HubConnect()
        {
            Say("");
            var bad = await VroidHub.Login();
            if (_gone) return;
            if (bad != "") Say(bad, true);
            else if (VroidHub.Connected) { Say("Connecté à VRoid Hub."); _found = null; }
            Refresh();
        }

        void HubWaiting()
        {
            _body.Put(Ui.Para("Terminez la connexion dans votre navigateur, puis revenez dans YAM World.", 16, ""));
            if (VroidHub.Source.Manual)
            {
                TextField code = null;
                void Send() { if (code.value.Trim() != "") VroidHub.Source.Code(code.value); }
                code = Ui.Field("Code affiché par la page", 700, Send).Grow();
                _body.Put(Ui.Row(6, code, Ui.Button("Valider", Send, true)));
            }
            _body.Put(Ui.Flow(8, Ui.Button("Rouvrir la page de connexion", () => VroidHub.Source.Reopen()), Ui.Button("Ne plus attendre", VroidHub.StopWaiting)));
        }

        void HubList()
        {
            var bye = Ui.Button("Se déconnecter", () => { VroidHub.Logout(); _found = null; _look = null; if (VroidHub.Is(Chosen.File_)) Select(Mine()); Say(VroidHub.Source.Keeps ? "Compte déconnecté. Les avatars gardés sur cet appareil sont effacés." : "Compte déconnecté. L'autorisation donnée à YAM World est retirée."); Refresh(); });
            _body.Put(Ui.Row(8, Ui.Label("Compte : " + Dossier.Left(VroidHub.Account, 30), 15, 700).Class("une-ligne").Grow(), bye),
                Ui.Segments(new[] { ("miens", "Mes avatars"), ("aimes", "Avatars aimés") }, _list, id => { _list = id; _found = null; Refresh(); }, 42));
            if (_found == null) { _found = new List<ModeleHub>(); _next = null; _hidden = 0; HubMore(); }
            var grid = Ui.Flow(8);
            foreach (var m in _found) grid.Put(HubCard(m));
            _body.Put(grid);
            if (_loading) _body.Put(Ui.Para("Chargement de la liste…", 15));
            else if (_hubText != "") _body.Put(Ui.Para(_hubText, 15, "mal"), Ui.Button("Réessayer", () => { _hubText = ""; if (_found.Count == 0) _found = null; else HubMore(); Refresh(); }));
            else
            {
                if (_found.Count == 0) _body.Put(Ui.Para(_list == "miens" ? "Aucun avatar sur ce compte. Publiez-en un avec VRoid Studio, même en privé, et il apparaîtra ici." : "Aucun avatar aimé que YAM World puisse utiliser.", 15));
                if (_next != null) _body.Put(Ui.Button("Voir plus", () => { HubMore(); Refresh(); }));
            }
            if (_hidden > 0) _body.Put(Ui.Para($"{_hidden} avatar{(_hidden > 1 ? "s" : "")} non proposé{(_hidden > 1 ? "s" : "")} : les conditions de l'auteur ou la limite d'âge ne permettent pas de les porter ici.", 14));
            if (!VroidHub.Source.Keeps) _body.Put(Ui.Para("Un avatar n'est téléchargé que si vous le chargez. Il n'est pas enregistré sur cet appareil. Votre choix vous suit sur vos autres appareils.", 14), OpenHub());
            else _body.Put(Ui.Para($"Un avatar n'est téléchargé que si vous le chargez. L'appareil garde les {VroidHub.Kept} derniers, sous forme chiffrée.", 14),
                Ui.Flow(8, Ui.Button("Libérer l'espace", () => { VroidHub.Clear(); Say("Avatars VRoid Hub effacés de cet appareil. Ils seront téléchargés de nouveau au besoin."); }), OpenHub()));
        }

        async void HubMore()
        {
            int k = ++_ask;
            _loading = true;
            var (models, hidden, next, bad) = await VroidHub.List(_list, _next);
            if (_gone || k != _ask) return;
            _loading = false;
            _found ??= new List<ModeleHub>();
            _found.AddRange(models.Where(m => _found.All(o => o.Id != m.Id)));
            _hidden += hidden;
            if (bad == "") _next = next;
            _hubText = bad;
            HubChanged();
        }

        Button HubCard(ModeleHub m)
        {
            var b = Ui.Button("", () => { _look = m; Say(""); Refresh(); _scroll.scrollOffset = Vector2.zero; }).Class("carte").Size(112, 146).Pressed(VroidHub.PathOf(m) == Chosen.File_).Hint(Langue.Brut(m.Name));
            b.userData = m.Id;
            var pic = Ui.Picture(null, 96, 76);
            Fill(pic, m.Thumb);
            b.Add(Ui.Col(1, pic, Ui.Label(Langue.Brut(m.Name), 12, 600, "centre").Class("une-ligne"), Ui.Label(Langue.Brut(m.Author), 11, 500, "doux").Class("centre", "une-ligne"), Ui.Label(VroidHub.PathOf(m) == Reglages.S("model") ? "Porté" : m.Format, 11, 600, VroidHub.PathOf(m) == Reglages.S("model") ? "bon" : "doux").Class("centre")).Ghost());
            return b;
        }

        static async void Fill(VisualElement pic, string url)
        {
            if (url == "") return;
            var t = await VroidHub.Thumb(url);
            if (t != null) pic.style.backgroundImage = t;
        }

        void HubTerms(ModeleHub m)
        {
            bool shown = Chosen.File_ == VroidHub.PathOf(m);
            var pic = Ui.Picture(null, 84, 84);
            Fill(pic, m.Thumb);
            _body.Put(Ui.Row(12, pic, Ui.Col(3, Ui.Label(Langue.Brut(m.Name), 18, 700), Ui.Label("Auteur : " + (m.Author != "" ? Langue.Brut(m.Author) : "non précisé"), 14, 600), Ui.Label(m.Format + (m.Weight > 0 ? $", {m.Weight / 1048576f:0.0} Mo" : "") + (m.Triangles > 0 ? $", {Ui.Count(m.Triangles)} triangles" : ""), 13, 500, "doux")).Grow()));
            if (m.Heavy) _body.Put(Ui.Para("Cet avatar est lourd pour cet appareil : le jeu peut ralentir.", 14, "mal"));
            Terms(m);
            var load = Ui.Button(shown ? "Avatar chargé" : "J'accepte, charger l'avatar", () => { _look = null; Select(Bibliotheque.Hub(VroidHub.PathOf(m))); }, true);
            load.SetEnabled(!shown && !Busy);
            _body.Put(Ui.Flow(8, load, Ui.Button("Retour à la liste", () => { _look = null; Refresh(); }), Ui.Button("Voir sur VRoid Hub", () => Navigateur.Open(m.Page))));
        }

        void Terms(ModeleHub m)
        {
            _body.Put(Ui.Label(VroidHub.Terms, 16, 700));
            foreach (var (a, b) in m.Terms) _body.Put(Line(a, b));
            _body.Put(Ui.Para("YAM World porte cet avatar sans le modifier, le partager ni l'exporter, et sans violence ni contenu sexuel. Il n'est visible que par vous : les autres joueurs voient votre avatar YAM.", 14));
        }
    }
}
