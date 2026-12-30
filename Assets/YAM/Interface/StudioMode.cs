using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// YAM Fashion Studio : avatar, coiffures, vêtements, matières, accessoires, tenues enregistrées et importation.
    /// Sert aussi à créer son personnage.
    public class StudioMode : VisualElement
    {
        public event Action<Obj, string> Done;

        const float Wide = 540;
        static readonly string[] Nick = { "Mangue", "Colibri", "Papaye", "Lagon", "Tamarin", "Gingembre", "Luciole", "Pirogue", "Cannelle", "Corail", "Baobab", "Mousson" };
        static readonly (string name, string[] slots)[] Sections = {
            ("Avatar", new[] { "base" }), ("Éditeur", new string[0]), ("Matériaux", new string[0]), ("Cheveux", new[] { "hair" }), ("Vêtements", new[] { "top", "jacket", "bottom", "legs", "shoes" }),
            ("Accessoires", new[] { "head", "face", "neck", "back" }), ("Accessibilité", new[] { "chair", "aid", "ear" }), ("Mes tenues", new string[0]), ("Importer", new string[0]) };
        static readonly (string id, string label)[] EditorTabs = { ("visage", "Visage"), ("yeux", "Yeux & Sourcils"), ("bouche", "Nez & Bouche"), ("corps", "Corps"), ("teints", "Peau & Cheveux") };
        static readonly Dictionary<string, string> SlotNames = new Dictionary<string, string> { ["top"] = "Haut", ["jacket"] = "Veste", ["bottom"] = "Bas", ["legs"] = "Jambes", ["shoes"] = "Chaussures", ["head"] = "Tête", ["face"] = "Visage", ["neck"] = "Cou", ["back"] = "Dos", ["chair"] = "Fauteuil roulant", ["aid"] = "Aide à la marche", ["ear"] = "Audition" };
        static readonly (string key, string name)[] ChairParts = { ("chair_color", "Cadre"), ("chair_seat", "Assise"), ("chair_wheels", "Roues"), ("chair_light", "Lumières"), ("chair_glow", "Animation des lumières"), ("chair_side", "Commande du fauteuil") };
        static readonly (string key, string name, float low, float high)[] Gear = { ("s", "Taille", 0.1f, 5), ("x", "Gauche, droite", -0.6f, 0.6f), ("y", "Hauteur", -0.6f, 0.6f), ("z", "Avant, arrière", -0.6f, 0.6f), ("ry", "Rotation", -180, 180), ("rx", "Inclinaison", -180, 180) };
        static readonly string[] Images = { ".png", ".jpg", ".jpeg", ".webp" }, Models = { ".vrm", ".glb" };

        public Obj Look;
        /// Handicap de l'avatar : 0 pas choisi, 1 sans, 2 avec, 3 préfère ne pas préciser. Jamais montré aux autres.
        public int Access;
        bool _asked2; // l'étape a été montrée pendant la création
        public Obj Style = Penderie.Empty();
        public string Target = ""; // avatar importé retouché, "" pour l'avatar YAM
        public string Section { get; private set; } = "Avatar";
        public readonly Scene Stage;

        public bool Busy => _busy;
        public string Status => _status.text;

        readonly bool _creating;
        readonly Pile _who = Ui.Flow(6), _tabs = Ui.Flow(6), _body = Ui.Col(10);
        readonly ScrollView _scroll;
        readonly Label _status = Ui.Para("", 14);
        readonly Button _confirm;
        readonly TextField _name;
        string _slot = "base", _filter = "all", _material = "", _asked = "", _edTab = "visage", _camMode = "body";
        readonly Dictionary<string, Button> _focusBtns = new Dictionary<string, Button>();
        Penderie.Examen _survey;
        Obj _before; // retouches avant le dernier choix, si l'avatar le refuse
        int _gear;
        bool _busy, _gone, _sure; // _sure : achat demandé une fois, à confirmer

        public StudioMode(bool creating)
        {
            _creating = creating;
            RegisterCallback<DetachFromPanelEvent>(_ => _gone = true);
            Look = (Partie.Profile.O("look") ?? Catalogue.DefaultLook()).Copy();
            Access = creating ? 0 : Partie.Profile.I("access");
            style.flexDirection = Ui.Across;
            Stage = new Scene(Fenetre.Low ? 340 : 360, Fenetre.Low ? Hud.View.y - (creating ? 246 : 240) : Mathf.Clamp(Hud.View.y - (creating ? 430 : 364), 196, 408));
            var frame = new VisualElement().Class("fond");
            frame.style.paddingLeft = frame.style.paddingRight = frame.style.paddingTop = frame.style.paddingBottom = 6;
            frame.Add(Stage);
            var focus = Ui.Flow(6);
            foreach (var (id, lbl) in new[] { ("face", "Visage"), ("bust", "Buste"), ("body", "Corps") })
            {
                var b = Choice(lbl, id == _camMode, () => SetCamMode(id), 32);
                _focusBtns[id] = b;
                focus.Put(b);
            }
            focus.style.justifyContent = Justify.Center;
            var left = Ui.Col(6, _who, frame, Tools(Stage, true, Shuffle), focus);
            if (Langue.Rtl) left.style.marginLeft = 20; else left.style.marginRight = 20;
            if (creating)
            {
                _who.Show(false);
                _name = Ui.Field("Votre pseudo", 16, Appareil.Mobile ? null : Finish).Grow();
                _name.value = Hud.Wish;
                left.Put(Ui.Row(6, _name, Ui.IconButton("dice", "Pseudo au hasard", () => _name.value = Nick[UnityEngine.Random.Range(0, Nick.Length)] + UnityEngine.Random.Range(10, 100))));
                Say("N'utilisez pas votre vrai nom.");
            }
            Add(left);
            _scroll = Ui.Scroll(_body, 330);
            _confirm = Ui.Button("", Finish, true);
            _confirm.style.minHeight = 48;
            var right = Ui.Col(10, _tabs, _scroll, _status, _confirm).Grow();
            right.style.maxWidth = Wide + 20;
            Add(right);
            Stage.Avatar.Refused += Refused;
            Stage.Avatar.Dressed += () => _before = Style.Copy();
            var worn = Reglages.S("model");
            Choose(creating || worn == "" || !Modele.Exists(worn) ? "" : worn);
        }

        /// Commandes d'une scène d'aperçu, communes aux deux studios.
        public static Pile Tools(Scene s, bool full, Action dice = null)
        {
            Button spin = null, sit = null;
            bool sitting = false;
            spin = Ui.IconButton("spin", "Rotation automatique", () => { s.Spin = !s.Spin; spin.Pressed(s.Spin); }, "", 20);
            var bar = Ui.Row(full ? 5 : 8, Ui.IconButton("left", "Tourner à gauche", () => s.Turn(-1), "", 20), Ui.IconButton("right", "Tourner à droite", () => s.Turn(1), "", 20),
                Ui.IconButton("plus", "Zoom avant", () => s.Zoom(-1), "", 20), Ui.IconButton("minus", "Zoom arrière", () => s.Zoom(1), "", 20), Ui.IconButton("center", "Recentrer", s.Center, "", 20), spin);
            if (full)
            {
                sit = Ui.IconButton("seat", "Voir assis", () => { sitting = !sitting; sit.Pressed(sitting); s.Act(sitting ? "sit" : ""); }, "", 20);
                bar.Put(sit, Ui.IconButton("dice", "Tenue au hasard", dice, "", 22));
            }
            bar.style.justifyContent = Justify.Center;
            return bar;
        }

        void Say(string text, bool bad = false)
        {
            _status.Words(text);
            _status.EnableInClassList("mal", bad);
            _status.EnableInClassList("doux", !bad);
        }

        /// Choisit qui l'on habille : l'avatar YAM, vu par tous, ou l'avatar importé, vu sur cet appareil.
        async void Choose(string path)
        {
            Target = path;
            Style = _creating ? Penderie.Empty() : Penderie.LoadStyle(path);
            _before = Style.Copy();
            _material = _asked = "";
            _gear = 0;
            if (path == "")
            {
                _survey = null;
                _busy = false;
                Stage.Avatar.SetLook(Look);
                _ = Stage.Avatar.Use("");
                Stage.Avatar.SetStyle(Style);
                ShowSection(Section == "Accessibilité" ? "Accessibilité" : "Avatar");
                return;
            }
            _busy = true;
            Refresh();
            Stage.Avatar.SetLook(Look);
            Stage.Avatar.SetStyle(Style);
            var bad = await Stage.Avatar.Use(path);
            if (_gone || Target != path) return;
            _busy = false;
            if (bad != "")
            {
                Say(bad, true);
                Choose("");
                return;
            }
            _survey = Penderie.Survey(Stage.Avatar.Body.M, Style);
            ShowSection(Section == "Accessibilité" ? "Accessibilité" : "Matériaux");
        }

        void Refused(string text)
        {
            Say(text, true);
            Style = _before.Copy();
            Stage.Avatar.SetStyle(Style);
            Refresh();
        }

        // --- Rubriques --------------------------------------------------------------------------------

        /// Clés d'accessibilité : toujours enregistrées dans Look, visibles sur l'avatar YAM comme sur un avatar VRoid / importé.
        static bool IsAccessKey(string key) => key == "chair" || key == "aid" || key == "ear" || key.StartsWith("chair_");

        /// Emplacements proposés dans une rubrique, selon l'avatar habillé.
        string[] Slots(string name)
        {
            var all = Sections.First(s => s.name == name).slots;
            return Target == "" || name == "Accessibilité" ? all : all.Where(s => _survey?.Slots.Contains(s) == true).ToArray();
        }

        bool Offered(string n) => n == "Accessibilité" || n == "Éditeur" ? true : n == "Matériaux" ? Target != "" : n == "Avatar" || n == "Mes tenues" ? Target == "" && !(_creating && n == "Mes tenues") : n == "Importer" ? !_creating : Slots(n).Length > 0;

        public void SetCamMode(string mode)
        {
            _camMode = mode;
            foreach (var kv in _focusBtns) kv.Value.Pressed(kv.Key == mode);
            Stage.Focus(mode);
        }

        public void ShowSection(string name, string slot = "")
        {
            Section = name;
            _asked2 |= name == "Accessibilité";
            var list = Slots(name);
            if (list.Contains(slot)) _slot = slot;
            else if (!list.Contains(_slot)) _slot = list.FirstOrDefault() ?? "";
            _asked = "";
            if (name == "Éditeur" && !VroidHub.Is(Target) && _survey?.Locked != true)
                SetCamMode(_edTab == "corps" ? "body" : _edTab == "teints" ? "bust" : "face");
            Refresh();
            _scroll.scrollOffset = Vector2.zero;
        }

        /// Tenue affichée : partagée pour l'avatar YAM, retouches locales pour un avatar importé.
        Obj Now => Penderie.Mix(Look, Style, Target != "");
        Obj Own => Style.O("look");
        Obj Paint => Style.O("paint");

        public void Put(string key, object value)
        {
            Say("");
            bool piece = value is string v && v.StartsWith("p:");
            if (Target == "" || IsAccessKey(key))
            {
                if (Catalogue.Slots.Contains(key))
                {
                    Own.Remove(key);
                    Paint.Remove(key);
                    if (piece)
                    {
                        Own[key] = value;
                        Look[key + "_mat"] = 0;
                    }
                    else Catalogue.PutOn(Look, key, (string)value);
                }
                else Look[key] = value;
            }
            else if (Catalogue.Slots.Contains(key))
            {
                if ((string)value == "") Own.Remove(key);
                else
                {
                    var full = Now;
                    Catalogue.PutOn(full, key, (string)value);
                    Own[key] = value;
                    if (full.ContainsKey(key + "_mat")) Own[key + "_mat"] = piece ? 0 : full[key + "_mat"];
                    Penderie.Complete(Own, Stage.Avatar.Body.M);
                }
            }
            else Own[key] = value;
            Show();
        }

        void Show()
        {
            Stage.Avatar.SetLook(Look);
            Stage.Avatar.SetStyle(Style);
            Refresh();
        }

        void Shuffle()
        {
            if (Target != "") { Say("Le hasard s'applique à l'avatar YAM."); return; }
            var fresh = Catalogue.RandomLook(new System.Random());
            foreach (var k in Look.Keys) if (k.StartsWith("chair") || k == "aid" || k == "ear") fresh[k] = Look[k];
            Look = fresh;
            Style = Penderie.Empty();
            Show();
        }

        static bool Mine(string id) => Partie.Profile.L("wear")?.Contains(id) == true;

        List<string> Missing()
        {
            var worn = Now;
            return Catalogue.Slots.SelectMany(s => new[] { Look.S(s), worn.S(s) }).Where(id => Catalogue.Wear.O(id)?.I("price") > 0 && !Mine(id)).Distinct().ToList();
        }

        // --- Affichage ------------------------------------------------------------------------------------

        void Refresh()
        {
            _who.Clear();
            var worn = Reglages.S("model");
            if (!_creating && worn != "")
                foreach (var (path, name) in new[] { ("", "Avatar YAM"), (worn, Dossier.Left(Bibliotheque.Find(worn)?.Name ?? VroidHub.Get(worn)?.Name ?? Path.GetFileName(worn), 22)) })
                    _who.Put(Choice(name, Target == path, () => Choose(path)));
            _tabs.Clear();
            foreach (var (n, _) in Sections)
                if (Offered(n)) _tabs.Put(Choice(n, n == Section, () => ShowSection(n), 40));
            _body.Clear();
            if (_busy) _body.Put(Ui.Para("Préparation…", 16, ""));
            else if (Section == "Éditeur") Editor();
            else if (Section == "Matériaux") Materials();
            else if (Section == "Mes tenues") Outfits();
            else if (Section == "Importer") Import();
            else Wardrobe();
            Confirm();
        }

        static Button Choice(string text, bool on, Action action, float height = 36)
        {
            var b = Ui.Button(text, action).Pressed(on);
            b.style.minHeight = height;
            return b;
        }

        void Confirm()
        {
            var miss = Missing();
            _sure = false;
            _confirm.SetEnabled(!_busy);
            if (miss.Count == 0) { _confirm.Words(_creating ? "Entrer dans YAM World" : "Porter cette tenue"); return; }
            int total = miss.Sum(id => Catalogue.Wear.O(id).I("price")), coins = Roles.Have("");
            _confirm.Words(total > coins ? $"Il manque {total - coins} YAMS" : $"Acheter et porter : {total} YAMS");
            if (total > coins) _confirm.SetEnabled(false);
        }

        void Title(string text) => _body.Put(Ui.Label(text, 14, 700, "doux"));
        static IEnumerable<Color> Colors(string table) => Catalogue.Data.L(table).Select(Catalogue.Col);
        static IEnumerable<(int, string)> Numbered(IEnumerable<object> names) => names.Select((n, i) => (i, (string)n));

        void Wardrobe()
        {
            var list = Slots(Section);
            if (Section == "Accessibilité" && !Step_()) return;
            if (list.Length > 1) _body.Put(Ui.Segments(list.Select(s => (s, SlotNames[s])), _slot, s => { _slot = s; Refresh(); }, 36));
            if (_slot == "base") _body.Put(Ui.Para("Onze avatars 3D gratuits. Vêtements et coiffures s'adaptent à chacun.", 14));
            else if (Section == "Accessibilité") _body.Put(Ui.Para("Gratuit et modifiable à tout moment. Toutes les activités restent accessibles, danse comprise.", 14));
            else if (!_creating) _body.Put(Ui.Segments(new[] { ("all", "Tout"), ("mine", "Inventaire"), ("shop", "Boutique") }, _filter, f => { _filter = f; Refresh(); }, 36));
            if (_slot == "chair")
                foreach (var (power, name) in Powers)
                {
                    if (power != "") Title(name);
                    _body.Put(Grid(power));
                }
            else _body.Put(Grid());
            var worn = Now;
            var id = worn.S(_slot);
            if (_slot == "base")
            {
                Title("Peau");
                _body.Put(Ui.Swatches(Colors("SKINS"), Look.I("skin"), i => Put("skin", i)));
                Title("Yeux");
                _body.Put(Ui.Swatches(Colors("EYE_COLORS"), Look.I("eye_color"), i => Put("eye_color", i)));
                if (!_creating) _body.Put(Ui.Button("Avatars importés : YAM Avatar Studio", Hud.Me.StudioWindow));
                return;
            }
            if (id == "" || id == "face_rousseur" || id == "legs_combinaison") return;
            if (_slot == "chair") { Chair(); return; }
            if ((_slot == "aid" && id != "aid_canne_blanche") || _slot == "ear")
            {
                Title("Couleur");
                _body.Put(Ui.Swatches(Colors("CLOTH_COLORS"), Look.I("chair_color"), i => Put("chair_color", i)));
                return;
            }
            var mat = _slot + "_mat";
            bool mats = worn.ContainsKey(mat);
            if (mats)
            {
                Title("Matière");
                bool own = Catalogue.Wear.O(id)?.B("own") == true || id.StartsWith("p:");
                _body.Put(Ui.Segments(Numbered(Catalogue.Data.L("FINISHES")).Where(f => f.Item1 > 0 || own || _slot != "hair"), worn.I(mat), i => Put(mat, i), 36));
            }
            if (mats && worn.I(mat) == 0) _body.Put(Ui.Para("Couleurs d'origine. Choisissez une matière pour teindre la pièce.", 14));
            else
            {
                Title("Couleur");
                _body.Put(Ui.Swatches(Colors(_slot == "hair" ? "HAIR_COLORS" : "CLOTH_COLORS"), worn.I(_slot + "_color"), i => Put(_slot + "_color", i)));
                if (worn.ContainsKey(_slot + "_tex"))
                {
                    Title("Motif");
                    _body.Put(Ui.Segments(Numbered(Catalogue.Data.L("MOTIFS")), worn.I(_slot + "_tex"), i => Put(_slot + "_tex", i), 36));
                    if (worn.I(_slot + "_tex") > 0 || id == "top_rayures")
                    {
                        Title("Couleur du motif");
                        _body.Put(Ui.Swatches(Colors("CLOTH_COLORS"), worn.I(_slot + "_color2"), i => Put(_slot + "_color2", i)));
                    }
                }
            }
            if ((_slot == "top" || _slot == "bottom" || _slot == "jacket") && !_creating) Picture(_slot);
        }

        /// Trois propulsions, trois rangées.
        static readonly (string power, string name)[] Powers = { ("", ""), ("manual", "Fauteuils manuels"), ("electric", "Fauteuils électriques"), ("hybrid", "Fauteuil hybride, avec assistance électrique") };

        VisualElement Grid(string power = null)
        {
            var grid = Ui.Flow(7);
            var worn = Now;
            string filter = Section == "Accessibilité" ? "all" : _filter;
            bool optional = Catalogue.OptionalSlots.Contains(_slot);
            if ((optional || Target != "") && filter != "shop" && string.IsNullOrEmpty(power)) grid.Put(Card("", optional ? "Aucun" : "D'origine", worn.S(_slot) == "", 0));
            foreach (var e in Catalogue.Wear)
            {
                var w = (Obj)e.Value;
                int price = w.I("price");
                bool mine = price == 0 || Mine(e.Key);
                if (w.S("slot") != _slot || _creating && price > 0 || filter == "mine" && !mine || filter == "shop" && mine) continue;
                if (power != null && w.S("power") != power) continue;
                // Ces volumes demandent la base rasée des avatars YAM.
                if (Target != "" && Accessoires.Volumes.Contains(e.Key)) continue;
                grid.Put(Card(e.Key, w.S("name"), worn.S(_slot) == e.Key, mine ? 0 : price));
            }
            if (!_creating && filter != "shop")
                foreach (var p in Penderie.Pieces())
                    if (p.S("slot") == _slot && power == null) grid.Put(Card(p.S("id"), p.S("name"), worn.S(_slot) == p.S("id"), 0));
            return grid.childCount == 0 && power == null ? (VisualElement)Ui.Para("Vous avez déjà tout ce rayon.", 15) : grid;
        }

        Button Card(string id, string title, bool on, int price)
        {
            var b = Choice("", on, () => Put(_slot, id)).Class("carte").Size(98, 118).Hint(title);
            b.userData = id;
            var pic = id == "" ? null : Apercu.Saved(Path.Combine(Catalogue.Root, "fashion", "vignettes", id + ".png"));
            VisualElement lead = pic != null ? Ui.Picture(pic, 80, 72) : new Icone(id == "" ? "close" : "shirt", 34, "doux");
            if (pic == null) { lead.style.height = 72; lead.style.alignSelf = Align.Center; }
            b.Add(Ui.Col(1, lead, Ui.Label(title, 12, 600, "centre").Class("une-ligne"), price > 0 ? Ui.Price(price) : on && id != "" ? Ui.Label("Porté", 11, 700, "bon").Class("centre") : null).Ghost());
            return b;
        }

        /// Étape « handicap » de l'avatar. Vrai si l'on montre les équipements.
        bool Step_()
        {
            Title("Mon avatar");
            _body.Put(Ui.Flow(8).Put(new[] { (1, "Sans handicap"), (2, "Avec handicap"), (3, "Préfère ne pas préciser") }.Select(o => Choice(o.Item2, Access == o.Item1, () =>
            {
                Access = o.Item1;
                if (Access == 1) foreach (var k in new[] { "chair", "aid", "ear" }) Look[k] = "";
                Show();
            }, 44)).ToArray()), Ui.Para("Ce choix concerne seulement votre avatar. Aucune information médicale n'est demandée, et les autres joueurs ne voient pas votre réponse.", 14));
            return Access > 1 || Look.S("chair") + Look.S("aid") + Look.S("ear") != "";
        }

        void Chair()
        {
            foreach (var (key, name) in ChairParts)
            {
                if (key == "chair_glow" && Look.I("chair_light") == 0 || key == "chair_wheels" && Fauteuil.Imported(Look.S("chair"))) continue;
                if (key == "chair_side" && Monde.Power(Look.S("chair")) != "electric") continue;
                Title(name);
                if (key == "chair_side") _body.Put(Ui.Segments(new[] { (0, "À droite"), (1, "À gauche") }, Look.I(key), i => Put(key, i), 36));
                else if (key == "chair_wheels") _body.Put(Ui.Segments(Numbered(Catalogue.Data.L("CHAIR_WHEELS")), Look.I(key), i => Put(key, i), 36));
                else if (key == "chair_glow") _body.Put(Ui.Segments(Numbered(Catalogue.Cars.L("GLOWS")), Look.I(key), i => Put(key, i), 36));
                else if (key == "chair_light") _body.Put(Ui.Swatches(Catalogue.Cars.L("LIGHTS").Select(l => Catalogue.Col(((Obj)l)["c"])), Look.I(key), i => Put(key, i), i => ((Obj)Catalogue.Cars.L("LIGHTS")[i]).S("name", "Couleur " + (i + 1))));
                else _body.Put(Ui.Swatches(Colors("CLOTH_COLORS"), Look.I(key), i => Put(key, i)));
            }
        }

        // --- Images personnelles ------------------------------------------------------------------------------

        void Picture(string key)
        {
            Title("Mon image");
            var p = Paint.O(key);
            var row = Ui.Row(8, Ui.Button("Choisir une image", () => Choix.Ask("Choisir une image", Images, f => SetPicture(key, f))));
            bool has = p != null && p.ContainsKey("picture");
            if (has) row.Put(Ui.Button("Retirer", () =>
            {
                p.Remove("picture");
                p.Remove("size");
                if (p.Count == 0) Paint.Remove(key);
                Show();
            }));
            _body.Put(row);
            if (has) _body.Put(Ui.Slider("Répétition", 1, 12, (float)p.F("size", 4), v => { p["size"] = (double)v; Stage.Avatar.SetStyle(Style); }));
            _body.Put(Ui.Para("Visible seulement sur cet appareil : les autres joueurs voient la couleur choisie.", 13));
        }

        public void SetPicture(string key, string file)
        {
            var name = Penderie.AddImage(file);
            if (name == "") { Say("Cette image ne peut pas être lue.", true); return; }
            var p = Paint.O(key);
            if (p == null) Paint[key] = p = new Obj();
            p["picture"] = name;
            p["size"] = 4.0;
            Show();
        }

        // --- Éditeur d'avatars temps réel (BlendShapes, os humanoïdes, teintes) -----------------------------

        Obj EditorData()
        {
            if (!(Style.O("editor") is Obj ed)) Style["editor"] = ed = EditeurAvatar.EmptyEditor();
            foreach (var k in new[] { "bones", "shapes", "tones" })
                if (!(ed.O(k) is Obj)) ed[k] = new Obj();
            return ed;
        }

        public void ShowEditorTab(string tab)
        {
            _edTab = tab;
            if (tab == "visage" || tab == "yeux" || tab == "bouche") SetCamMode("face");
            else if (tab == "teints") SetCamMode("bust");
            else SetCamMode("body");
            Refresh();
            _scroll.scrollOffset = Vector2.zero;
        }

        void ApplyEditorNow() => Stage.Avatar.ApplyEditorLive(Style);

        public void SetEditorBone(string key, float value)
        {
            var spec = EditeurAvatar.Spec(key);
            if (spec == null) return;
            var bones = EditorData().O("bones");
            float v = Mathf.Clamp(value, spec.Value.Low, spec.Value.High);
            if (Mathf.Abs(v - spec.Value.Default) <= 0.0005f) bones.Remove(key);
            else bones[key] = (double)v;
            ApplyEditorNow();
        }

        public void SetEditorShape(string key, float value)
        {
            var shapes = EditorData().O("shapes");
            float v = Mathf.Clamp01(value);
            if (v <= 0.001f) shapes.Remove(key);
            else shapes[key] = (double)v;
            ApplyEditorNow();
        }

        public void SetEditorToneFloat(string key, float value)
        {
            var tones = EditorData().O("tones");
            if (Mathf.Abs(value) <= 0.001f) tones.Remove(key);
            else tones[key] = (double)value;
            ApplyEditorNow();
        }

        void SetEditorToneInt(string key, int value)
        {
            var tones = EditorData().O("tones");
            if (value < 0) tones.Remove(key);
            else tones[key] = value;
            ApplyEditorNow();
            Refresh();
        }

        VisualElement EditorSlider(string label, float low, float high, float value, Func<float, string> fmt, Action<float> changed)
        {
            var valLbl = Ui.Label(fmt(value), 13, 700, "doux").Size(52);
            valLbl.style.unityTextAlign = TextAnchor.MiddleRight;
            var s = new Slider(low, high) { value = value }.Class("glissiere").Grow();
            s.name = label;
            s.RegisterValueChangedCallback(e =>
            {
                valLbl.text = fmt(e.newValue);
                changed(e.newValue);
            });
            var row = Ui.Row(8, Ui.Label(label, 14, 600).Size(142), s, valLbl);
            row.style.minHeight = 30;
            return row;
        }

        void BoneSlider(string key, bool requireBone = false, params string[] anyBone)
        {
            var spec = EditeurAvatar.Spec(key);
            if (spec == null) return;
            var body = Stage.Avatar.Body;
            if (requireBone && (body == null || !anyBone.Any(b => body.Bones.ContainsKey(b)))) return;
            float cur = EditeurAvatar.BoneValue(EditorData(), key);
            _body.Put(EditorSlider(spec.Value.Label, spec.Value.Low, spec.Value.High, cur, v => EditeurAvatar.FormatBone(spec.Value, v), v => SetEditorBone(key, v)));
        }

        void ToneSlider(string key, string label, float low, float high, bool signed = true)
        {
            float cur = (float)EditorData().O("tones").F(key);
            string Fmt(float v)
            {
                int pct = Mathf.RoundToInt(v * 100f);
                return signed && pct > 0 ? $"+{pct} %" : $"{pct} %";
            }
            _body.Put(EditorSlider(label, low, high, cur, Fmt, v => SetEditorToneFloat(key, v)));
        }

        void ShapeSliders(List<EditeurAvatar.FormeItem> items, EditeurAvatar.Region region, string emptyText = "")
        {
            var list = items.Where(x => x.Region == region).ToList();
            if (list.Count == 0)
            {
                if (emptyText != "") _body.Put(Ui.Para(emptyText, 13));
                return;
            }
            var shapes = EditorData().O("shapes");
            foreach (var item in list)
            {
                float cur = shapes.ContainsKey(item.Key) ? Mathf.Clamp01((float)shapes.F(item.Key)) : 0f;
                var key = item.Key;
                _body.Put(EditorSlider(item.Label, 0f, 1f, cur, v => $"{Mathf.RoundToInt(v * 100f)} %", v => SetEditorShape(key, v)));
            }
        }

        void ResetEditorSection()
        {
            var ed = EditorData();
            var bones = ed.O("bones");
            var shapes = ed.O("shapes");
            var tones = ed.O("tones");
            var discovered = EditeurAvatar.DiscoverShapes(Stage.Avatar.Body);
            void DropRegion(EditeurAvatar.Region r) { foreach (var s in discovered) if (s.Region == r) shapes.Remove(s.Key); }
            if (_edTab == "visage")
            {
                bones.Remove("head");
                bones.Remove("neck");
                DropRegion(EditeurAvatar.Region.Visage);
            }
            else if (_edTab == "yeux")
            {
                foreach (var k in new[] { "eyes", "eye_gap", "eye_y" }) bones.Remove(k);
                foreach (var k in new[] { "eye_hue", "eye_light", "brow_hue" }) tones.Remove(k);
                DropRegion(EditeurAvatar.Region.Yeux);
                DropRegion(EditeurAvatar.Region.Sourcils);
            }
            else if (_edTab == "bouche")
            {
                bones.Remove("jaw");
                foreach (var k in new[] { "lip_hue", "lip_strength" }) tones.Remove(k);
                DropRegion(EditeurAvatar.Region.Nez);
                DropRegion(EditeurAvatar.Region.Bouche);
            }
            else if (_edTab == "corps")
            {
                foreach (var k in new[] { "height", "head", "neck", "shoulders", "chest", "waist", "arms", "legs" }) bones.Remove(k);
            }
            else if (_edTab == "teints")
            {
                foreach (var k in new[] { "skin_hue", "skin_light", "skin_warm", "hair_light" }) tones.Remove(k);
            }
            ApplyEditorNow();
            Say("Section réinitialisée.");
            Refresh();
        }

        public void ResetEditorAll()
        {
            Style["editor"] = EditeurAvatar.EmptyEditor();
            ApplyEditorNow();
            Say("Personnalisation réinitialisée.");
            Refresh();
        }

        void Editor()
        {
            if (VroidHub.Is(Target))
            {
                _body.Put(
                    Ui.Para("Un avatar VRoid Hub se porte tel que son auteur l'a créé : YAM World ne le modifie pas. Les équipements d'accessibilité restent disponibles.", 15, ""),
                    Ui.Flow(8, Ui.Button("Accessibilité", () => ShowSection("Accessibilité"), true), Ui.Button("Choisir un autre avatar", Hud.Me.StudioWindow)));
                return;
            }
            if (Target != "" && _survey?.Locked == true)
            {
                _body.Put(
                    Ui.Para("L'auteur de cet avatar interdit les modifications. Vous pouvez le porter tel quel ou ouvrir l'onglet Matériaux si vous avez son accord.", 15, ""),
                    Ui.Flow(8, Ui.Button("Ouvrir Matériaux", () => ShowSection("Matériaux"), true), Ui.Button("Remplacer l'avatar", Hud.Me.StudioWindow)));
                return;
            }
            var body = Stage.Avatar.Body;
            var model = body?.M;
            var shapes = EditeurAvatar.DiscoverShapes(body);
            string kind = model?.Data.Kind != "" ? model?.Data.Kind : "VRM";
            int boneCount = model?.Bones.Count ?? 0;
            _body.Put(Ui.Segments(EditorTabs, _edTab, ShowEditorTab, 34));
            _body.Put(Ui.Para($"{kind} · {boneCount} os humanoïdes · {shapes.Count} BlendShapes. Les fichiers VRM originaux ne sont jamais modifiés.", 12));
            _body.Put(Ui.Para("Ces réglages sont enregistrés sur cet appareil : les autres joueurs voient votre avatar sans ces retouches.", 12));

            var tones = EditorData().O("tones");
            if (_edTab == "visage")
            {
                Title("Proportions du visage");
                BoneSlider("head", true, "Head");
                BoneSlider("neck", true, "Neck");
                Title("BlendShapes du visage");
                ShapeSliders(shapes, EditeurAvatar.Region.Visage, "Aucun BlendShape général de visage sur ce modèle.");
            }
            else if (_edTab == "yeux")
            {
                Title("Couleur des yeux");
                if (Target == "") _body.Put(Ui.Swatches(Colors("EYE_COLORS"), Look.I("eye_color"), i => Put("eye_color", i)));
                else
                {
                    int eh = tones.ContainsKey("eye_hue") ? tones.I("eye_hue", -1) : -1;
                    _body.Put(Ui.Row(6, Choice("D'origine", eh < 0, () => SetEditorToneInt("eye_hue", -1), 32)));
                    _body.Put(Ui.Swatches(Colors("EYE_COLORS"), eh, i => SetEditorToneInt("eye_hue", i)));
                }
                ToneSlider("eye_light", "Luminosité des yeux", -0.30f, 0.30f);
                if (body != null && body.Bones.ContainsKey("LeftEye") && body.Bones.ContainsKey("RightEye"))
                {
                    Title("Forme et position des yeux");
                    BoneSlider("eyes", true, "LeftEye");
                    BoneSlider("eye_gap", true, "LeftEye");
                    BoneSlider("eye_y", true, "LeftEye");
                }
                Title("Couleur des sourcils");
                int bh = tones.ContainsKey("brow_hue") ? tones.I("brow_hue", -1) : -1;
                _body.Put(Ui.Row(6, Choice("D'origine", bh < 0, () => SetEditorToneInt("brow_hue", -1), 32)));
                _body.Put(Ui.Swatches(Colors("HAIR_COLORS"), bh, i => SetEditorToneInt("brow_hue", i)));
                Title("BlendShapes des yeux");
                ShapeSliders(shapes, EditeurAvatar.Region.Yeux, "Aucun BlendShape d'yeux sur ce modèle.");
                var browCount = shapes.Count(x => x.Region == EditeurAvatar.Region.Sourcils);
                if (browCount > 0)
                {
                    Title("BlendShapes des sourcils");
                    ShapeSliders(shapes, EditeurAvatar.Region.Sourcils);
                }
            }
            else if (_edTab == "bouche")
            {
                Title("Nez");
                ShapeSliders(shapes, EditeurAvatar.Region.Nez, "Ce modèle VRM ne contient pas de BlendShape dédié au nez. Les modèles importés qui en possèdent affichent leurs curseurs ici automatiquement.");
                Title("Teinte des lèvres");
                int lh = tones.ContainsKey("lip_hue") ? tones.I("lip_hue", -1) : -1;
                _body.Put(Ui.Row(6, Choice("Naturel", lh < 0, () => SetEditorToneInt("lip_hue", -1), 32)));
                _body.Put(Ui.Swatches(EditeurAvatar.LipColors, lh, i =>
                {
                    var t = EditorData().O("tones");
                    t["lip_hue"] = i;
                    if (!t.ContainsKey("lip_strength")) t["lip_strength"] = 0.55;
                    ApplyEditorNow();
                    Refresh();
                }, i => EditeurAvatar.LipNames[i]));
                if (lh >= 0) ToneSlider("lip_strength", "Intensité des lèvres", 0f, 1f, false);
                BoneSlider("jaw", true, "Jaw");
                Title("BlendShapes de la bouche");
                ShapeSliders(shapes, EditeurAvatar.Region.Bouche, "Aucun BlendShape de bouche sur ce modèle.");
            }
            else if (_edTab == "corps")
            {
                Title("Taille et proportions");
                BoneSlider("height");
                BoneSlider("head", true, "Head");
                BoneSlider("neck", true, "Neck");
                BoneSlider("shoulders", true, "LeftUpperArm", "RightUpperArm");
                BoneSlider("chest", true, "Chest", "UpperChest", "Spine");
                BoneSlider("waist", true, "Hips", "Spine");
                BoneSlider("arms", true, "LeftLowerArm", "RightLowerArm");
                BoneSlider("legs", true, "LeftLowerLeg", "RightLowerLeg");
            }
            else if (_edTab == "teints")
            {
                Title("Couleur de peau");
                if (Target == "") _body.Put(Ui.Swatches(Colors("SKINS"), Look.I("skin"), i => Put("skin", i)));
                else
                {
                    bool hasSkin = model != null && model.Surfs.Any(s => s.Role == "skin" || (s.Role == "face" && s.Material.ToLowerInvariant().Contains("face")));
                    if (hasSkin)
                    {
                        int sh = tones.ContainsKey("skin_hue") ? tones.I("skin_hue", -1) : -1;
                        _body.Put(Ui.Row(6, Choice("D'origine", sh < 0, () => SetEditorToneInt("skin_hue", -1), 32)));
                        _body.Put(Ui.Swatches(Colors("SKINS"), sh, i => SetEditorToneInt("skin_hue", i)));
                    }
                    else _body.Put(Ui.Para("Peau fusionnée avec le modèle : seule la luminosité/chaleur est réglable sans altérer le reste.", 13));
                }
                ToneSlider("skin_light", "Luminosité de la peau", -0.35f, 0.35f);
                ToneSlider("skin_warm", "Chaleur de la peau", -0.30f, 0.30f);
                Title("Cheveux");
                ToneSlider("hair_light", "Luminosité des cheveux", -0.30f, 0.30f);
                if (Offered("Cheveux")) _body.Put(Ui.Button("Choisir une coiffure", () => ShowSection("Cheveux")));
            }
            _body.Put(Ui.Flow(8,
                Ui.Button("Réinitialiser cette section", ResetEditorSection),
                Ui.Button("Tout réinitialiser", ResetEditorAll)));
        }

        // --- Avatar importé --------------------------------------------------------------------------------------

        void Materials()
        {
            if (VroidHub.Is(Target))
            {
                _body.Put(Ui.Para("Un avatar VRoid Hub se porte tel que son auteur l'a créé : YAM World ne le modifie pas. Le fauteuil, les gestes et les expressions fonctionnent normalement.", 15, ""), Ui.Button("Choisir un autre avatar", Hud.Me.StudioWindow, true));
                return;
            }
            if (_survey.Locked)
            {
                _body.Put(Ui.Para("L'auteur de cet avatar interdit les modifications. Vous pouvez le porter tel quel ou choisir un autre avatar.", 15, ""),
                    Ui.Row(10, Ui.Label("Je suis l'auteur ou j'ai son accord", 15, 600), Ui.Spacer(), new Bascule(Style.B("author"), on =>
                    {
                        Style["author"] = on;
                        _survey = Penderie.Survey(Stage.Avatar.Body.M, Style);
                        Refresh();
                    })), Ui.Button("Remplacer l'avatar", Hud.Me.StudioWindow, true));
                return;
            }
            if (_survey.Merged) _body.Put(Ui.Para("Les vêtements de cet avatar sont fusionnés avec le corps : ils ne peuvent pas être échangés sans déformer le modèle. Couleurs, matières et accessoires restent possibles.", 14, ""), Ui.Button("Remplacer l'avatar", Hud.Me.StudioWindow));
            else _body.Put(Ui.Para("Vêtements séparés trouvés : ils peuvent être échangés dans les autres onglets. Les retouches ne sont visibles que sur cet appareil.", 14));
            Title("Matériaux détectés");
            var flow = Ui.Flow(6);
            var order = new List<string> { "top", "dress", "jacket", "bottom", "shoes", "hair", "accessory", "other", "eye" };
            var count = new Dictionary<string, int>();
            foreach (var s in Stage.Avatar.Body.M.Surfs.Where(s => order.Contains(s.Role) && s.Material != "").GroupBy(s => s.Material).Select(g => g.First()).OrderBy(s => order.IndexOf(s.Role)))
            {
                count[s.Role] = count.TryGetValue(s.Role, out int n) ? n + 1 : 1;
                if (_material == "") _material = s.Material;
                flow.Put(Choice(Penderie.RoleNames[s.Role] + (count[s.Role] > 1 ? " " + count[s.Role] : ""), s.Material == _material, () => { _material = s.Material; Refresh(); }).Hint(s.Material));
            }
            _body.Put(flow);
            if (_material == "")
            {
                _body.Put(Ui.Para("Ce modèle n'a qu'une matière, mêlée à la peau : la teindre changerait aussi le visage. Vous pouvez ajouter des accessoires ou remplacer l'avatar.", 14));
                return;
            }
            var p = Paint.O(_material) ?? new Obj();
            Title("Matière");
            _body.Put(Ui.Segments(Numbered(Catalogue.Data.L("FINISHES")), p.I("finish"), i => Touch("finish", i), 36));
            Title("Couleur");
            _body.Put(Ui.Swatches(Colors("CLOTH_COLORS"), p.I("color", -1), i => Touch("color", i)));
            if (p.ContainsKey("color"))
            {
                Title("Motif");
                _body.Put(Ui.Segments(Numbered(Catalogue.Data.L("MOTIFS")), p.I("motif"), i => Touch("motif", i), 36));
                if (p.I("motif") > 0)
                {
                    Title("Couleur du motif");
                    _body.Put(Ui.Swatches(Colors("CLOTH_COLORS"), p.I("color2"), i => Touch("color2", i)));
                }
            }
            Picture(_material);
            if (Paint.ContainsKey(_material)) _body.Put(Ui.Button("Rendre l'aspect d'origine", () => { Paint.Remove(_material); Show(); }));
        }

        void Touch(string key, int value)
        {
            var p = Paint.O(_material);
            if (p == null) Paint[_material] = p = new Obj();
            p[key] = value;
            if (key == "finish" && value == 0) p.Remove("finish");
            if (p.Count == 0) Paint.Remove(_material);
            Show();
        }

        // --- Tenues enregistrées ------------------------------------------------------------------------------------

        Pile Removable(Pile row, string id, string use, Action action, Action remove)
        {
            void Ask(string v) { _asked = v; Refresh(); }
            if (_asked == id) return row.Put(Ui.Button("Oui, supprimer", () => { _asked = ""; remove(); }), Ui.Button("Garder", () => Ask("")));
            return row.Put(Ui.Button(use, action), Ui.Button("Supprimer", () => Ask(id)));
        }

        void Outfits()
        {
            _body.Put(Ui.Button("Enregistrer la tenue affichée", () =>
            {
                var e = Bibliotheque.AddLook(Look, "Tenue " + (Bibliotheque.Entries().Count(x => x.Look != null) + 1));
                if (e == null) { Say("Enregistrement impossible.", true); return; }
                File.WriteAllBytes(Bibliotheque.ThumbPath(e), Stage.Photo());
                Say(Langue.Brut(e.Name) + " enregistrée.");
                Refresh();
            }, true));
            var saved = Bibliotheque.Entries().Where(e => e.Look != null).ToList();
            if (saved.Count == 0) _body.Put(Ui.Para("Aucune tenue enregistrée pour l'instant.", 15));
            foreach (var e in saved)
                _body.Put(Removable(Ui.Row(8, Ui.Picture(Apercu.Saved(Bibliotheque.ThumbPath(e)), 56, 64), Ui.Label(Langue.Brut(e.Name), 15, 700).Class("une-ligne").Grow()), e.Id, "Essayer", () =>
                {
                    var keepEd = Style.O("editor")?.Copy();
                    Look = e.Look.Copy();
                    Style = Penderie.Empty();
                    if (keepEd != null) Style["editor"] = keepEd;
                    Show();
                }, () => { Bibliotheque.Remove(e); Refresh(); }));
        }

        // --- Importation -----------------------------------------------------------------------------------------------

        public async void ImportFile(string path, bool clothes, bool byAuthor = false)
        {
            if (_busy) return;
            _busy = true;
            Say($"Lecture de {Path.GetFileName(path)}…");
            Refresh();
            Penderie.Ajout res;
            try { res = clothes ? await Penderie.ImportClothes(path, byAuthor) : Penderie.ImportGear(path); }
            catch (Exception e)
            {
                // Quoi qu'il arrive, le studio reste utilisable.
                Debug.LogWarning("Import impossible : " + e);
                res = new Penderie.Ajout { Error = "Ce fichier ne peut pas être importé." };
            }
            _busy = false;
            if (_gone) return;
            if (res.Error != "") { Say(res.Error, true); Refresh(); return; }
            Say($"Ajouté : {string.Join(", ", res.Pieces.Select(p => p.S("name")))}.");
            Wear(Penderie.Piece(res.Pieces[0].S("id")));
        }

        void Wear(Obj p)
        {
            if (p.S("slot") == "gear")
            {
                Style.L("gear").Add(Penderie.CleanGear(new Obj { ["id"] = p.S("id") }));
                _gear = Style.L("gear").Count - 1;
                Show();
            }
            else if (Target != "" && !_survey.Slots.Contains(p.S("slot"))) { Say("Cet avatar n'a pas de vêtement séparé à cet endroit.", true); Refresh(); }
            else
            {
                var said = _status.text;
                Put(p.S("slot"), p.S("id"));
                Say(said);
            }
        }

        void Import()
        {
            _body.Put(Ui.Para("Vêtements portés par un personnage VRM ou GLB à squelette humanoïde, ou accessoires GLB simples. Importez seulement des modèles que vous avez le droit d'utiliser. Tout reste sur cet appareil.", 14),
                Ui.Flow(8, Ui.Button("Importer des vêtements", () => Choix.Ask("Importer des vêtements", Models, f => ImportFile(f, true)), true), Ui.Button("Importer un accessoire", () => Choix.Ask("Importer un accessoire", Models, f => ImportFile(f, false)))));
            var worn = Now;
            var gear = Style.L("gear");
            foreach (var p in Penderie.Pieces())
            {
                bool on = p.S("slot") == "gear" ? gear.Any(g => ((Obj)g).S("id") == p.S("id")) : worn.S(p.S("slot")) == p.S("id");
                _body.Put(Removable(Ui.Row(6, Ui.Label(p.S("name"), 15, 700).Class("une-ligne").Grow()), p.S("id"), on ? "Retirer" : "Porter", () => { if (on) { TakeOff(p); Show(); } else Wear(p); }, () => Delete(p)));
            }
            if (gear.Count == 0 || Target != "" && _survey?.Locked == true) return;
            _gear = Mathf.Clamp(_gear, 0, gear.Count - 1);
            Title("Réglage de l'accessoire");
            if (gear.Count > 1) _body.Put(Ui.Segments(gear.Select((g, i) => (i, Penderie.Piece(((Obj)g).S("id"))?.S("name") ?? "?")), _gear, i => { _gear = i; Refresh(); }, 36));
            var one = (Obj)gear[_gear];
            _body.Put(Ui.Segments(Penderie.Bones.Select(b => (b.Value, b.Key)), one.S("bone"), b => { one["bone"] = b; Show(); }, 36));
            foreach (var (key, name, low, high) in Gear) _body.Put(Ui.Slider(name, low, high, (float)one.F(key), v => { one[key] = (double)v; Stage.Avatar.SetStyle(Style); }));
        }

        void TakeOff(Obj p)
        {
            var slot = p.S("slot");
            if (slot == "gear") { Style.L("gear").RemoveAll(g => ((Obj)g).S("id") == p.S("id")); return; }
            Own.Remove(slot);
            if (Target == "" && Look.I(slot + "_mat") == 0 && Catalogue.Wear.O(Look.S(slot))?.B("own") != true) Look[slot + "_mat"] = 1;
        }

        void Delete(Obj p)
        {
            TakeOff(p);
            Penderie.Remove(p.S("id"));
            // Les autres pièces du même fichier disparaissent aussi.
            Style.L("gear").RemoveAll(g => Penderie.Piece(((Obj)g).S("id")) == null);
            foreach (var k in Own.Keys.ToList()) if (Own.S(k).StartsWith("p:") && Penderie.Piece(Own.S(k)) == null) Own.Remove(k);
            Penderie.SaveStyle(Target, Style);
            Show();
        }

        // --- Validation ---------------------------------------------------------------------------------------------------

        async void Finish()
        {
            if (_creating)
            {
                var bad = FiltreChat.CheckName(_name.value);
                if (bad != "") { Say(Catalogue.Texts.O("errors").S(bad), true); Sons.Play("error"); return; }
                if (!_asked2)
                {
                    ShowSection("Accessibilité");
                    Say("Dernière étape : choisissez pour votre avatar, puis entrez.");
                    return;
                }
                if (!EditeurAvatar.IsDefault(Style.O("editor"))) Penderie.SaveStyle("", Style);
                Done?.Invoke(Look, _name.value);
                return;
            }
            var miss = Missing();
            if (miss.Count > 0 && !_sure)
            {
                _sure = true;
                int total = miss.Sum(id => Catalogue.Price(id));
                _confirm.Words($"Confirmer l'achat : {total} YAMS");
                Say($"{miss.Count} article{(miss.Count > 1 ? "s" : "")} : {string.Join(", ", miss.Select(id => Catalogue.Article(id).S("name")))}. {(Roles.Admin ? "Vos YAMS sont illimités." : $"Il vous restera {Partie.Profile.I("coins") - total} YAMS.")}");
                return;
            }
            _confirm.SetEnabled(false);
            foreach (var id in miss)
                if (!(await Partie.Act("buy", new Obj { ["item"] = id })).B("ok")) { Refresh(); return; }
            if (!Penderie.SaveStyle(Target, Style)) Say("Enregistrement impossible.", true);
            Done?.Invoke(Look, "");
        }
    }
}
