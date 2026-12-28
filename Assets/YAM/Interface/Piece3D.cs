using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Une pièce YAMS ou IAMS en relief, qui se balance doucement. Elle reste immobile sans animations.
    public class Piece3D : VisualElement
    {
        static readonly Dictionary<string, (Mesh mesh, Material mat)> Kept = new Dictionary<string, (Mesh, Material)>();
        readonly Apercu.Coin _c;
        readonly Transform _coin;
        float _t;
        float _last;
        bool _gone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Kept.Clear();

        static (Mesh, Material) Load(string id)
        {
            if (Kept.TryGetValue(id, out var k) && k.mesh != null && k.mat != null) return k;
            var g = Glb.Read(File.ReadAllBytes(Path.Combine(Catalogue.Root, "monnaies", id + ".glb")));
            var pic = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = id, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            pic.LoadImage(g.Image(0), true);
            var mat = new Material(Materiaux.Shader_("YamPiece")) { name = id };
            mat.SetTexture("_BaseMap", pic);
            mat.SetColor("_Shine", Catalogue.Col(id == "yams" ? "ffe9a8" : "f2f6ff"));
            var (mesh, _) = g.Build(0);
            var (uv, _) = g.Floats(((Obj)g.Item("meshes", 0).L("primitives")[0]).O("attributes").I("TEXCOORD_0", -1));
            var to = new Vector2[uv.Length / 2];
            for (int i = 0; i < to.Length; i++) to[i] = new Vector2(uv[i * 2], uv[i * 2 + 1]);
            mesh.SetUVs(0, to);
            return Kept[id] = (mesh, mat);
        }

        public Piece3D(string id, float size)
        {
            name = "piece-" + id;
            this.Size(size, size).Ghost();
            style.flexShrink = 0;
            style.alignSelf = Align.Center;
            _c = new Apercu.Coin("Pièce " + id, (int)(size * 2), (int)(size * 2), new Vector3(-42, 28), 1, 0.7f);
            var (mesh, mat) = Load(id);
            _coin = Formes.Show(_c.Root, id, mesh, false, mat).transform;
            _c.Cam.orthographic = true;
            _c.Cam.orthographicSize = 0.54f;
            _c.Look(new Vector3(0, 0.35f, 6), Vector3.zero);
            _c.Cam.enabled = true;
            style.backgroundImage = Background.FromRenderTexture(_c.Image);
            _t = id == "yams" ? 0 : 1.2f;
            _last = Time.unscaledTime;
            RegisterCallback<DetachFromPanelEvent>(_ => Free());
            schedule.Execute(Step).Every(0);
            Step();
        }

        void Step()
        {
            if (_gone) return;
            float now = Time.unscaledTime;
            if (!Reglages.Calm) _t += Mathf.Min(now - _last, 0.1f);
            _last = now;
            _coin.localRotation = Rep.Yaw(Reglages.Calm ? 0.3f : Mathf.Sin(_t * 1.3f) * 0.75f);
        }

        void Free()
        {
            if (_gone) return;
            _gone = true;
            _c.Free();
        }
    }
}
