using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Yam
{
    /// Petites scènes d'aperçu, loin du monde, avec leur propre lumière.
    /// Les vignettes fixes sont dessinées une seule fois, une par image, pour garder l'interface fluide.
    public class Apercu : MonoBehaviour
    {
        const float Unit = 65; // pixels 2D de la v0.5 pour une unité 3D
        static Apercu _me;
        static int _slot;
        static readonly Dictionary<string, RenderTexture> Kept = new Dictionary<string, RenderTexture>();
        static readonly Dictionary<Camera, (Vector3 rot, float sun, float ambient)> Lit = new Dictionary<Camera, (Vector3, float, float)>();
        static readonly Color Ambient = Catalogue.Col("dfe6f5").linear;
        static readonly int Id = Shader.PropertyToID("_YamAmbiance");
        readonly Queue<IEnumerator> _todo = new Queue<IEnumerator>();
        bool _drawing;
        /// Des portraits ou des vignettes sont en préparation.
        public static bool Working => _me != null && (_me._drawing || _me._todo.Count > 0);
        Light _sun;
        readonly List<Light> _off = new List<Light>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { _me = null; Kept.Clear(); Faces.Clear(); Lit.Clear(); }

        void Awake()
        {
            _me = this;
            var go = new GameObject("Soleil des aperçus");
            go.transform.SetParent(transform, false);
            _sun = go.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.color = Catalogue.Col("fff3e2");
            _sun.shadows = LightShadows.Soft;
            _sun.enabled = false;
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
            StartCoroutine(Work());
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
        }

        void Begin(ScriptableRenderContext c, Camera cam)
        {
            if (!Lit.TryGetValue(cam, out var l)) return;
            _off.Clear();
            foreach (var o in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (o != _sun && o.enabled && o.type == LightType.Directional) { o.enabled = false; _off.Add(o); }
            float p = l.rot.x * Mathf.Deg2Rad, y = l.rot.y * Mathf.Deg2Rad;
            _sun.transform.rotation = Quaternion.LookRotation(Rep.V(new Vector3(-Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), -Mathf.Cos(y) * Mathf.Cos(p))));
            _sun.intensity = l.sun;
            _sun.enabled = true;
            Shader.SetGlobalVector(Id, new Vector4(Ambient.r * l.ambient, Ambient.g * l.ambient, Ambient.b * l.ambient, 1));
        }

        void End(ScriptableRenderContext c, Camera cam)
        {
            if (!Lit.ContainsKey(cam)) return;
            _sun.enabled = false;
            foreach (var o in _off) if (o != null) o.enabled = true;
            Shader.SetGlobalVector(Id, Vector4.zero);
        }

        IEnumerator Work()
        {
            while (true)
            {
                if (_todo.Count > 0)
                {
                    _drawing = true;
                    yield return _todo.Dequeue();
                    _drawing = false;
                }
                yield return null;
            }
        }

        // --- Scène ------------------------------------------------------------------------------

        /// Un coin isolé avec sa caméra. `At` est son origine.
        public class Coin
        {
            public readonly Transform Root;
            public readonly Camera Cam;
            public RenderTexture Image;

            public Coin(string name, int w, int h, Vector3 light, float sun, float ambient)
            {
                Root = new GameObject(name).transform;
                Root.position = new Vector3(1000 + _slot++ % 60 * 25, -300, 0);
                Cam = new GameObject("Caméra").AddComponent<Camera>();
                Cam.transform.SetParent(Root, false);
                Cam.clearFlags = CameraClearFlags.SolidColor;
                Cam.backgroundColor = Color.clear;
                Cam.allowHDR = false;
                Cam.nearClipPlane = 0.05f;
                Cam.farClipPlane = 24;
                Cam.fieldOfView = 26;
                Cam.depth = -5;
                Cam.enabled = false;
                var d = Cam.GetUniversalAdditionalCameraData();
                d.renderPostProcessing = false;
                d.requiresColorOption = d.requiresDepthOption = CameraOverrideOption.Off;
                Image = Texture(w, h);
                Cam.targetTexture = Image;
                Lit[Cam] = (light, sun, ambient);
            }

            /// Place la caméra, dans nos axes.
            public void Look(Vector3 from, Vector3 to)
            {
                Cam.transform.localPosition = Rep.V(from);
                Cam.transform.LookAt(Root.position + Rep.V(to));
            }

            public Avatar3D Person(Obj look)
            {
                var o = new GameObject("Avatar") { layer = Couche.Person };
                o.transform.SetParent(Root, false);
                var a = o.AddComponent<Avatar3D>();
                if (look != null) a.SetLook(look);
                return a;
            }

            public void Free(bool keep = false)
            {
                Lit.Remove(Cam);
                // À la fermeture du jeu, la caméra peut déjà être détruite.
                if (Cam != null) Cam.targetTexture = null;
                if (Root != null)
                {
                    Root.gameObject.SetActive(false);
                    Destroy(Root.gameObject);
                }
                if (!keep) { Image.Release(); Destroy(Image); }
            }
        }

        static RenderTexture Texture(int w, int h)
        {
            var t = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "Aperçu" };
            t.Create();
            return t;
        }

        // --- Vignettes --------------------------------------------------------------------------

        static VisualElement Still(string key, float w, float h, Func<int, int, Action<RenderTexture>, IEnumerator> draw)
        {
            var e = Ui.Picture(null, w, h);
            void Put(RenderTexture t) => e.style.backgroundImage = Background.FromRenderTexture(t);
            key += $"|{w}x{h}";
            if (Kept.TryGetValue(key, out var old) && old != null && old.IsCreated()) Put(old);
            else _me._todo.Enqueue(draw((int)(w * 2), (int)(h * 2), t => { Kept[key] = t; Put(t); }));
            return e;
        }

        public static VisualElement Furniture(string id, float w, float h) => Still("m:" + id, w, h, (x, y, done) => Object(id, x, y, done));

        static IEnumerator Object(string id, int w, int h, Action<RenderTexture> done)
        {
            var c = new Coin("Meuble " + id, w, h, new Vector3(-42, 28), 1.05f, 0.7f);
            var f = Meuble.Make(c.Root, id, 0, Vector2Int.zero, -1, false);
            f.transform.localPosition = Vector3.zero;
            f.transform.localRotation = Quaternion.identity;
            // Cadre exactement l'objet, vu de trois quarts.
            var dir = new Vector3(0.8f, 0.75f, 1.1f).normalized;
            c.Look(dir * 9, Vector3.zero);
            Vector2 lo = Vector2.one * 99, hi = Vector2.one * -99;
            var inv = Quaternion.Inverse(c.Cam.transform.rotation);
            foreach (var r in f.GetComponentsInChildren<MeshFilter>())
            {
                if (r.transform.parent != f.transform || r.name == "Lampe") continue;
                var b = r.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = r.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1))) - c.Root.position;
                    Vector2 q = inv * p;
                    lo = Vector2.Min(lo, q);
                    hi = Vector2.Max(hi, q);
                }
            }
            var need = hi - lo;
            c.Cam.orthographic = true;
            c.Cam.orthographicSize = Mathf.Max(need.y, need.x * h / w) * 0.54f;
            Vector2 mid = (lo + hi) * 0.5f;
            c.Cam.transform.position += c.Cam.transform.rotation * mid;
            yield return null;
            c.Cam.Render();
            c.Free(true);
            done(c.Image);
        }

        /// Aperçu d'une maison ou d'un terrain : son sol, ses murs du fond et ses vrais meubles.
        public static VisualElement Place(string key, Obj home, List<object> items, float w, float h) 
        {
            // Six aperçus au plus restent en mémoire.
            var old = Kept.Keys.Where(k => k.StartsWith("l:")).ToList();
            foreach (var k in old.Take(old.Count - 5)) { if (Kept[k] != null) { Kept[k].Release(); Destroy(Kept[k]); } Kept.Remove(k); }
            return Still("l:" + key, w, h, (x, y, done) => House(home, items, x, y, done));
        }

        static IEnumerator House(Obj home, List<object> items, int w, int h, Action<RenderTexture> done)
        {
            // Sur le Web, les meubles absents sont d'abord reçus.
            var ready = Formes.Ahead(items.Cast<Obj>().Select(i => "meubles/" + i.S("item")));
            while (!ready.IsCompleted) yield return null;
            int W = home.I("w"), D = home.I("h");
            var c = new Coin("Lieu", w, h, new Vector3(-48, 32), 1.05f, 0.62f);
            c.Root.position += Vector3.down * 400; // bien plus grand que les autres aperçus : il a sa propre place
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            var floor = (Obj)Catalogue.Floors[home.I("floor")];
            Color a = Catalogue.Col(floor.S("a")), b = Catalogue.Col(floor.S("b")), wall = Catalogue.Col(((Obj)Catalogue.Walls[home.I("wall")]).S("a"));
            var g = new Forme();
            g.Box("wood", V(W * 0.5f, -0.21f, D * 0.5f), V(W + 0.3f, 0.4f, D + 0.3f), Catalogue.Col(home.B("out") ? "b99a78" : "a9764d"), 0.06f);
            for (int x = 0; x < W; x++) for (int z = 0; z < D; z++) g.Flat("stone", V(x, 0, z), V(x + 1, 0, z), V(x + 1, 0, z + 1), V(x, 0, z + 1), Vector3.up, (x + z) % 2 == 0 ? a : b);
            float up = home.B("out") ? 0.45f : 2.5f;
            var col = home.B("out") ? Catalogue.Col("f6e2c4") : wall;
            g.Box("wall", V(W * 0.5f, up * 0.5f, -0.08f), V(W + 0.16f, up, 0.16f), col, 0.02f);
            g.Box("wall", V(-0.08f, up * 0.5f, D * 0.5f), V(0.16f, up, D + 0.16f), Calc.Dark(col, 0.05f), 0.02f);
            var (m, mats) = g.Build();
            Propre.To(Formes.Show(c.Root, "Sol", m, true, mats), m);
            foreach (Obj i in items) Meuble.Make(c.Root, i.S("item"), i.I("rot"), new Vector2Int(i.I("x"), i.I("y")), -1, false);
            var mid = V(W * 0.5f, up * 0.3f, D * 0.5f);
            c.Look(mid + V(1, 0.95f, 1).normalized * 26, mid);
            c.Cam.farClipPlane = 60;
            c.Cam.orthographic = true;
            // Le lieu entier, coins compris.
            float need = 0;
            var inv = Quaternion.Inverse(c.Cam.transform.rotation);
            for (int i = 0; i < 8; i++)
            {
                Vector2 q = inv * Rep.V(V((i & 1) * W, (i >> 1 & 1) * (up + 0.4f) - 0.4f, (i >> 2) * D) - mid);
                need = Mathf.Max(need, Mathf.Abs(q.y), Mathf.Abs(q.x) * h / w);
            }
            c.Cam.orthographicSize = need * 1.04f;
            yield return null;
            c.Cam.Render();
            c.Free(true);
            done(c.Image);
        }

        /// Vignette d'un véhicule, de trois quarts.
        public static VisualElement Car(string id, int paint, float w, float h) => Still($"v:{id}:{paint}", w, h, (x, y, done) => Vehicle(id, paint, x, y, done));

        static IEnumerator Vehicle(string id, int paint, int w, int h, Action<RenderTexture> done)
        {
            var c = new Coin("Véhicule " + id, w, h, new Vector3(-48, 32), 1.2f, 0.75f);
            var (look, _) = Vitrine.Dress(c, ModeleAuto.Get(id), paint, new Obj(), w / (float)h);
            for (float t = 0; t < 12 && !look.Ready; t += Time.unscaledDeltaTime) yield return null;
            yield return null;
            c.Cam.Render();
            c.Free(true);
            done(c.Image);
        }

        /// Vignette d'une tenue : en pied, ou en buste quand `focus` monte au visage.
        public static VisualElement Person(Obj look, float w, float h, float zoom, float focus, bool bust) =>
            Still("p:" + Json.Write(look) + zoom, w, h, (x, y, done) => Body(look, x, y, h / zoom / Unit, focus / Unit, bust, done));

        // Petits visages des autres personnes, gardés en images simples : un fil en montre beaucoup.
        static readonly Dictionary<string, Texture2D> Faces = new Dictionary<string, Texture2D>();

        public static void Face(Obj look, Action<Texture2D> done)
        {
            var key = Json.Write(look);
            if (Faces.TryGetValue(key, out var t) && t != null) { done(t); return; }
            _me._todo.Enqueue(Once());
            IEnumerator Once()
            {
                if (Faces.TryGetValue(key, out var had) && had != null) { done(had); yield break; }
                yield return Body(look, 128, 128, 1, 1, true, r =>
                {
                    Faces[key] = Read(r, 96, 96);
                    r.Release();
                    Destroy(r);
                });
                done(Faces[key]);
            }
        }

        /// Rend la mémoire des visages quand ils deviennent nombreux et que rien ne les montre.
        public static void TrimFaces()
        {
            if (Faces.Count < 120) return;
            foreach (var t in Faces.Values) Destroy(t);
            Faces.Clear();
        }

        static IEnumerator Body(Obj look, int w, int h, float tall, float at, bool bust, Action<RenderTexture> done)
        {
            var c = new Coin("Vignette", w, h, new Vector3(-42, 28), 1.05f, 0.7f);
            var a = c.Person(look);
            a.Face(20, true);
            for (float t = 0; t < 12 && !a.Ready; t += Time.unscaledDeltaTime) yield return null;
            for (int i = 0; i < 3; i++) yield return null;
            c.Cam.orthographic = true;
            if (bust && a.Body?.Bone("Head") is Transform head)
            {
                float size = a.Body.HeadBox().size.y;
                tall = size * 1.75f;
                at = head.position.y - c.Root.position.y + size * 0.5f;
            }
            c.Cam.orthographicSize = tall * 0.5f;
            c.Look(new Vector3(0, at, 0) + new Vector3(0, 0.2f, 1).normalized * 8, new Vector3(0, at, 0));
            c.Cam.Render();
            c.Free(true);
            done(c.Image);
        }

        // --- Portrait d'un avatar importé -----------------------------------------------------------

        static readonly Dictionary<string, Texture2D> Pictures = new Dictionary<string, Texture2D>();

        public static Texture2D Saved(string file)
        {
            if (file == null || !File.Exists(file)) return null;
            var key = file + File.GetLastWriteTimeUtc(file).Ticks;
            if (Pictures.TryGetValue(key, out var t) && t != null) return t;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            return Pictures[key] = t.LoadImage(File.ReadAllBytes(file)) ? t : null;
        }

        /// Donne le portrait enregistré, ou photographie le visage hors écran.
        public static void Portrait(string path, Action<Texture2D> done)
        {
            var e = Bibliotheque.Find(path);
            if (e != null && Saved(Bibliotheque.ThumbPath(e)) is Texture2D t) done(t);
            else _me._todo.Enqueue(Shoot(path, e, done));
        }

        static IEnumerator Shoot(string path, Bibliotheque.Fiche e, Action<Texture2D> done)
        {
            var c = new Coin("Portrait", 256, 256, new Vector3(-32, 26), 1, 0.45f);
            var a = c.Person(null);
            var job = a.Use(path);
            while (!job.IsCompleted) yield return null;
            if (job.Result != "") { c.Free(); yield break; }
            a.Preview = "neutral";
            a.GazeAt = Rep.V(c.Root.position) + new Vector3(0, a.Body.Height * 0.9f, 6);
            // Quelques images pour que les cheveux retombent.
            for (int i = 0; i < 14; i++) yield return null;
            float size = a.Body.HeadBox().size.y, mid = a.Body.Bone("Head").position.y - c.Root.position.y + size * 0.5f;
            c.Cam.orthographic = true;
            c.Cam.orthographicSize = size * 0.71f;
            c.Look(new Vector3(size * 0.55f, mid + size * 0.04f, 4), new Vector3(0, mid - size * 0.1f, 0));
            c.Cam.Render();
            var pic = Read(c.Image, 256, 256);
            c.Free();
            if (e != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Bibliotheque.ThumbPath(e)));
                File.WriteAllBytes(Bibliotheque.ThumbPath(e), pic.EncodeToPNG());
            }
            done(pic);
        }

        public static Texture2D Read(RenderTexture from, int w, int h)
        {
            var small = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(from, small);
            var was = RenderTexture.active;
            RenderTexture.active = small;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(small);
            return t;
        }

        public static Transform Host => _me.transform;
    }

    /// Scène vivante du Studio : rotation libre à 360°, zoom, éclairage doux. Tout se fait à la souris.
    public class Scene : VisualElement
    {
        const float Near = 0.55f, Far = 2.6f;
        public readonly Avatar3D Avatar;
        public bool Spin;
        readonly Apercu.Coin _c;
        readonly MeshRenderer _stool;
        float _yaw = 0.3f, _goal = 0.3f, _tilt = 0.1f, _size = 2, _sizeGoal = 2, _last;
        bool _drag, _gone;

        public Scene(float w, float h)
        {
            this.Size(w, h);
            style.flexShrink = 0;
            _c = new Apercu.Coin("Studio", (int)(w * 1.6f), (int)(h * 1.6f), new Vector3(-38, 28), 1, 0.4f);
            style.backgroundImage = Background.FromRenderTexture(_c.Image);
            var g = new Forme();
            g.Drum("cloth", new Vector3(0, -0.05f, 0), 0.62f, 0.05f, Catalogue.Col("ffd9b8"), null, 48);
            var (m, mats) = g.Build();
            Formes.Show(_c.Root, "Sol", m, true, mats);
            g = new Forme();
            g.Drum("cloth", new Vector3(0, 0, -0.02f), 0.19f, 0.38f, Catalogue.Col("3d8f88"), null, 32, 0.21f);
            (m, mats) = g.Build();
            _stool = Formes.Show(_c.Root, "Tabouret", m, true, mats);
            _stool.gameObject.SetActive(false);
            Avatar = _c.Person(null);
            Avatar.Face(0, true);
            _c.Cam.enabled = true;
            RegisterCallback<PointerDownEvent>(e => { _drag = true; this.CapturePointer(e.pointerId); e.StopPropagation(); });
            RegisterCallback<PointerUpEvent>(e => { _drag = false; this.ReleasePointer(e.pointerId); });
            RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!_drag) return;
                _goal -= e.deltaPosition.x * 0.012f;
                _tilt = Mathf.Clamp(_tilt + e.deltaPosition.y * 0.006f, -0.25f, 1.1f);
            });
            RegisterCallback<WheelEvent>(e => { Zoom(e.delta.y > 0 ? 1 : -1); e.StopPropagation(); });
            RegisterCallback<DetachFromPanelEvent>(_ => Free());
            schedule.Execute(Step).Every(0);
            _last = Time.unscaledTime;
            Step();
        }

        void Free()
        {
            if (_gone) return;
            _gone = true;
            _c.Free();
        }

        public void Turn(int step) => _goal += step * Mathf.PI * 0.25f;
        public void Zoom(int step) => _sizeGoal = Mathf.Clamp(_sizeGoal * Mathf.Pow(1.18f, step), Near, Far);

        public void Center()
        {
            _yaw = Mathf.Repeat(_yaw + Mathf.PI, 2 * Mathf.PI) - Mathf.PI;
            _goal = 0.3f;
            _tilt = 0.1f;
            _sizeGoal = 2;
        }

        /// Cadrage rapide de l'aperçu 3D pour l'éditeur : visage, buste ou corps entier.
        public void Focus(string mode)
        {
            _yaw = Mathf.Repeat(_yaw + Mathf.PI, 2 * Mathf.PI) - Mathf.PI;
            if (mode == "face") { _sizeGoal = 0.64f; _goal = 0.12f; _tilt = 0.04f; }
            else if (mode == "bust") { _sizeGoal = 0.95f; _goal = 0.25f; _tilt = 0.08f; }
            else { _sizeGoal = Mathf.Max(2f, (Avatar.Body?.Height ?? 1.6f) * 1.3f); _goal = 0.3f; _tilt = 0.1f; }
        }

        /// Pose ou expression jouée dans l'aperçu.
        public void Act(string id)
        {
            Avatar.Speed = id == "walk" ? 1 : id == "run" ? 2 : 0;
            bool dance = id.StartsWith("dance");
            Avatar.Pose = id == "sit" ? id : dance ? "dance" : "";
            Avatar.Dance = dance && id.Length > 6 ? id.Substring(6) : "";
            _stool.gameObject.SetActive(id == "sit" && (Avatar.Look?.S("chair") ?? "") == "");
            if (id == "") Avatar.StopEmote();
            else if (id != "walk" && id != "run" && id != "sit" && !dance) Avatar.Play(id);
        }

        /// Image de l'aperçu, pour la vignette d'une tenue.
        public byte[] Photo() => Apercu.Read(_c.Image, _c.Image.width * 256 / _c.Image.height, 256).EncodeToPNG();

        void Step()
        {
            if (_gone) return;
            float delta = Mathf.Min(Time.unscaledTime - _last, 0.1f);
            _last = Time.unscaledTime;
            if (Spin && !_drag) _goal += delta * 0.6f;
            float k = Reglages.Calm ? 1 : 1 - Mathf.Exp(-delta * 10);
            _yaw = Mathf.Lerp(_yaw, _goal, k);
            _size = Mathf.Lerp(_size, _sizeGoal, k);
            // De près, la caméra monte vers le visage (en tenant compte de la taille modifiée ou de la position assise en fauteuil).
            float top = Avatar.Rolling ? Avatar.BodyHeight : (Avatar.Body?.Height ?? 1.6f);
            float faceY = Avatar.Body?.HeadBox().center.y ?? top * 0.87f;
            float focus = Mathf.Lerp(faceY, top * 0.5f, Calc.Step(Near, 1.7f, _size));
            float dist = _size * 0.5f / Mathf.Tan(_c.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var dir = new Vector3(Mathf.Sin(_yaw) * Mathf.Cos(_tilt), Mathf.Sin(_tilt), Mathf.Cos(_yaw) * Mathf.Cos(_tilt));
            _c.Look(new Vector3(0, focus, 0) + dir * dist, new Vector3(0, focus, 0));
            Avatar.GazeAt = Rep.V(_c.Cam.transform.position);
            if (_stool != null) _stool.gameObject.SetActive(Avatar.Pose == "sit" && !Avatar.Rolling);
        }
    }
}
