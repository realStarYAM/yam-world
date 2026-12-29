using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Yam
{
    /// Rangée ou colonne dont les éléments sont régulièrement espacés.
    public class Pile : VisualElement
    {
        readonly float _gap;
        readonly bool _row, _wrap, _back;

        public Pile(bool row, float gap, bool wrap = false)
        {
            (_row, _gap, _wrap) = (row, gap, wrap);
            _back = row && Langue.Rtl && !Ui.Straight;
            style.flexDirection = !row ? FlexDirection.Column : _back ? FlexDirection.RowReverse : FlexDirection.Row;
            if (row) style.alignItems = wrap ? Align.FlexStart : Align.Center;
            if (!wrap) return;
            style.flexWrap = Wrap.Wrap;
            if (_back) style.marginLeft = -gap; else style.marginRight = -gap;
            style.marginBottom = -gap;
        }

        public Pile Put(params VisualElement[] items)
        {
            foreach (var i in items)
            {
                if (i == null) continue;
                if (_wrap)
                {
                    if (_back) i.style.marginLeft = _gap; else i.style.marginRight = _gap;
                    i.style.marginBottom = _gap;
                }
                else if (childCount > 0 && _back) i.style.marginRight = _gap;
                else if (childCount > 0 && _row) i.style.marginLeft = _gap;
                else if (childCount > 0) i.style.marginTop = _gap;
                Add(i);
            }
            return this;
        }
    }

    /// Thème et petits constructeurs d'interface.
    public static class Ui
    {
        public static readonly Color DarkInk = Catalogue.Col("2b1633"), Orange = Catalogue.Col("ff9a5c"), Cream = Catalogue.Col("fffaf0");
        static FontAsset _font;
        static bool _fontRead;
        public static bool Dark, Opaque;
        /// Thème affiché.
        public static Theme T = Theme.Clair;
        /// Voile derrière une fenêtre.
        public static Color Veil(float a) => new Color(T.Shadow.r, T.Shadow.g, T.Shadow.b, a);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => (_font, _fontRead) = (null, false);

        /// Police livrée avec le jeu (Projet.Police). Ne pas revenir à une police du système : tout le texte manquait dans 1 ouverture sur 10.
        public static FontAsset Font()
        {
            if (_fontRead) return _font;
            _fontRead = true;
            var f = Resources.Load<FontAsset>("Interface/Police");
            if (f == null) return null;
            _font = f;
            // Les caractères courants sont dessinés d'avance, pour ne rien calculer pendant le jeu.
            var all = new System.Text.StringBuilder("ŒœŸ€…–—‘’“”•→←×");
            for (char c = ' '; c < 256; c++) if (!char.IsControl(c)) all.Append(c);
            f.TryAddCharacters(all.ToString());
            return f;
        }

        public static T Weight<T>(this T e, int weight) where T : VisualElement
        {
            if (Font() is FontAsset f) e.style.unityFontDefinition = FontDefinition.FromSDFFont(f);
            e.style.unityFontStyleAndWeight = weight >= 600 ? FontStyle.Bold : FontStyle.Normal;
            return e;
        }

        /// Une transparence sombre, corrigée pour le mélange linéaire d'Unity.
        public static float DarkAlpha(float a) => 1 - Mathf.Pow(1 - a, 2.2f);

        /// Opacité du verre.
        public static float GlassAlpha(float strength) => Opaque ? 0.97f : Mathf.Min((Dark ? Mathf.Min(strength + 0.16f, 0.9f) : strength * 0.82f) * T.Alpha, 0.97f);

        public static T Class<T>(this T e, params string[] names) where T : VisualElement
        {
            foreach (var n in names) if (n != "") e.AddToClassList(n);
            return e;
        }

        public static T Size<T>(this T e, float w, float h = 0) where T : VisualElement
        {
            if (w > 0) e.style.width = w;
            if (h > 0) e.style.height = h;
            return e;
        }

        public static T Grow<T>(this T e) where T : VisualElement
        {
            e.style.flexGrow = 1;
            e.style.flexShrink = 1;
            e.style.flexBasis = 0;
            return e;
        }

        public static T Ghost<T>(this T e) where T : VisualElement { e.pickingMode = PickingMode.Ignore; return e; }
        public static void Show(this VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        public static bool Shown(this VisualElement e) => e.style.display != DisplayStyle.None;

        public static T Stretch<T>(this T e, float inset = 0) where T : VisualElement
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.right = e.style.top = e.style.bottom = inset;
            return e;
        }

        public static Label Label(string text, float size = 16, int weight = 500, string tone = "")
        {
            var l = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
            l.Words(text);
            l.style.fontSize = size;
            return l.Weight(weight).Class(tone);
        }

        /// Écrit un texte de l'interface dans la langue choisie. Un texte arabe demande le moteur de texte avancé : lettres liées, droite à gauche.
        public static T Words<T>(this T e, string text) where T : UnityEngine.UIElements.TextElement
        {
            var t = Langue.T(text);
            if (e.text == t) return e;
            e.text = t;
            // En arabe, un texte court mesuré au plus juste passait parfois à la ligne.
            if (Langue.Rtl) e.style.whiteSpace = t.Length < 26 ? WhiteSpace.NoWrap : StyleKeyword.Null;
            Polices.Need(t);
            if (!Langue.Rtl && Polices.Arab(t)) e.style.unityTextGenerator = TextGeneratorType.Advanced;
            return e;
        }

        /// Titre ou message sur une ligne. En arabe, la largeur mesurée est un peu courte et le dernier mot passait à la ligne.
        public static Label OneLine(this Label l)
        {
            if (Langue.Rtl && l.text.Length < 60) l.style.whiteSpace = WhiteSpace.NoWrap;
            return l;
        }

        /// Plateaux de jeu et commandes dont la gauche et la droite ont un sens : jamais retournés.
        public static bool Straight;
        /// Côté où commence la lecture : la gauche, ou la droite en arabe.
        public static void Start(this VisualElement e, float v) { if (Langue.Rtl) e.style.right = v; else e.style.left = v; }
        public static void End(this VisualElement e, float v) { if (Langue.Rtl) e.style.left = v; else e.style.right = v; }
        public static TextAnchor Aligned => Langue.Rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        public static FlexDirection Across => Langue.Rtl ? FlexDirection.RowReverse : FlexDirection.Row;

        public static Label Para(string text, float size = 15, string tone = "doux") => Label(Appareil.Mobile ? Finger(text) : text, size, 500, tone);

        /// Mêmes consignes, dites pour un écran tactile.
        static string Finger(string text) => text.Replace("Cliquez au sol", "Touchez le sol").Replace("Cliquez sur un", "Touchez un").Replace("Cliquez sur quelqu'un", "Touchez quelqu'un").Replace("Cliquez dans", "Touchez dans").Replace("cliquez sur la", "touchez la").Replace("double-clic", "double appui").Replace("Un clic", "Un appui").Replace("un clic", "un appui");

        public static Button Button(string text, Action action, bool primary = false)
        {
            var b = new Button { enableRichText = false };
            b.Words(text);
            b.ClearClassList();
            b.Class("bouton", primary ? "principal" : "").Weight(600);
            b.clicked += () => Sons.Play("tap");
            if (action != null) b.clicked += action;
            return b;
        }

        /// Bouton carré avec pictogramme et, si besoin, un libellé dessous.
        public static Button IconButton(string id, string hint, Action action, string caption = "", float px = 24)
        {
            var b = Button("", action).Class("icone", caption != "" ? "icone-texte" : "");
            b.Add(new Icone(id, px));
            if (caption != "") b.Add(Label(caption, 12, 600, "centre"));
            return b.Hint(hint);
        }

        /// Aide au survol, lue aussi par les tests et les outils d'accessibilité.
        public static T Hint<T>(this T e, string text, Aide.Cote side = Aide.Cote.Dessus) where T : VisualElement
        {
            e.name = Langue.Strip(text);
            Aide.Attach(e, text, side);
            return e;
        }

        public static Button Pressed(this Button b, bool on) { b.EnableInClassList("choisi", on); return b; }

        /// Choix exclusif : une rangée de boutons dont un seul est actif.
        public static Pile Segments<T>(IEnumerable<(T value, string text)> options, T current, Action<T> changed, float height = 0, Func<T, bool> allowed = null, float width = 0)
        {
            var h = Flow(6);
            foreach (var (value, text) in options)
            {
                Button b = null;
                b = Button(text, () =>
                {
                    foreach (var c in h.Children()) ((Button)c).Pressed(c == b);
                    changed(value);
                }).Pressed(Equals(value, current));
                if (height > 0) b.style.minHeight = height;
                if (width > 0) b.style.minWidth = width;
                b.SetEnabled(allowed == null || allowed(value));
                h.Put(b);
            }
            return h;
        }

        public static Pile Row(float gap, params VisualElement[] items) => new Pile(true, gap).Put(items);
        public static Pile Col(float gap, params VisualElement[] items) => new Pile(false, gap).Put(items);
        public static Pile Flow(float gap, params VisualElement[] items) => new Pile(true, gap, true).Put(items);
        public static VisualElement Spacer() => new VisualElement().Grow().Ghost();

        /// Zone qui défile. Sur un petit écran ou avec une grande interface, elle se raccourcit.
        public static ScrollView Scroll(VisualElement content, float height)
        {
            var s = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, mouseWheelScrollSize = 90 };
            s.Class("defile");
            s.style.height = Mathf.Min(height, Mathf.Max(Fenetre.Low ? 100 : 150, Hud.View.y - (Fenetre.Low ? 274 : 330)));
            s.style.flexShrink = 0;
            s.Add(content);
            return s;
        }

        /// Un montant avec ses milliers séparés : 2 500.
        public static string Count(int n) => n.ToString("N0", new System.Globalization.NumberFormatInfo { NumberGroupSeparator = "\u00a0" });

        public static Pile Price(int amount, string cur = "")
        {
            var h = Row(4, new Icone(cur == "iams" ? "iams" : "coin", 18), Label(Count(amount), 15, 700));
            h.style.justifyContent = Justify.Center;
            return h.Ghost();
        }

        /// Pastilles de couleur.
        public static Pile Swatches(IEnumerable<Color> colors, int current, Action<int> pick, Func<int, string> name = null)
        {
            var flow = Flow(8);
            int i = 0;
            foreach (var c in colors)
            {
                int k = i++;
                var b = Button("", () => pick(k)).Class("pastille", k == current ? "pastille-choisie" : "");
                b.style.backgroundColor = c;
                b.name = name?.Invoke(k) ?? "Couleur " + (k + 1);
                if (name != null) b.Hint(name(k));
                flow.Put(b);
            }
            return flow;
        }

        public static Pile Slider(string text, float low, float high, float value, Action<float> changed)
        {
            var s = new Slider(low, high) { value = value }.Class("glissiere").Size(Mathf.Min(300, Hud.View.x - 220));
            s.name = text;
            s.RegisterValueChangedCallback(e => changed(e.newValue));
            return Row(10, Label(text, 14, 600).Size(130), s);
        }

        public static TextField Field(string hint, int max, Action submit)
        {
            var f = new TextField { maxLength = max }.Class("champ").Weight(500);
            f.textEdition.placeholder = Langue.T(hint);
            f.RegisterValueChangedCallback(e =>
            {
                Polices.Need(e.newValue);
                if (!Langue.Rtl && Polices.Arab(e.newValue)) f.style.unityTextGenerator = TextGeneratorType.Advanced;
            });
            f.textEdition.hidePlaceholderOnFocus = false;
            // Clavier du système, avec sa barre de saisie : suggestions, emojis, copier-coller et langues restent ceux de l'appareil.
            f.textEdition.keyboardType = TouchScreenKeyboardType.Default;
            f.textEdition.hideMobileInput = false;
            f.textEdition.autoCorrection = true;
            f.name = hint;
            if (Application.isMobilePlatform && submit != null)
            {
                // La touche de validation du clavier vaut Entrée. Toucher ailleurs ferme le clavier sans rien envoyer.
                TouchScreenKeyboard keys = null;
                f.schedule.Execute(() =>
                {
                    keys = f.touchScreenKeyboard ?? keys;
                    if (keys == null || keys.status == TouchScreenKeyboard.Status.Visible) return;
                    bool done = keys.status == TouchScreenKeyboard.Status.Done && UnityEngine.InputSystem.Touchscreen.current?.press.isPressed != true;
                    keys = null;
                    if (done) submit();
                }).Every(50);
            }
            f.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { submit?.Invoke(); e.StopPropagation(); } }, TrickleDown.TrickleDown);
            return f;
        }

        public static VisualElement Picture(Texture tex, float w, float h)
        {
            var e = new VisualElement().Size(w, h).Ghost();
            if (tex is RenderTexture r) e.style.backgroundImage = Background.FromRenderTexture(r);
            else if (tex is Texture2D t) e.style.backgroundImage = t;
            e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            e.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            e.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            e.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            e.style.alignSelf = Align.Center;
            e.style.flexShrink = 0;
            return e;
        }
    }

    /// Interrupteur de verre, assez grand pour le doigt.
    public class Bascule : Button
    {
        float _k;
        public bool On { get; private set; }
        /// Suit un réglage changé ailleurs, sans le rappeler.
        public void Follow(bool on) => On = on;

        public Bascule(bool on, Action<bool> changed)
        {
            ClearClassList();
            On = on;
            _k = on ? 1 : 0;
            style.width = 64;
            style.height = 40;
            style.flexShrink = 0;
            style.backgroundColor = Color.clear;
            clicked += () =>
            {
                On = !On;
                Sons.Play("tap");
                changed(On);
            };
            generateVisualContent += Draw;
            schedule.Execute(() =>
            {
                float goal = On ? 1 : 0;
                if (_k == goal) return;
                _k = Reglages.Calm ? goal : Mathf.MoveTowards(_k, goal, 0.016f * 7);
                MarkDirtyRepaint();
            }).Every(16);
        }

        void Draw(MeshGenerationContext c)
        {
            var p = c.painter2D;
            p.lineCap = LineCap.Round;
            void Track(Color col, float w)
            {
                p.strokeColor = col;
                p.lineWidth = w;
                p.BeginPath();
                p.MoveTo(new Vector2(19, 20));
                p.LineTo(new Vector2(45, 20));
                p.Stroke();
            }
            Track(new Color(1, 1, 1, Ui.Dark ? 0.12f : 0.7f), 30);
            Track(Color.Lerp(Color.Lerp(Ui.T.Soft, Ui.T.Full, 0.45f), Ui.T.Id == "classic" ? Catalogue.Col("3d8f88") : Ui.T.Accent, _k), 28);
            p.fillColor = Ui.T.Id == "classic" ? Ui.Cream : Color.Lerp(Ui.T.Full, Ui.T.OnAccent, _k);
            p.BeginPath();
            p.Arc(new Vector2(19 + 26 * _k, 20), 12, 0, 360);
            p.Fill();
        }
    }

    /// Infobulle placée à côté du bouton, jamais dessus.
    public static class Aide
    {
        public enum Cote { Dessus, Gauche }
        static Label _now;

        public static void Attach(VisualElement b, string text, Cote side)
        {
            IVisualElementScheduledItem wait = null;
            void Stop() { wait?.Pause(); Hide(); }
            b.RegisterCallback<PointerUpEvent>(_ => Stop(), TrickleDown.TrickleDown);
            b.RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType == UnityEngine.UIElements.PointerType.touch) return; wait?.Pause(); wait = b.schedule.Execute(() => Place(b, text, side)); wait.ExecuteLater(400); });
            b.RegisterCallback<PointerLeaveEvent>(_ => Stop());
            b.RegisterCallback<PointerDownEvent>(e =>
            {
                Stop();
                // Au doigt, le nom du bouton s'affiche en gardant le doigt posé.
                if (e.pointerType != UnityEngine.UIElements.PointerType.touch) return;
                wait = b.schedule.Execute(() => Place(b, text, side, true));
                wait.ExecuteLater(450);
            }, TrickleDown.TrickleDown);
            b.RegisterCallback<DetachFromPanelEvent>(_ => Hide());
        }

        static void Hide() { _now?.RemoveFromHierarchy(); _now = null; }

        static void Place(VisualElement b, string text, Cote side, bool touch = false)
        {
            if (b.panel == null || !touch && !b.worldBound.Contains(Hud.Pointer)) return;
            Hide();
            var t = _now = Ui.Label(text, 14).Class("bulle");
            t.style.visibility = Visibility.Hidden;
            Hud.Top.Add(t);
            t.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var r = b.worldBound;
                var size = t.layout.size;
                var at = new Vector2(r.center.x - size.x * 0.5f, r.yMin - size.y - 14);
                if (side == Cote.Gauche)
                {
                    // À gauche de toute la barre : sur deux colonnes, le bouton voisin reste visible aussi.
                    VisualElement bar = b;
                    while (bar != null && !(bar is Verre)) bar = bar.parent;
                    at = new Vector2(Langue.Rtl ? (bar ?? b).worldBound.xMax + 8 : (bar ?? b).worldBound.xMin - size.x - 8, r.center.y - size.y * 0.5f);
                }
                at -= new Vector2(Hud.Marge.x, Hud.Marge.z);
                t.style.left = Mathf.Clamp(at.x, 8, Mathf.Max(8, Hud.View.x - size.x - 8));
                t.style.top = Mathf.Clamp(at.y, 8, Mathf.Max(8, Hud.View.y - size.y - 8));
                t.style.visibility = Visibility.Visible;
            });
        }
    }
}
