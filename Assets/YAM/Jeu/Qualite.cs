using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Yam
{
    /// Quatre niveaux graphiques, plus un choix automatique d'après la carte graphique.
    public static class Qualite
    {
        public static readonly string[] Levels = { "low", "medium", "high", "ultra" };
        static readonly string[] Strong = { "rx 7900", "rx 7800", "rx 9070", "rtx 4080", "rtx 4090", "rtx 5070", "rtx 5080", "rtx 5090" };
        static UniversalRenderPipelineAsset _asset;
        static Bloom _bloom;

        public static int Rank
        {
            get
            {
                int i = Array.IndexOf(Levels, Reglages.S("quality"));
                return i >= 0 ? i : Mathf.Max(0, Detect() - _less);
            }
        }

        static int Detect()
        {
            var gpu = SystemInfo.graphicsDeviceName.ToLowerInvariant();
            // Téléphones et tablettes : la chaleur et la batterie comptent autant que la puissance.
            if (Appareil.Mobile) return gpu.Contains("apple m") ? 2 : SystemInfo.systemMemorySize >= 5500 ? 1 : 0;
            // Un navigateur ne donne pas la mémoire de la carte : départ prudent, puis la qualité suit la fluidité mesurée.
            if (Fond.Web) return Navigateur.Memory > 0 && Navigateur.Memory <= 4 ? 0 : Strong.Any(gpu.Contains) || gpu.Contains("geforce") || gpu.Contains("radeon rx") || gpu.Contains("apple") ? 2 : 1;
            if (Strong.Any(gpu.Contains)) return 3;
            if (gpu.Contains("apple m")) return 2;
            return SystemInfo.graphicsMemorySize >= 5000 ? 2 : SystemInfo.graphicsMemorySize >= 1500 ? 1 : 0;
        }

        public static int Detected => Detect();
        public static string Label(int level) => new[] { "Low", "Medium", "High", "Ultra" }[level];
        public static int Grass => new[] { 0, 10, 24, 46 }[Rank];
        public static bool LampShadows => Rank >= 3;

        public static void Apply(Camera cam)
        {
            _cam = cam;
            int r = Rank;
            if (_asset == null)
            {
                // Copie en mémoire : le réglage du projet n'est jamais modifié.
                _asset = UnityEngine.Object.Instantiate((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline);
                QualitySettings.renderPipeline = _asset;
            }
            _asset.msaaSampleCount = new[] { 1, 2, 4, 4 }[r];
            _scale = r == 0 ? 0.75f : Appareil.Mobile && r == 1 ? 0.85f : 1;
            _asset.renderScale = _scale * _cut;
            _asset.mainLightShadowmapResolution = new[] { 1024, 2048, 4096, 8192 }[r];
            _asset.shadowCascadeCount = r < 2 ? 1 : 2;
            _asset.cascade2Split = 0.35f;
            _asset.shadowDepthBias = 0.6f;
            _asset.shadowNormalBias = 0.6f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = r == 0 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
            if (_bloom != null) _bloom.active = r >= 1;
            Image2D.Most = new[] { 1024, 2048, 4096, 4096 }[r];
            Pace();
        }

        static float _scale = 1, _cut = 1, _next, _time;
        static int _count, _less, _slow;
        static Camera _cam;
        static bool _saving;

        /// Batterie faible et non branchée, avec l'option activée.
        static bool Saving => Appareil.Mobile && Reglages.B("battery") && SystemInfo.batteryStatus == BatteryStatus.Discharging && SystemInfo.batteryLevel >= 0 && SystemInfo.batteryLevel <= 0.2f;

        /// Sur téléphone, sur tablette et dans un navigateur : ajuste la finesse de l'image quand l'appareil peine ou chauffe, et ménage la batterie.
        public static void Tick()
        {
            if (!Appareil.Leger || _asset == null || Fond.Web && (Options.Has("essai") || !Application.isFocused)) return;
            _count++;
            _time += Time.unscaledDeltaTime;
            if (Time.unscaledTime < _next) return;
            float mean = _time / Mathf.Max(1, _count), goal = 1f / (Fond.Web && Application.targetFrameRate <= 0 ? 50 : Mathf.Max(30, Application.targetFrameRate));
            (_next, _time, _count) = (Time.unscaledTime + 3, 0, 0);
            if (Saving != _saving) { _saving = Saving; Pace(); return; }
            float was = _cut;
            if (mean > goal * 1.25f) _cut = Mathf.Max(0.6f, _cut - 0.1f);
            else if (mean < goal * 1.05f) _cut = Mathf.Min(1, _cut + 0.05f);
            // Image déjà réduite au plus bas et toujours lente : le mode automatique descend d'un niveau.
            _slow = _cut <= 0.6f && mean > goal * 1.25f ? _slow + 1 : 0;
            if (Fond.Web && _slow >= 2 && Rank > 0 && Array.IndexOf(Levels, Reglages.S("quality")) < 0)
            {
                (_less, _slow, _cut) = (_less + 1, 0, 1);
                Apply(_cam);
                Lowered?.Invoke();
                return;
            }
            if (was != _cut) _asset.renderScale = Mathf.Max(0.5f, _scale * _cut);
        }

        /// Le mode automatique vient de baisser la qualité.
        public static event Action Lowered;

        public static void Pace()
        {
            if (Fond.Web)
            {
                // Le navigateur règle lui-même le rythme ; seule une limite plus basse est imposée.
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = Reglages.I("fps") == 30 ? 30 : -1;
                return;
            }
            if (Appareil.Mobile && !Options.Has("mesure"))
            {
                int most = Reglages.I("fps") <= 0 ? 120 : Reglages.I("fps");
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = _saving ? 30 : most;
                return;
            }
            QualitySettings.vSyncCount = Reglages.B("vsync") && !Options.Has("mesure") ? 1 : 0;
            Application.targetFrameRate = Options.Has("mesure") || Reglages.I("fps") <= 0 ? -1 : Reglages.I("fps");
        }

        /// Rendu des couleurs : proche de la v0.5.
        public static void Volume(Transform parent)
        {
            var go = new GameObject("Image");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 10;
            var p = v.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            // Le profil par défaut du projet ne doit rien ajouter.
            p.Add<Tonemapping>().mode.Override(TonemappingMode.None);
            p.Add<Vignette>().intensity.Override(0);
            p.Add<ColorAdjustments>().postExposure.Override(-Mathf.Log(White, 2));
            var look = p.Add<ColorLookup>();
            look.texture.Override(Filmic());
            look.contribution.Override(1);
            _bloom = p.Add<Bloom>();
            _bloom.threshold.Override(1.15f);
            _bloom.intensity.Override(0.35f);
        }

        const float White = 1.6f;

        /// Même courbe filmique et même saturation que la v0.5, cuites dans une table de couleurs.
        static Texture2D Filmic()
        {
            int n = ((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).colorGradingLutSize;
            float F(float x) => (x * (0.88f * x + 0.06f) + 0.002f) / (x * (0.88f * x + 0.6f) + 0.06f) - 0.01f / 0.3f;
            float Tone(int i) => Mathf.LinearToGammaSpace(Mathf.Clamp01(F(Mathf.GammaToLinearSpace(i / (n - 1f)) * White) / F(White)));
            var t = new Texture2D(n * n, n, TextureFormat.RGBAHalf, false, true) { name = "Couleurs", wrapMode = TextureWrapMode.Clamp };
            for (int b = 0; b < n; b++)
                for (int g = 0; g < n; g++)
                    for (int r = 0; r < n; r++)
                    {
                        var c = new Color(Tone(r), Tone(g), Tone(b));
                        float grey = c.r * 0.33333f + c.g * 0.33333f + c.b * 0.33333f;
                        t.SetPixel(b * n + r, g, Color.LerpUnclamped(new Color(grey, grey, grey), c, 1.08f));
                    }
            t.Apply(false, true);
            return t;
        }
    }
}
