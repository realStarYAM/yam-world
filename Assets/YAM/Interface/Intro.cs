using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Yam
{
    /// Introduction : le logo Unity se fond en verre liquide dans le logo YAM World pendant que le jeu se charge.
    /// Tout est calculé à chaque image à partir des deux SVG (Logo.cs, YamLogo.shader) : ni GIF, ni vidéo.
    public class Intro : MonoBehaviour
    {
        public const float First = 0.9f, Play = 1.6f, Hold = 0.55f, Fade = 0.7f, Longest = 5;
        const float FadeIn = 0.35f, Step = 0.05f;
        static readonly Color Back = new Color32(11, 11, 20, 255);
        static readonly int Frame = Shader.PropertyToID("_Cadre"), Size = Shader.PropertyToID("_Ecran"), State = Shader.PropertyToID("_Etat"), Light_ = Shader.PropertyToID("_Lueur"), World = Shader.PropertyToID("_Monde");

        /// Vrai tant que l'introduction couvre le jeu : les clics et les touches ne le traversent pas.
        public static bool Active { get; private set; }

        /// Le monde et l'interface sont en place / tout est chargé, avatars compris.
        public bool Shown;
        public Func<bool> Loaded = () => false;
        public Button Skip { get; private set; }
        public VisualElement Picture { get; private set; } // l'emplacement du logo
        public float Drawn { get; private set; } // côté réel du logo, en pixels, agrandissement compris
        public bool Skipped { get; private set; }
        public float Age => Time.realtimeSinceStartup - _born;
        public float At { get; private set; } // temps de l'animation : une image longue à calculer la ralentit au lieu de la faire sauter
        public bool Leaving => _leave >= 0;

        public Jingle Sound { get; private set; }
        PanelSettings _settings;
        VisualElement _root;
        Image _view;
        Material _mat;
        Logo _unity, _yam;
        RenderTexture _out;
        CommandBuffer _cmd;
        float _born, _leave = -1, _scale = 1, _slow;
        int _late; // images lentes de suite
        int _steady; // images régulières depuis la fin du chargement
        bool _calm, _short;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Active = false;

        /// Affiche la première image, puis rend la main : le chargement peut commencer.
        public static async Task<Intro> Open()
        {
            var i = new GameObject("Introduction").AddComponent<Intro>();
            i.Build();
            for (int n = 0; n < 2; n++) await Awaitable.NextFrameAsync();
            i._born = Time.realtimeSinceStartup;
            while (i != null && i.At < FadeIn) await Awaitable.NextFrameAsync();
            return i;
        }

        void Build()
        {
            Active = true;
            Sound = gameObject.AddComponent<Jingle>();
            _calm = Reglages.Calm;
            _mat = new Material(Materiaux.Shader_("YamLogo"));
            int side = Mathf.Clamp(Mathf.NextPowerOfTwo((int)(Screen.height * 0.8f)), 512, 2048);
            _yam = Logo.Load("yam-world.svg", _mat, side);
            _unity = _calm ? _yam : Logo.Load("unity.svg", _mat, side);
            _mat.SetTexture("_DistA", _unity.Distance);
            _mat.SetTexture("_CoulA", _unity.Colours);
            _mat.SetTexture("_DistB", _yam.Distance);
            _mat.SetTexture("_CoulB", _yam.Colours);
            _mat.SetVector("_Fond", Back.linear);
            _cmd = new CommandBuffer { name = "Introduction" };
            _settings = Instantiate(Resources.Load<PanelSettings>("Interface/Panneau"));
            _settings.sortingOrder = 100;
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = _settings;
            _root = new VisualElement { name = "introduction" }.Stretch().Class("yam", "sombre");
            _root.style.alignItems = Align.Center;
            _root.style.justifyContent = Justify.Center;
            _view = new Image { scaleMode = ScaleMode.StretchToFill }.Stretch().Ghost();
            Picture = new VisualElement().Ghost();
            Skip = Ui.Button("Passer", Leave);
            Skip.style.position = Position.Absolute;
            (Skip.style.right, Skip.style.bottom) = (24, 24);
            _root.Add(_view);
            _root.Add(Picture);
            _root.Add(Skip);
            // Un clic n'importe où passe aussi l'introduction.
            _root.RegisterCallback<PointerDownEvent>(e => { if (!(e.target is VisualElement v && (v == Skip || Skip.Contains(v)))) Leave(); });
            doc.rootVisualElement.Add(_root);
            Draw();
        }

        /// Fondu plus court pour qui a choisi de passer.
        float Exit => _short ? 0.45f : Fade;

        public void Leave()
        {
            Skipped = true;
            Sound.Stop();
        }

        static bool AnyKey() => Keyboard.current?.anyKey.wasPressedThisFrame == true
            || Gamepad.current is Gamepad g && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame);

        void Update()
        {
            // Un à-coup isolé ralentit l'animation ; un appareil lent la suit en temps réel, pour toujours arriver au logo YAM World.
            _late = Time.unscaledDeltaTime > Step ? _late + 1 : 0;
            float dt = Mathf.Min(Time.unscaledDeltaTime, _late > 3 ? 0.5f : Step);
            // Un avatar très lourd n'allonge pas l'introduction : il finit d'arriver dans le monde.
            // Dernier recours : si le chargement échoue, l'écran ne reste jamais couvert.
            bool loaded = Loaded(), ready = Shown && (loaded || Age >= Longest - Fade) || Age > 20;
            // La transformation attend un peu la fin du chargement, pour se jouer sans à-coup.
            _steady = Shown && loaded && Time.unscaledDeltaTime < 0.025f ? _steady + 1 : 0;
            if (At + dt < First || _steady > 10 || Age > 2.1f || At >= First) At += dt;
            if (At >= First) Sound.Play();
            // L'image rattrape doucement le son si un à-coup l'a retardée.
            if (Sound.Source.isPlaying && _leave < 0) At += Mathf.Clamp(Sound.Source.time - (At - First) - 0.05f, 0, 0.01f);
            if (AnyKey() && (Application.isFocused || Options.Has("essai"))) Leave();
            if (_leave < 0 && ready && (Skipped || At >= First + Play + Hold || Age >= Longest - Fade && At >= First + Play)) { _leave = 0; _short = Skipped; Sound.Stop(Exit); _root.pickingMode = PickingMode.Ignore; Skip.SetEnabled(false); }
            if (Skipped && !ready && Skip.enabledSelf) { Skip.text = "Chargement…"; Skip.SetEnabled(false); }
            if (_leave >= 0)
            {
                _leave += dt;
                Skip.style.opacity = 1 - Mathf.Clamp01(_leave / Exit);
                if (_leave >= Exit)
                {
                    Debug.Log($"YAM introduction : {Age:0.00} s{(Skipped ? ", passée" : "")}{(_calm ? ", sans animation" : "")}, rendu {_out.width}x{_out.height}");
                    Destroy(gameObject);
                    return;
                }
            }
            // Carte graphique trop juste : on calcule moins de points, sans changer l'animation.
            // Douze images lentes de suite : un à-coup de chargement isolé ne compte pas.
            _slow = At > First && Time.unscaledDeltaTime > 0.022f ? _slow + 1 : 0;
            if (_slow > 12 && _scale > 0.6f) (_scale, _slow) = (_scale * 0.8f, 0);
            Draw();
        }

        static float Ease(float from, float to, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, t));

        void Draw()
        {
            float s = Mathf.Max(Mathf.Min(Screen.width / 900f, Screen.height / 720f), 0.7f);
            _settings.scale = s;
            // Logo toujours entier et centré, en largeur comme en hauteur.
            float side = Mathf.Min(Screen.width * 0.9f, Screen.height * 0.88f);
            (Picture.style.width, Picture.style.height) = (side / s, side / s);
            int w = Mathf.Max(8, Mathf.RoundToInt(Screen.width * _scale)), h = Mathf.Max(8, Mathf.RoundToInt(Screen.height * _scale));
            if (_out == null || _out.width != w || _out.height != h)
            {
                var old = _out;
                _out = new RenderTexture(w, h, 0, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB) { name = "Introduction", filterMode = FilterMode.Bilinear };
                _view.image = _out;
                if (old != null) { old.Release(); Destroy(old); }
            }
            float k = (At - First) / Play, zoom = _calm ? 1 : 1 + 0.03f * Ease(0, First + Play + Hold, At) + (_leave > 0 ? 0.06f * Ease(0, Exit, _leave) : 0);
            float morph = _calm ? 1 : Ease(0.1f, 0.85f, k), glass = _calm ? 0 : Ease(0, 0.28f, k) * (1 - Ease(0.72f, 1, k));
            float ring = _calm ? 0 : Ease(0.35f, First + 0.4f, At) * (1 - Ease(First + Play * 0.75f, First + Play + 0.35f, At));
            Drawn = side * zoom;
            var world = Flou.Picture;
            _mat.SetTexture(World, world != null ? world : (Texture)Texture2D.blackTexture);
            _mat.SetVector(Size, new Vector4(w, h));
            _mat.SetVector(Frame, new Vector4(w * 0.5f, h * 0.5f, side * _scale * zoom, world != null ? 1 : 0));
            _mat.SetVector(State, new Vector4(morph, glass, Ease(0, _calm ? 0.8f : FadeIn, At), _leave > 0 ? Mathf.Clamp01(_leave / Exit) : 0));
            _mat.SetVector(Light_, new Vector4(ring, -2.4f + At * 1.9f, _calm ? -9 : -0.4f + 2.2f * Mathf.Clamp01((At - First - Play * 0.75f) / 1.7f), _calm ? 1 : 0));
            _cmd.Clear();
            _cmd.SetRenderTarget(_out);
            _cmd.DrawProcedural(Matrix4x4.identity, _mat, 2, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(_cmd);
        }

        void OnDestroy()
        {
            Active = false;
            _unity?.Free();
            if (_yam != _unity) _yam?.Free();
            _cmd?.Release();
            if (_out != null) { _out.Release(); Destroy(_out); }
            if (_mat != null) Destroy(_mat);
            if (_settings != null) Destroy(_settings);
        }
    }
}
