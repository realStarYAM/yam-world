using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Yam
{
    /// Garde une copie floutée du monde, que les panneaux de verre affichent derrière leur contenu.
    public class Flou : ScriptableRenderPass
    {
        static Flou _me;
        static Camera _cam;
        Material _mat;
        RTHandle _out;

        public static RenderTexture Picture => _me?._out?.rt;
        /// Change quand la taille de l'image change : les panneaux doivent se redessiner.
        public static int Version { get; private set; }

        class Data { public TextureHandle From; public Material Mat; public int Pass; public Vector4 Step; }

        public static void Attach(Camera cam)
        {
            _cam = cam;
            if (_me != null) return;
            _me = new Flou { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing, requiresIntermediateTexture = true };
            _me._mat = new Material(Materiaux.Shader_("YamFlou"));
            RenderPipelineManager.beginCameraRendering += _me.Begin;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            if (_me != null) RenderPipelineManager.beginCameraRendering -= _me.Begin;
            _me?._out?.Release();
            _me = null;
        }

        void Begin(ScriptableRenderContext c, Camera cam)
        {
            if (cam != _cam || Ui.Opaque) return;
            // Sur téléphone, un flou une image sur deux suffit à l'œil.
            if (Appareil.Mobile && (Time.frameCount & 1) == 1 && _out?.rt != null && _out.rt.width == Mathf.Max(8, Screen.width / 4)) return;
            int w = Mathf.Max(8, Screen.width / 4), h = Mathf.Max(8, Screen.height / 4);
            if (_out == null || _out.rt == null || _out.rt.width != w || _out.rt.height != h)
            {
                _out?.Release();
                _out = RTHandles.Alloc(w, h, colorFormat: UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp, name: "Verre");
                Version++;
            }
            cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        public override void RecordRenderGraph(RenderGraph g, ContextContainer frame)
        {
            var res = frame.Get<UniversalResourceData>();
            if (res.isActiveTargetBackBuffer) return;
            var to = g.ImportTexture(_out);
            var desc = new TextureDesc(_out.rt.width * 2, _out.rt.height * 2) { colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.B10G11R11_UFloatPack32, name = "Flou moitié", filterMode = FilterMode.Bilinear };
            var half = g.CreateTexture(desc);
            desc.width /= 2;
            desc.height /= 2;
            desc.name = "Flou A";
            var a = g.CreateTexture(desc);
            desc.name = "Flou B";
            var b = g.CreateTexture(desc);
            Blit(g, res.activeColorTexture, half, 0, default);
            Blit(g, half, a, 0, default);
            Blit(g, a, b, 1, new Vector4(1, 0));
            Blit(g, b, a, 1, new Vector4(0, 1));
            Blit(g, a, b, 1, new Vector4(1.6f, 0));
            Blit(g, b, to, 1, new Vector4(0, 1.6f, 1));
        }

        void Blit(RenderGraph g, TextureHandle from, TextureHandle to, int pass, Vector4 step)
        {
            using var b = g.AddRasterRenderPass<Data>("Verre", out var d, "Flou.cs", 0);
            (d.From, d.Mat, d.Pass, d.Step) = (from, _mat, pass, step);
            b.UseTexture(from);
            b.SetRenderAttachment(to, 0);
            b.AllowPassCulling(false);
            b.AllowGlobalStateModification(true);
            b.SetRenderFunc(static (Data x, RasterGraphContext c) =>
            {
                c.cmd.SetGlobalVector("_FlouPas", x.Step);
                Blitter.BlitTexture(c.cmd, x.From, new Vector4(1, 1, 0, 0), x.Mat, x.Pass);
            });
        }
    }
}
