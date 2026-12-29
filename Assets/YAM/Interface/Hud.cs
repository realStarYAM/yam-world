using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Yam
{
    /// Interface permanente : bandeaux, barres, chat, étiquettes. Les fenêtres sont dans HudFenetres.cs.
    public partial class Hud : MonoBehaviour
    {
        public static Hud Me { get; private set; }
        /// Taille de l'écran et place de la souris, en unités d'interface.
        public static Vector2 View { get; private set; } = new Vector2(1280, 720);
        public static Vector2 Pointer { get; private set; }
        /// Écran entier et marges réservées aux encoches (gauche, droite, haut, bas), en unités d'interface. View ne compte que la partie libre.
        public static Vector2 Full { get; private set; } = new Vector2(1280, 720);
        public static Vector4 Marge { get; private set; }
        /// Couche du dessus, pour les infobulles.
        public static VisualElement Top { get; private set; }

        public MondeVue World { get; private set; }
        public Fenetre Window { get; private set; }
        public VisualElement Root { get; private set; }

        PanelSettings _settings;
        readonly VisualElement _names = Layer(), _hud = Layer(), _windows = Layer(), _top = Layer();
        readonly VisualElement _toasts = new VisualElement().Ghost();
        readonly Label _name = Ui.Label("", 16, 700), _coins = Ui.Label("", 16, 700), _iams = Ui.Label("", 16, 700), _place = Ui.Label("", 18, 700, "centre"), _event = Ui.Label("", 13, 500, "doux"), _fps = Ui.Label("", 13, 600);
        readonly VisualElement _face = new VisualElement().Ghost();
        readonly Icone _vip = new Icone("yvip", 26), _endless = new Icone("infini", 24) { name = "YAMS illimités" }, _endless2 = new Icone("infini", 24) { name = "IAMS illimités" };
        readonly Pile _log = Ui.Col(3), _dockGrid = Ui.Flow(6), _editList = Ui.Row(8);
        readonly List<Button> _dockButtons = new List<Button>();
        ScrollView _dockScroll, _editScroll;
        Verre _logPanel, _emotes, _phrases, _editBar, _dock, _chatBar, _camBar;
        VisualElement _title, _wallet, _mid;
        TextField _input;
        Button _send;
        string _portrait = "?";
        float _tick, _frames, _framesT;
        Vector2 _laid;
        Vector4 _edges;

        static VisualElement Layer() => new VisualElement().Stretch().Ghost();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Me = null; Top = null; }

        public void Setup(MondeVue world)
        {
            Me = this;
            World = world;
            Sons.Load(gameObject);
            new GameObject("Aperçus").AddComponent<Apercu>().transform.SetParent(transform, false);
            _settings = Instantiate(Resources.Load<PanelSettings>("Interface/Panneau"));
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = _settings;
            Root = new VisualElement().Stretch().Ghost().Class("yam");
            Polices.Arrived += Redraw;
            Root.Weight(500);
            Root.EnableInClassList("rtl", Langue.Rtl);
            if (Langue.Rtl)
            {
                Root.languageDirection = LanguageDirection.RTL;
                Root.style.unityTextAlign = TextAnchor.UpperRight;
                Root.style.unityTextGenerator = TextGeneratorType.Advanced;
            }
            doc.rootVisualElement.pickingMode = PickingMode.Ignore;
            doc.rootVisualElement.Add(Root);
            foreach (var l in new[] { _names, _hud, _windows, _top }) Root.Add(l);
            Top = _top;
            Flou.Attach(world.Rig.Cam);
            Theme();
            BuildTop();
            BuildDock();
            BuildChat();
            BuildEdit();
            BuildCamera();
            BuildDrive();
            Lay();
            (_dock.name, _chatBar.name, _camBar.name) = ("menu", "chat", "vue");
            _hud.Show(false);
            Partie.Toast += Toast;
            Partie.ProfileChanged += OnProfile;
            Partie.RoomChanged += OnRoom;
            Partie.Event += OnEvent;
            Reglages.Changed += OnPref;
            world.OverUi = Over;
            world.PersonClicked += PersonWindow;
            world.DuoOffered += DuoWindow;
            world.HelpOffered += HelpWindow_;
            world.HelpChanged += HelpBar;
            world.DriveOffered += DriveWindow;
            world.ObjectOpened += Open;
            world.EditPicked += ShowEditItem;
            world.EditDone += FillEdit;
        }

        void Redraw() => Polices.Redraw(Root);

        void OnDestroy()
        {
            Polices.Arrived -= Redraw;
            Partie.Toast -= Toast;
            Partie.ProfileChanged -= OnProfile;
            Partie.RoomChanged -= OnRoom;
            Partie.Event -= OnEvent;
            Reglages.Changed -= OnPref;
            World.OverUi = _ => false;
            World.PersonClicked -= PersonWindow;
            World.DuoOffered -= DuoWindow;
            World.HelpOffered -= HelpWindow_;
            World.HelpChanged -= HelpBar;
            World.DriveOffered -= DriveWindow;
            World.ObjectOpened -= Open;
            World.EditPicked -= ShowEditItem;
            World.EditDone -= FillEdit;
        }

        void OnPref(string key)
        {
            if (key == "theme" || key == "skin" || key == "opaque" || key == "calm" || key == "scale" || key == "teinte" || key == "eclat" || key == "anime") Theme();
            if (key == "photo_plein" && Shooting) BuildPhoto();
            if (key == "model" || key == "mode3d") ShowPortrait();
        }

        void Theme()
        {
            Ui.Opaque = Reglages.B("opaque");
            _skin = Yvip.Skin;
            var look = global::Yam.Theme.GetVip(_skin) ?? global::Yam.Theme.Get(Reglages.S("skin"));
            if (look.Id == "classic" && (Reglages.S("theme") == "sombre" || Reglages.S("theme") == "auto" && Systeme.Dark)) look = global::Yam.Theme.Sombre;
            Ui.T = look;
            global::Yam.Theme.Hue = Reglages.S("teinte") is string h && h != "" ? Catalogue.Col(h) : (Color?)null;
            (global::Yam.Theme.Shine, global::Yam.Theme.Live) = (Mathf.Clamp((float)Reglages.F("eclat"), 0.2f, 1), Reglages.B("anime"));
            Ui.Dark = look.Dark;
            foreach (var t in global::Yam.Theme.Every) Root.EnableInClassList("theme-" + t.Id.Replace('_', '-'), t.Id == look.Id && t.Id != "classic");
            Root.EnableInClassList("sombre", Ui.Dark);
            Root.EnableInClassList("calme", Reglages.Calm);
            Verre.Refresh();
            Root.Query<VisualElement>().ForEach(e => { if (e is Icone || e is Bascule || e is Volant || e is Compteur) e.MarkDirtyRepaint(); });
            Measure();
        }

        string _skin = "";
        bool _member;

        /// Activation, fin du YVIP ou fin d'un aperçu : l'interface change toute seule.
        void VipWatch()
        {
            if (Yvip.On != _member)
            {
                _member = Yvip.On;
                _vip.Show(_member);
                World.Me?.Mark(Roles.Mine, Yvip.Bubble, Yvip.Pet);
                if (!_member && Partie.Profile.O("vip")?.I("until") > 0) Toast(_skin != "" && Yvip.Trying == "" ? "YVIP terminé : votre thème habituel est de retour." : "YVIP terminé. Vos achats restent à vous.");
            }
            if (Yvip.Skin == _skin) return;
            bool tried = Yvip.Ended;
            Yvip.Ended = false;
            Theme();
            if (tried) Toast("Fin de l'aperçu du thème.");
        }

        /// Même échelle que la v0.5 : dessinée pour 1280 x 720, agrandie avec l'écran.
        void Measure()
        {
            float s = Mathf.Max(Mathf.Min(Screen.width / 1280f, Screen.height / 720f), 0.6f) * (float)Reglages.F("scale");
            var e = Appareil.Bords;
            // Au doigt, un bouton garde sa taille réelle. Les barres tiennent toujours côte à côte entre les encoches.
            if (Appareil.Mobile) s = Mathf.Min(Mathf.Max(s, Appareil.Dpi / 160 * 0.95f * (float)Reglages.F("scale")), Mathf.Min((Screen.width - e.l - e.r) / 706, (Screen.height - e.t - e.b) / 360));
            _settings.scale = s;
            Full = new Vector2(Screen.width, Screen.height) / s;
            Marge = new Vector4(e.l, e.r, e.t, e.b) / s;
            View = Full - new Vector2(Marge.x + Marge.y, Marge.z + Marge.w);
            if (Full == _laid && Marge == _edges) return;
            (_laid, _edges) = (Full, Marge);
            foreach (var l in new[] { _hud, _windows, _top })
            {
                (l.style.left, l.style.right) = (Marge.x, Marge.y);
                (l.style.top, l.style.bottom) = (Marge.z, Marge.w);
            }
            if (_dock != null) Lay();
            if (Shooting) (_photo.style.left, _photo.style.right, _photo.style.top, _photo.style.bottom) = (Marge.x, Marge.y, Marge.z, Marge.w);
            Window?.Fit();
        }

        /// Panneaux permanents, pour vérifier qu'ils tiennent à l'écran.
        public List<VisualElement> Bars => new List<VisualElement> { _title, _wallet, _dock, _chatBar, _camBar };

        static Vector2 ToPanel(Vector2 screen) => new Vector2(screen.x, Screen.height - screen.y) * Full.x / Screen.width;
        public bool Over(Vector2 screen) => Root.panel?.Pick(ToPanel(screen)) != null;

        // --- Disposition -----------------------------------------------------------------------------

        T Pin<T>(T e, float left = -1, float right = -1, float top = -1, float bottom = -1) where T : VisualElement
        {
            e.style.position = Position.Absolute;
            if (left >= 0) e.Start(left);
            if (right >= 0) e.End(right);
            if (top >= 0) e.style.top = top;
            if (bottom >= 0) e.style.bottom = bottom;
            _hud.Add(e);
            return e;
        }

        /// La barre latérale tient toujours au-dessus des commandes de vue : d'abord plus serrée,
        /// puis sur deux colonnes, puis avec un défilement discret.
        void Lay()
        {
            const float foot = 62 + 16;
            float room = View.y - foot - 32 - 20;
            foreach (var (cols, tall, gap) in new[] { (1, 56f, 6f), (1, 50f, 3f), (2, 56f, 6f), (2, 50f, 3f) })
            {
                int rows = Mathf.CeilToInt(_dockButtons.Count / (float)cols);
                float need = rows * (tall + gap) - gap;
                foreach (var b in _dockButtons)
                {
                    b.style.height = b.style.minHeight = tall;
                    b.style.marginBottom = gap;
                }
                _dockGrid.style.marginBottom = -gap;
                bool fits = need <= room;
                float wide = cols * 88 - 6;
                _dockGrid.style.width = wide + 10; // un peu de marge : à certaines échelles, l'arrondi des boutons les faisait passer à la ligne
                _dockScroll.style.width = wide + (fits ? 0 : 14);
                _dockScroll.style.height = Mathf.Min(need, room);
                _dockScroll.verticalScrollerVisibility = fits ? ScrollerVisibility.Hidden : ScrollerVisibility.Auto;
                if (fits) { room = need; break; }
            }
            // Centrée dans l'espace libre au-dessus des commandes de vue.
            _dock.style.top = Mathf.Max(16, (View.y - foot - (Mathf.Min(room, _dockScroll.style.height.value.value) + 20)) * 0.5f);
            // Écran étroit : le champ de message laisse la place aux commandes de vue.
            float cam = _camBar.childCount > 0 ? 8 * (Appareil.Mobile ? 47 : 50) + 12 : 0, side = Appareil.Mobile ? 8 : 16;
            foreach (var e in new VisualElement[] { _chatBar, _wallet, _logPanel, _emotes, _phrases, _editBar }) e.Start(side);
            _camBar.End(side);
            _dock.End(side);
            _input.style.width = Mathf.Clamp(View.x - 2 * side - 16 - cam - (3 * (Appareil.Mobile ? 48 : 52) + 18), 90, 240);
            _editScroll.style.width = Mathf.Clamp(View.x - cam - 72, Mathf.Min(380, View.x - cam - 72), 900);
            _event.Show(View.x > (Appareil.Mobile ? 740 : 760));
            LayTitle();
            LayDrive();
        }

        /// Centré sur l'écran, ou dans la place qui reste à droite du porte-monnaie si l'écran est étroit.
        void LayTitle()
        {
            bool tight = View.x < 900 && _wallet.layout.width > 0;
            _mid.Start(tight ? _wallet.layout.width + (Appareil.Mobile ? 8 : 16) + 8 : 0);
            _mid.End(tight ? _dock.layout.width + 16 : 0);
        }

        void ShowBars()
        {
            bool on = World.Driven != null;
            _dock.Show(!on);
            _camBar.Show(!on);
            _logPanel.style.bottom = _emotes.style.bottom = _phrases.style.bottom = 88;
            _carBar.Show(!on && !World.Aboard && !World.Editing && World.Place.City);
            _busBar.Show(World.Aboard);
            Lay();
        }

        // --- Bandeaux ----------------------------------------------------------------------------------

        void BuildTop()
        {
            var wallet = Ui.Button("", WalletWindow).Hint("Porte-monnaie");
            wallet.Add(Ui.Row(6, new Icone("coin", 22), _coins, _endless, new Icone("iams", 22), _iams, _endless2).Ghost());
            wallet.style.minWidth = 92;
            wallet.style.minHeight = Appareil.Mobile ? 46 : 40;
            wallet.style.alignItems = Align.Center;
            wallet.style.justifyContent = Justify.Center;
            _face.Size(46, 46);
            _vip.Show(false);
            _vip.name = "badge YVIP";
            var menu = Ui.IconButton("menu", "YAM Menu", MenuWindow);
            menu.AddToClassList("principal");
            menu.style.width = 46;
            menu.style.minHeight = 46;
            _alarm = Yamin.Badge(0);
            _alarm.name = "dossiers à lire";
            _alarm.style.position = Position.Absolute;
            _alarm.style.top = -4;
            _alarm.End(-4);
            _alarm.Show(false);
            menu.Add(_alarm);
            _wallet = Pin(new Verre(Ui.Row(Appareil.Mobile ? 8 : 12, menu, _face, _name, _vip, wallet), 34, 10), 16, top: 16);
            _wallet.name = "joueur";
            var mid = _mid = Pin(new VisualElement().Ghost(), 0, 0, 16);
            _wallet.RegisterCallback<GeometryChangedEvent>(_ => LayTitle());
            mid.style.alignItems = Align.Center;
            _event.Class("centre");
            mid.Add(_title = new Verre(Ui.Col(0, _place, _event), 28, 12) { name = "lieu" });
            _toasts.style.position = Position.Absolute;
            _toasts.style.left = _toasts.style.right = 0;
            _toasts.style.top = 92;
            _toasts.style.alignItems = Align.Center;
            _top.Add(_toasts);
            _fps.style.position = Position.Absolute;
            _fps.Start(20);
            _fps.style.top = 92;
            _top.Add(_fps);
        }

        /// Portrait du bandeau : visage de l'avatar importé, avatar YAM sinon.
        public void ShowPortrait()
        {
            if (Partie.Profile.O("look") == null) return;
            var path = Reglages.S("model");
            if (path != "" && !Modele.Exists(path)) path = ""; // fichier disparu : visage de l'avatar du jeu, comme dans le monde
            if (VroidHub.Is(path) && World?.Me?.Avatar?.OwnFile != path) path = ""; // pas encore reçu de VRoid Hub
            var key = path != "" ? path : Json.Write(Partie.Profile.O("look"));
            if (key == _portrait) return;
            _portrait = key;
            void Put(VisualElement e) { if (_portrait != key) return; _face.Clear(); _face.Add(e); }
            if (path != "") Apercu.Portrait(path, t => Put(Ui.Picture(t, 46, 46)));
            else Put(Apercu.Person(Partie.Profile.O("look"), 46, 46, 0.82f, 82, true));
        }

        void BuildDock()
        {
            foreach (var (id, hint, what, text) in new[] {
                ("map", "Voyager vers un autre lieu", "map", "Carte"), ("shirt", "Changer de tenue", "wardrobe", "Tenue"),
                ("person", "YAM Avatar Studio : avatars VRM, GLB et glTF", "studio", "Studio"), ("home", "Aller chez moi et aménager", "home", "Maison"),
                ("shop", "Ouvrir YAM Shop", "shop", "Boutique"), ("game", "Mini-jeux", "games", "Jeux"), ("yamin", "YAMIN, le réseau social", "yamin", "YAMIN"), ("star", "Événements", "events", "Agenda"), ("note", "Lecteur musical", "music", "Musique"), ("shield", "Sécurité et réglages", "safety", "Réglages") })
            {
                var b = Ui.Button("", () => Open(what)).Class("icone", "icone-texte");
                b.Add(new Icone(id));
                b.Add(Ui.Label(text, 12, 600, "centre"));
                b.Hint(hint, Aide.Cote.Gauche);
                if (what == "yamin")
                {
                    _news = Yamin.Badge(0);
                    _news.style.position = Position.Absolute;
                    _news.style.top = 3;
                    _news.End(14);
                    _news.Show(false);
                    b.Add(_news);
                }
                _dockButtons.Add(b);
                _dockGrid.Put(b);
            }
            _dockScroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, mouseWheelScrollSize = 60 }.Class("defile");
            _dockScroll.Add(_dockGrid);
            _dock = Pin(new Verre(_dockScroll, 30, 10), right: 16);
        }

        Button _quick;

        void BuildChat()
        {
            _input = Ui.Field("Écrire un message", FiltreChat.MaxLength, SendChat).Size(240);
            _send = Ui.IconButton("send", "Envoyer", SendChat, "", 20);
            _chatBar = Pin(new Verre(Ui.Row(Appareil.Mobile ? 4 : 8, _quick = Ui.IconButton("chat", "Phrases rapides", () => Toggle("phrases")), _input, _send,
                Ui.IconButton("smile", "Expressions", () => Toggle("emotes"))), 30, 9), 16, bottom: 16);
            _log.Size(300);
            _log.Class("tchat");
            // Le tchat laisse passer les gestes vers le monde ; seuls ses boutons les gardent.
            _logPanel = Pin(new Verre(_log.Ghost(), 22, 14, 0.42f).Ghost(), 16, bottom: 88);
            _logPanel.Show(false);
            // Gestes et danses, chacun sur sa page.
            Pile Page(bool dances)
            {
                var grid = Ui.Flow(4).Size(4 * 86 + 2);
                foreach (var e in Catalogue.Emotes)
                {
                    var id = e.Key;
                    if (id.StartsWith("dance") != dances) continue;
                    var b = Ui.IconButton(id, (string)e.Value, () => { Toggle(""); _ = Partie.Act("emote", new Obj { ["id"] = id }); }, (string)e.Value, 28);
                    b.style.width = b.style.minWidth = 82;
                    if (Catalogue.Moves.ContainsKey(id)) _sold[id] = b;
                    grid.Put(b);
                }
                return grid;
            }
            Pile moves = Page(false), steps = Page(true);
            steps.Show(false);
            _emotes = Pin(new Verre(Ui.Col(8, Ui.Segments(new[] { (false, "Gestes"), (true, "Danses") }, false, on => { moves.Show(!on); steps.Show(on); }), moves, steps), 26, 14, 0.66f), 16, bottom: 88);
            var list = Ui.Col(6);
            for (int i = 0; i < Catalogue.Quick.Count; i++)
            {
                int k = i;
                var b = Ui.Button(Catalogue.Quick[i], () => { Toggle(""); _ = Partie.Act("quick", new Obj { ["index"] = k }); });
                b.style.unityTextAlign = Ui.Aligned;
                b.style.minHeight = 38;
                list.Put(b);
            }
            _phrases = Pin(new Verre(Ui.Scroll(list, 280).Size(300), 26, 14, 0.66f), 16, bottom: 88);
            _emotes.Show(false);
            _phrases.Show(false);
        }

        /// Commandes de vue : tout se fait aussi à la souris seule, sans molette.
        void BuildCamera()
        {
            Button run = null;
            run = Ui.IconButton("run", "Toujours courir", () => Reglages.Put("run", !Reglages.B("run")));
            run.Pressed(Reglages.B("run"));
            Reglages.Changed += k => { if (k == "run") run.Pressed(Reglages.B("run")); };
            _camBar = Pin(new Verre(Ui.Row(Appareil.Mobile ? 3 : 6,
                Ui.IconButton("turn_left", "Tourner la vue à gauche", () => World.Rig.Rotate(-45)), Ui.IconButton("turn_right", "Tourner la vue à droite", () => World.Rig.Rotate(45)),
                Ui.IconButton("plus", "Zoomer", () => World.Rig.Zoom(1.25f)), Ui.IconButton("minus", "Dézoomer", () => World.Rig.Zoom(0.8f)),
                Ui.IconButton("center", "Recentrer la vue", () => World.Rig.Recenter()),
                Ui.IconButton("camera", "Changer de caméra", () =>
                {
                    bool third = Reglages.S("camera") != "third";
                    Reglages.Put("camera", third ? "third" : "iso");
                    Toast(third ? "Vue à la troisième personne" : "Vue isométrique");
                }), Ui.IconButton("photo", "YAM Camera : prendre une photo", CameraMode), run), 30, 9), right: 16, bottom: 16);
        }

        float _risen;

        /// Le clavier du téléphone ou de la tablette recouvre le bas de l'écran : le champ actif et ce qui l'entoure remontent au-dessus.
        void Rise()
        {
            if (!Appareil.Mobile) return;
            var field = Root.focusController?.focusedElement as VisualElement;
            var input = field as TextField ?? field?.GetFirstAncestorOfType<TextField>();
            float keys = input != null ? Appareil.Clavier : 0, up = 0;
            if (keys > 0) up = Mathf.Max(0, input.worldBound.yMax + _risen + 10 - (Full.y - keys * Full.y / Screen.height));
            if (Mathf.Abs(up - _risen) < 1) return;
            _risen = up;
            foreach (var l in new[] { _hud, _windows })
                l.style.translate = new Translate(0, input != null && l.Contains(input) ? -up : 0);
        }

        void Toggle(string which)
        {
            _emotes.Show(which == "emotes" && !_emotes.Shown());
            _phrases.Show(which == "phrases" && !Partie.Quiet && !_phrases.Shown());
            _logPanel.Show(_log.childCount > 0 && !_emotes.Shown() && !_phrases.Shown() && !World.Editing);
        }

        async void SendChat()
        {
            var text = _input.value.Trim();
            if (text == "") return;
            if ((await Partie.Act("chat", new Obj { ["text"] = text })).B("ok")) _input.value = "";
        }

        // --- Vie de l'interface ------------------------------------------------------------------------

        bool Typing => Root.focusController?.focusedElement is VisualElement f && (f is TextField || f.GetFirstAncestorOfType<TextField>() != null);

        void Update()
        {
            Measure();
            Rise();
            StepDrive();
            if (Appareil.Pointeur is Vector2 at)
            {
                Pointer = ToPanel(at);
                // Cliquer dans le monde quitte le champ de texte.
                if ((Mouse.current?.leftButton.wasPressedThisFrame == true || Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true) && Typing && !Over(at)) (Root.focusController.focusedElement as VisualElement)?.Blur();
            }
            var k = Keyboard.current;
            if (k != null && !Intro.Active)
            {
                if (k.escapeKey.wasPressedThisFrame)
                {
                    if (Window != null) { if (Window.CanClose) CloseWindow(); }
                    else
                    {
                        Toggle("");
                        EndCamera();
                        if (World.Editing) StopEdit();
                    }
                }
                else if ((k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) && Window == null && _hud.Shown() && _input.enabledSelf && !Typing) _input.Focus();
                else if (k.rKey.wasPressedThisFrame && World.Editing && !Typing) World.RotateGhost();
            }
            VipWatch();
            _fps.Show(Reglages.B("show_fps"));
            _frames++;
            if ((_framesT += Time.unscaledDeltaTime) >= 0.5f)
            {
                _fps.Words($"{_frames / _framesT:0} images/s");
                _frames = _framesT = 0;
            }
            if ((_tick -= Time.unscaledDeltaTime) > 0 || Partie.WorldEvent.Count == 0) return;
            _tick = 1;
            _event.Words($"{Partie.WorldEvent.S("name")}, encore {Left(Partie.WorldEvent.F("ends_at"))}");
        }

        void LateUpdate()
        {
            Labels();
            Verre.Follow();
        }

        static string Left(double endsAt)
        {
            int m = (int)Math.Ceiling(Math.Max(0, endsAt - Partie.Now) / 60);
            return m >= 60 ? $"{m / 60} h {m % 60:00}" : $"{m} min";
        }

        readonly Dictionary<string, Button> _sold = new Dictionary<string, Button>(); // gestes de YAM Shop, montrés une fois obtenus

        /// Interface refaite en pleine partie : elle reprend l'état du moment.
        public void Resume() { OnProfile(); OnRoom(); ShowPortrait(); }

        void OnProfile()
        {
            var p = Partie.Profile;
            foreach (var m in _sold) m.Value.Show(p.L("moves")?.Contains(m.Key) == true);
            World.Me?.Mark(Roles.Mine, Yvip.Bubble, Yvip.Pet);
            _vip.Kind = Roles.Admin ? "admin" : "yvip";
            _vip.name = Roles.Admin ? "badge ADMIN" : "badge YVIP";
            _vip.Show(Yvip.On);
            _name.Words(Langue.Brut(p.S("name")));
            _coins.Words(Roles.Sum(""));
            _iams.Words(Roles.Sum("iams"));
            foreach (var l in new[] { _coins, _iams }) l.Show(!Roles.Admin);
            foreach (var i in new[] { _endless, _endless2 }) i.Show(Roles.Admin);
            bool guided = p.B("guided"), quiet = Partie.Quiet;
            _input.SetEnabled(!guided && !quiet);
            _input.textEdition.placeholder = Langue.T(quiet ? "Tchat dès 16 ans" : guided ? "Chat guidé actif" : "Écrire un message");
            _send.SetEnabled(!guided && !quiet);
            _quick.Show(!quiet);
            if (quiet) _phrases.Show(false);
            _hud.Show(p.S("name") != "" && !Shooting);
            _names.Show(p.S("name") != "" && !Shooting);
            ShowPortrait();
        }

        void OnRoom()
        {
            var id = Partie.Room.S("id");
            _place.Words(RoomTitle);
            Been(id);
            _ = Yamin.Count();
            _ = CountFiles();
            _editBar.Show(false);
            _chatBar.Show(true);
            ShowBars();
            _log.Clear();
            _logPanel.Show(false);
            if (_goOn && Partie.AtHome) StartEdit();
            _goOn = false;
        }

        /// Une ligne du tchat. Celle d'une autre personne porte le bouton Signaler.
        VisualElement ChatLine(Obj d, string said, float size = 14)
        {
            var line = Roles.Say(d.S("role"), d.S("name"), said, size).Ghost();
            var (id, who, n) = (d.S("id"), d.S("name"), d.I("n"));
            if (id == Partie.Me || n == 0) return line;
            var flag = Ui.IconButton("shield", "Signaler ce message", () => ReportWindow(id, Langue.Brut(who), n, said), "", 15);
            flag.name = "Signaler le message de " + who;
            flag.style.width = flag.style.minWidth = flag.style.height = flag.style.minHeight = Appareil.Mobile ? 36 : 28;
            flag.style.paddingLeft = flag.style.paddingRight = flag.style.paddingTop = flag.style.paddingBottom = 0;
            var row = Ui.Row(4, line.Grow(), flag).Ghost();
            row.style.alignItems = Align.FlexStart;
            return row;
        }

        void OnEvent(string ev, Obj d)
        {
            if (d.S("id") == Partie.Me && (ev == "state" || ev == "car" || ev == "car_gone")) ShowBars();
            if (ev == "notice") AlteredWindow();
            if (ev == "yamin") OnYamin(d);
            if (ev == "missions") OnMissions(d);
            OnAdmin(ev, d);
            if (ev != "chat") return;
            var said = World.People.TryGetValue(d.S("id"), out var from) && from.Bot ? d.S("text") : Langue.Dit(d.S("text"));
            Bubble(d.S("id"), said);
            _log.Put(ChatLine(d, said));
            _said.Add((DateTime.Now, d, said));
            if (_said.Count > 100) _said.RemoveAt(0);
            while (_log.childCount > (Fenetre.Low ? 3 : 6)) _log.RemoveAt(0);
            _logPanel.Show(!_emotes.Shown() && !_phrases.Shown() && !World.Editing);
        }

        public void Toast(string text, string kind = "info")
        {
            var row = Ui.Row(8, kind == "coin" || kind == "iams" ? new Icone(kind, 22) : kind == "error" ? new Icone("shield", 20, "mal") : null, Ui.Label(text, 16, 600).OneLine());
            var g = new Verre(row, 22, 12, 0.8f).Ghost();
            row.Ghost();
            g.style.marginBottom = 4;
            if (kind == "error") Sons.Play("error");
            else if (kind == "coin" || kind == "iams") Sons.Play("coin");
            _toasts.Add(g);
            while (_toasts.childCount > 3) _toasts.RemoveAt(0);
            float born = Time.unscaledTime;
            g.schedule.Execute(() =>
            {
                float t = Time.unscaledTime - born;
                if (t < 2.6f) return;
                if (t > 2.9f || Reglages.Calm) g.RemoveFromHierarchy();
                else g.style.opacity = 1 - (t - 2.6f) / 0.3f;
            }).Every(30);
        }

        // --- Noms et paroles au-dessus des personnes ------------------------------------------------------

        class Etiquette { public Label Tag, Bubble; public Icone Vip; public float Left; public bool Behind; }
        readonly Dictionary<string, Etiquette> _tags = new Dictionary<string, Etiquette>();

        void Bubble(string pid, string text)
        {
            if (!_tags.TryGetValue(pid, out var e)) return;
            e.Bubble?.RemoveFromHierarchy();
            e.Bubble = Ui.Label(text, 15).Class("parole");
            if (World.People.TryGetValue(pid, out var who) && who.Vip) Yvip.Paint(e.Bubble, who.Role == "admin" ? Roles.AdminBubble : Modules.Vip("bubbles", who.Bubble) ?? Modules.Vip("bubbles", "or"));
            _names.Add(e.Bubble);
            e.Left = 3.5f + text.Length * 0.05f;
        }

        readonly List<(Personne who, Rect box, float far)> _bodies = new List<(Personne, Rect, float)>();

        /// Place de chaque corps à l'écran, pour savoir qui en cache un autre. Les passagers et conducteurs sont à part.
        void Bodies(Camera cam)
        {
            _bodies.Clear();
            foreach (var p in World.People.Values)
            {
                if (p.State == "drive" || p.State == "bus") continue;
                var foot = p.transform.position;
                foot.y = 0;
                var side = cam.transform.right * (p.Avatar.Rolling ? 0.32f : 0.22f);
                var mid = foot + Vector3.up * p.Tall * 0.5f;
                Vector3 low = cam.WorldToScreenPoint(foot), high = cam.WorldToScreenPoint(foot + Vector3.up * p.Tall), a = cam.WorldToScreenPoint(mid - side), b = cam.WorldToScreenPoint(mid + side);
                if (low.z <= 0 || high.z <= 0 || a.z <= 0) continue;
                _bodies.Add((p, Rect.MinMaxRect(a.x, Mathf.Min(low.y, high.y), b.x, Mathf.Max(low.y, high.y)), low.z)); // distance aux pieds : la même debout ou assis
            }
        }

        /// Vrai si une personne plus proche cache au moins la moitié de celle-ci, ou ses pieds et le bas du corps. Le seuil baisse une fois le nom masqué, pour qu'il ne clignote pas.
        bool Behind(Personne p, bool already)
        {
            int i = _bodies.FindIndex(b => b.who == p);
            if (i < 0) return false;
            var me = _bodies[i];
            foreach (var o in _bodies)
            {
                if (o.who == p || o.far > me.far - 0.15f) continue;
                float w = Mathf.Min(me.box.xMax, o.box.xMax) - Mathf.Max(me.box.xMin, o.box.xMin), h = Mathf.Min(me.box.yMax, o.box.yMax) - Mathf.Max(me.box.yMin, o.box.yMin);
                if (w <= 0 || h <= 0) continue;
                // Derrière un fauteuil roulant, le haut du corps dépasse mais les pieds sont cachés : le nom tomberait sur la personne de devant.
                bool feet = o.box.yMin <= me.box.yMin && w >= me.box.width * 0.5f;
                if (w * h >= me.box.width * me.box.height * ((feet ? 0.3f : 0.5f) - (already ? 0.1f : 0))) return true;
            }
            return false;
        }

        /// Pour l'essai : le nom de cette personne est-il affiché ?
        public bool Named(string pid) => _tags.TryGetValue(pid, out var e) && e.Tag.resolvedStyle.display != DisplayStyle.None;

        readonly List<string> _goneTags = new List<string>();

        void Labels()
        {
            _goneTags.Clear();
            foreach (var id in _tags.Keys) if (!World.People.ContainsKey(id)) _goneTags.Add(id);
            foreach (var id in _goneTags)
            {
                _tags[id].Tag.RemoveFromHierarchy();
                _tags[id].Vip.RemoveFromHierarchy();
                _tags[id].Bubble?.RemoveFromHierarchy();
                _tags.Remove(id);
            }
            var cam = World.Rig.Cam;
            Bodies(cam);
            foreach (var p in World.People.Values)
            {
                if (!_tags.TryGetValue(p.Pid, out var e))
                {
                    _tags[p.Pid] = e = new Etiquette { Tag = Ui.Label(Langue.Brut(p.Name), 14, 600).Class("nom", p.IsMe ? "nom-moi" : "") };
                    _names.Insert(0, e.Tag);
                    _names.Insert(1, e.Vip = new Icone("yvip", 20)); // à côté du nom : dedans, il lui ferait perdre son fond
                    e.Vip.style.position = Position.Absolute;
                }
                e.Vip.Kind = p.Role == "admin" ? "admin" : "yvip";
                bool ride = p.State == "drive" || p.State == "bus";
                var foot = p.transform.position;
                foot.y = 0;
                bool hidden = p.State == "drive" && p.IsMe || cam.WorldToScreenPoint(foot + Vector3.up).z <= 0;
                void Put(Label l, Vector3 at, float dy)
                {
                    l.Show(!hidden);
                    if (hidden || float.IsNaN(l.layout.width)) return;
                    var q = ToPanel(cam.WorldToScreenPoint(at));
                    l.style.left = Mathf.Round(q.x - l.layout.width * 0.5f);
                    l.style.top = Mathf.Round(q.y + (dy < 0 ? -l.layout.height : dy));
                }
                Put(e.Tag, foot, 6);
                // Le nom d'une personne cachée derrière une autre passerait devant celle-ci. Le sien et les paroles restent toujours affichés.
                e.Behind = !p.IsMe && Behind(p, e.Behind);
                if (e.Behind) e.Tag.Show(false);
                e.Vip.Show(p.Vip && e.Tag.Shown());
                (e.Vip.style.left, e.Vip.style.top) = (e.Tag.style.left.value.value - 23, e.Tag.style.top.value.value + 1);
                var over = foot + Vector3.up * (ride ? 1.8f : Mathf.Max(p.Tall, 1) + 0.14f);
                if (e.Bubble == null) continue;
                e.Left -= Time.deltaTime;
                e.Bubble.style.opacity = Mathf.Clamp01(e.Left * 2);
                Put(e.Bubble, over, -1);
                if (e.Left > 0) continue;
                e.Bubble.RemoveFromHierarchy();
                e.Bubble = null;
            }
        }
    }

    /// Thème clair ou sombre de l'appareil.
    static class Systeme
    {
        static bool? _dark;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int RegGetValueW(IntPtr key, string sub, string name, uint flags, IntPtr type, out int data, ref int size);
#endif

        public static bool Dark
        {
            get
            {
                if (_dark != null) return _dark.Value;
                try
                {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                    {
                        int size = 4;
                        _dark = RegGetValueW((IntPtr)unchecked((int)0x80000001), @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0x10, IntPtr.Zero, out int light, ref size) == 0 && light == 0;
                    }
#elif UNITY_STANDALONE
                    {
                        bool mac = Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;
                        var i = mac ? new System.Diagnostics.ProcessStartInfo("defaults", "read -g AppleInterfaceStyle") : new System.Diagnostics.ProcessStartInfo("gsettings", "get org.gnome.desktop.interface color-scheme");
                        i.RedirectStandardOutput = i.RedirectStandardError = true;
                        i.UseShellExecute = false;
                        using var p = System.Diagnostics.Process.Start(i);
                        _dark = p.StandardOutput.ReadToEnd().ToLowerInvariant().Contains("dark");
                    }
#else
                    _dark = Appareil.Sombre;
#endif
                }
                catch (Exception) { _dark = false; }
                return _dark.Value;
            }
        }
    }
}
