using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;

namespace Yam
{
    /// Une capture faite par YAM Camera. Aucune autre image ne peut entrer dans les albums ni dans les publications.
    public class Capture
    {
        public readonly Texture2D Image;
        /// Numéro donné par le serveur une fois la photo dans YAMIN.
        public string Id = "";
        /// Déjà rangée dans l'album de cet appareil.
        public bool Kept;
        public readonly DateTime When = DateTime.Now;
        public string Name => When.ToString("'YAM-World-'yyyy-MM-dd-HH-mm-ss");

        Capture(Texture2D image) => Image = image;
        public void Free() { if (Image != null) UnityEngine.Object.Destroy(Image); }

        /// Photographie la scène 3D seule : l'interface n'est jamais dessinée dans cette image. `part` : zone choisie, de 0 à 1 depuis le bas à gauche.
        /// Agrandit les petits écrans, réduit les très grands : la photo fait de 1600 à 2560 points, 1920 sur un appareil léger.
        public static float Scale(float side, bool light) => Mathf.Clamp(side, 1600, light ? 1920 : 2560) / side;

        public static Capture Take(Camera cam, Rect part)
        {
            float k = Scale(Mathf.Max(Screen.width, Screen.height), Appareil.Leger);
            int w = Mathf.RoundToInt(Screen.width * k), h = Mathf.RoundToInt(Screen.height * k);
            var to = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = Appareil.Leger ? 2 : 4, name = "Photo" };
            var (was, active) = (cam.targetTexture, RenderTexture.active);
            cam.targetTexture = to;
            cam.Render();
            cam.targetTexture = was;
            int x = Mathf.Clamp(Mathf.RoundToInt(part.x * w), 0, w - 1), y = Mathf.Clamp(Mathf.RoundToInt(part.y * h), 0, h - 1);
            int wide = Mathf.Clamp(Mathf.RoundToInt(part.width * w), 1, w - x), tall = Mathf.Clamp(Mathf.RoundToInt(part.height * h), 1, h - y);
            var t = new Texture2D(wide, tall, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, name = "Photo" };
            RenderTexture.active = to;
            t.ReadPixels(new Rect(x, y, wide, tall), 0, 0);
            t.Apply();
            RenderTexture.active = active;
            to.Release();
            UnityEngine.Object.Destroy(to);
            return new Capture(t);
        }

        const int Side = 1600, Most = 400 * 1024 - 1024;

        /// Version légère pour YAMIN : 1600 points au plus, et le poids accepté par le serveur.
        public byte[] Light()
        {
            float k = Mathf.Min(1, Side / (float)Mathf.Max(Image.width, Image.height));
            var t = Image;
            if (k < 1)
            {
                var small = RenderTexture.GetTemporary(Mathf.RoundToInt(Image.width * k), Mathf.RoundToInt(Image.height * k), 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(Image, small);
                var was = RenderTexture.active;
                RenderTexture.active = small;
                t = new Texture2D(small.width, small.height, TextureFormat.RGB24, false);
                t.ReadPixels(new Rect(0, 0, small.width, small.height), 0, 0);
                t.Apply();
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(small);
            }
            byte[] jpg = null;
            foreach (int q in new[] { 84, 74, 62, 48, 34, 20 }) if ((jpg = t.EncodeToJPG(q)).Length <= Most) break;
            if (t != Image) UnityEngine.Object.Destroy(t);
            return jpg;
        }
    }

    /// Photos : celles du compte YAMIN, et l'album de cet appareil pour le jeu hors ligne.
    public static class Photos
    {
        public const int Place = 60;
        static string Folder => Path.Combine(Reglages.Folder, "photos");
        static readonly LinkedList<(string id, byte[] data)> _seen = new LinkedList<(string, byte[])>();
        static readonly Dictionary<string, Task<byte[]>> _coming = new Dictionary<string, Task<byte[]>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Forget() { _seen.Clear(); _coming.Clear(); }

        /// Envoie une capture dans YAMIN. Rend "" ou la phrase à montrer.
        public static async Task<string> Send(Capture c)
        {
            if (c.Id != "") return "";
            var pass = await Partie.Act("yamin_billet");
            if (!pass.B("ok")) return "Photo non enregistrée.";
            var data = c.Light();
            using var web = new UnityWebRequest(Compte.Server + "/api/photo", "POST", new DownloadHandlerBuffer(), new UploadHandlerRaw(data));
            web.SetRequestHeader("Content-Type", "image/jpeg");
            web.SetRequestHeader("Authorization", "Bearer " + Compte.Token);
            web.SetRequestHeader("X-Yam-Billet", pass.O("data").S("billet"));
            web.timeout = 40;
            await web.SendWebRequest();
            var r = Json.Parse(web.downloadHandler.text) as Obj;
            if (r == null || !r.B("ok")) return r?.S("erreur", "Photo non enregistrée.") ?? "Le serveur ne répond pas. Votre photo est toujours là : réessayez.";
            c.Id = r.S("photo");
            Remember(c.Id, data);
            return "";
        }

        static void Remember(string id, byte[] data)
        {
            _seen.AddFirst((id, data));
            long sum = 0;
            for (var n = _seen.First; n != null; n = n.Next) if ((sum += n.Value.data.Length) > 12 << 20) { while (_seen.Last != n) _seen.RemoveLast(); break; }
        }

        /// Octets d'une photo de YAMIN, null si elle n'est plus visible.
        public static Task<byte[]> Get(string id)
        {
            foreach (var s in _seen) if (s.id == id) return Task.FromResult(s.data);
            return _coming.TryGetValue(id, out var t) ? t : _coming[id] = Load(id);
        }

        static async Task<byte[]> Load(string id)
        {
            try
            {
                using var web = UnityWebRequest.Get(Compte.Server + "/api/photo/" + id);
                web.SetRequestHeader("Authorization", "Bearer " + Compte.Token);
                web.timeout = 30;
                await web.SendWebRequest();
                if (web.result != UnityWebRequest.Result.Success) return null;
                Remember(id, web.downloadHandler.data);
                return web.downloadHandler.data;
            }
            finally { _coming.Remove(id); }
        }

        // --- Album de cet appareil ---

        public static List<string> Local() => Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.jpg").OrderByDescending(f => f, StringComparer.Ordinal).ToList() : new List<string>();

        public static string Keep(Capture c)
        {
            if (c.Kept) return "";
            if (Local().Count >= Place) return $"L'album de cet appareil est plein : {Place} photos au plus. Effacez-en une.";
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(Path.Combine(Folder, c.Name + ".jpg"), c.Light());
                Navigateur.Keep();
                c.Kept = true;
                return "";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return "La photo n'a pas pu être enregistrée sur cet appareil."; }
        }

        public static void Drop(string file)
        {
            try { File.Delete(file); Navigateur.Keep(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Partie.Say("Cette photo n'a pas pu être effacée.", "error"); }
        }
    }

    /// Image de photo : ses données ne sont demandées qu'une fois visible, et sa mémoire est rendue dès qu'elle quitte l'écran.
    public class Photo : VisualElement
    {
        Texture2D _t;
        bool _asked;

        public Photo(string id, float w, float h) : this(w, h) => Load(() => Photos.Get(id));

        public static Photo FromFile(string file, float w, float h)
        {
            var p = new Photo(w, h);
            p.Load(() => Task.FromResult(File.Exists(file) ? File.ReadAllBytes(file) : null));
            return p;
        }

        Photo(float w, float h)
        {
            this.Size(w, h).Ghost();
            style.flexShrink = 0;
            style.backgroundColor = new Color(0, 0, 0, 0.12f);
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 14;
            style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            RegisterCallback<DetachFromPanelEvent>(_ => { if (_t != null) UnityEngine.Object.Destroy(_t); _t = null; });
        }

        public bool Ready => _t != null;

        void Load(Func<Task<byte[]>> from)
        {
            IVisualElementScheduledItem job = null;
            job = schedule.Execute(async () =>
            {
                if (_asked || panel == null) return;
                var view = GetFirstAncestorOfType<ScrollView>()?.contentViewport.worldBound ?? panel.visualTree.worldBound;
                view.yMax += 200;
                if (worldBound.width < 1 || !view.Overlaps(worldBound)) return;
                _asked = true;
                job.Pause();
                var data = await from();
                if (panel == null) return;
                var t = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
                if (data == null || !t.LoadImage(data, true)) { UnityEngine.Object.Destroy(t); Add(Ui.Para("Photo indisponible", 14)); return; }
                _t = t;
                style.backgroundImage = t;
            }).Every(120);
        }
    }

    /// Cadre de photo que l'on déplace au doigt ou à la souris, et que l'on agrandit par ses coins.
    public class Cadre : VisualElement
    {
        const float Grip = 48;
        static float Small => Fenetre.Low ? 110 : 150;
        readonly VisualElement[] _veil = new VisualElement[4], _grip = new VisualElement[4];
        readonly VisualElement _box = new VisualElement();
        Rect _r;
        /// Largeur sur hauteur, 0 si elle est libre.
        public float Ratio { get; private set; }
        public Rect Zone => _r;
        float _above, _under;
        bool _moved;

        /// Place libre entre les barres : les coins restent toujours sous le doigt.
        Rect Free => new Rect(0, _above, layout.width, Mathf.Max(Small, layout.height - _above - _under));

        public void Between(float above, float under)
        {
            if (float.IsNaN(above + under) || Mathf.Abs(above - _above) + Mathf.Abs(under - _under) < 0.5f) return;
            (_above, _under) = (above, under);
            if (!_moved) _r = default; // pas encore touché : il se place au milieu de la zone libre
            Shape(Ratio);
        }

        public Cadre()
        {
            this.Stretch().Ghost();
            for (int i = 0; i < 4; i++)
            {
                _veil[i] = new VisualElement().Ghost();
                _veil[i].style.position = Position.Absolute;
                _veil[i].style.backgroundColor = new Color(0, 0, 0, 0.45f);
                Add(_veil[i]);
            }
            _box.style.position = Position.Absolute;
            _box.name = "Déplacer le cadre";
            _box.generateVisualContent += Draw;
            Add(_box);
            Drag(_box, (from, d) => Put(new Rect(from.position + d, from.size), false));
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                var g = _grip[i] = new VisualElement { name = "Coin " + (i + 1) }.Size(Grip, Grip);
                g.style.position = Position.Absolute;
                g.generateVisualContent += c =>
                {
                    var p = c.painter2D;
                    p.fillColor = Color.white;
                    p.strokeColor = Ui.T.Accent;
                    p.lineWidth = 3;
                    p.BeginPath();
                    p.Arc(new Vector2(Grip, Grip) * 0.5f, 10, 0, 360);
                    p.Fill();
                    p.Stroke();
                };
                Drag(g, (from, d) => Corner(k, from, d));
                Add(g);
            }
            RegisterCallback<GeometryChangedEvent>(_ => { if (_r.width < 1) Shape(0); else Put(_r, false); });
        }

        static void Drag(VisualElement e, Action<Rect, Vector2> moved)
        {
            Vector2 start = default;
            Rect from = default;
            int id = -1;
            Cadre Me() => e.GetFirstAncestorOfType<Cadre>();
            e.RegisterCallback<PointerDownEvent>(v => { if (id >= 0) return; id = v.pointerId; start = v.position; from = Me()._r; Me()._moved = true; e.CapturePointer(id); v.StopPropagation(); });
            e.RegisterCallback<PointerMoveEvent>(v => { if (v.pointerId == id) moved(from, (Vector2)v.position - start); });
            e.RegisterCallback<PointerUpEvent>(v => { if (v.pointerId != id) return; e.ReleasePointer(id); id = -1; });
            e.RegisterCallback<PointerCaptureOutEvent>(_ => id = -1);
        }

        void Corner(int k, Rect from, Vector2 d)
        {
            bool right = k % 2 == 1, low = k > 1;
            var hold = new Vector2(right ? from.xMin : from.xMax, low ? from.yMin : from.yMax);
            var size = new Vector2(from.width + (right ? d.x : -d.x), from.height + (low ? d.y : -d.y));
            var free = Free;
            var room = new Vector2(right ? free.xMax - hold.x : hold.x - free.xMin, low ? free.yMax - hold.y : hold.y - free.yMin);
            size = Fit(size, room);
            Put(new Rect(right ? hold.x : hold.x - size.x, low ? hold.y : hold.y - size.y, size.x, size.y), true);
        }

        /// Taille permise : ni trop petite pour une photo, ni plus grande que la place, ni plus de quatre fois plus longue que large.
        Vector2 Fit(Vector2 s, Vector2 room)
        {
            s = Vector2.Min(Vector2.Max(s, Vector2.one * Small), room);
            if (Ratio > 0)
            {
                float w = Mathf.Min(Mathf.Max(s.x, s.y * Ratio), room.x, room.y * Ratio);
                return new Vector2(w, w / Ratio);
            }
            return new Vector2(Mathf.Min(s.x, s.y * 3.9f), Mathf.Min(s.y, s.x * 3.9f));
        }

        /// Format choisi. 0 : libre.
        public void Shape(float ratio)
        {
            Ratio = ratio;
            if (float.IsNaN(layout.width) || layout.width < 1) return;
            var free = Free;
            float h = free.height * 0.72f;
            var size = Fit(ratio > 0 ? new Vector2(h * ratio, h) : _r.width > 1 ? _r.size : new Vector2(free.width * 0.62f, h), new Vector2(free.width - 40, free.height));
            var mid = _r.width > 1 ? _r.center : free.center;
            Put(new Rect(mid - size * 0.5f, size), false);
        }

        public void Grow(float k)
        {
            var size = Fit(_r.size * k, Free.size);
            Put(new Rect(_r.center - size * 0.5f, size), false);
        }

        public void Put(Rect r, bool exact)
        {
            var all = layout.size;
            if (float.IsNaN(all.x) || all.x < 1) return;
            var free = Free;
            if (!exact) r.size = Vector2.Min(r.size, free.size);
            r.x = Mathf.Clamp(r.x, 0, all.x - r.width);
            r.y = Mathf.Clamp(r.y, free.yMin, Mathf.Max(free.yMin, free.yMax - r.height));
            _r = r;
            void At(VisualElement e, float x, float y, float w, float h) { (e.style.left, e.style.top, e.style.width, e.style.height) = (x, y, w, h); }
            At(_veil[0], 0, 0, all.x, r.yMin);
            At(_veil[1], 0, r.yMax, all.x, all.y - r.yMax);
            At(_veil[2], 0, r.yMin, r.xMin, r.height);
            At(_veil[3], r.xMax, r.yMin, all.x - r.xMax, r.height);
            At(_box, r.x, r.y, r.width, r.height);
            for (int i = 0; i < 4; i++) At(_grip[i], (i % 2 == 0 ? r.xMin : r.xMax) - Grip * 0.5f, (i < 2 ? r.yMin : r.yMax) - Grip * 0.5f, Grip, Grip);
            _box.MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext c)
        {
            float w = _box.contentRect.width, h = _box.contentRect.height;
            var p = c.painter2D;
            void Line(float x, float y, float x2, float y2) { p.BeginPath(); p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x2, y2)); p.Stroke(); }
            p.strokeColor = new Color(1, 1, 1, 0.35f);
            p.lineWidth = 1;
            for (int i = 1; i < 3; i++) { Line(w * i / 3, 0, w * i / 3, h); Line(0, h * i / 3, w, h * i / 3); }
            p.strokeColor = Color.white;
            p.lineWidth = 3;
            p.BeginPath();
            p.MoveTo(Vector2.zero); p.LineTo(new Vector2(w, 0)); p.LineTo(new Vector2(w, h)); p.LineTo(new Vector2(0, h));
            p.ClosePath();
            p.Stroke();
        }
    }

    /// YAM Camera : le mode photo du monde 3D, puis l'aperçu et ses trois choix.
    public partial class Hud
    {
        VisualElement _photo;
        Cadre _frame;
        Capture _shot;
        public bool Shooting => _photo != null;
        /// Dernière capture, tant que son aperçu est ouvert.
        public Capture Shot => _shot;
        public Cadre Frame => _frame;

        /// « Photo en plein écran », gardé pour chaque joueur de cet appareil.
        public static bool FullPhoto { get => Reglages.Mine("photo_plein", true); set => Reglages.SetMine("photo_plein", value); }

        public void CameraMode()
        {
            if (Shooting || Partie.Profile.S("name") == "") return;
            if (World.Driven != null || World.Aboard) { Toast("Descendez du véhicule pour prendre une photo."); return; }
            if (World.Editing) StopEdit();
            CloseWindow();
            Toggle("");
            World.Posing = true;
            BuildPhoto();
        }

        void BuildPhoto()
        {
            _photo?.RemoveFromHierarchy();
            _photo = new VisualElement().Stretch().Ghost();
            _photo.name = "yam camera";
            // Le cadre couvre l'écran entier, encoches comprises, comme l'image.
            _frame = FullPhoto ? null : new Cadre();
            if (_frame != null)
            {
                (_frame.style.left, _frame.style.right, _frame.style.top, _frame.style.bottom) = (-Marge.x, -Marge.y, -Marge.z, -Marge.w);
                _photo.Add(_frame);
            }
            float gap = Appareil.Mobile ? 3 : 6;
            var take = Ui.Button("Prendre une photo", TakePhoto, true);
            take.style.minHeight = 48;
            var views = Ui.Row(gap,
                Ui.IconButton("turn_left", "Tourner la vue à gauche", () => World.Rig.Rotate(-15)), Ui.IconButton("turn_right", "Tourner la vue à droite", () => World.Rig.Rotate(15)),
                Ui.IconButton("up", "Vue plus haute", () => World.Rig.Tilt(6)), Ui.IconButton("down", "Vue plus basse", () => World.Rig.Tilt(-6)),
                Ui.IconButton("plus", "Zoomer", () => World.Rig.Zoom(1.15f)), Ui.IconButton("minus", "Dézoomer", () => World.Rig.Zoom(1 / 1.15f)),
                Ui.IconButton("center", "Recentrer la vue", () => World.Rig.Recenter()),
                Ui.IconButton("camera", "Changer de caméra", () => Reglages.Put("camera", Reglages.S("camera") == "third" ? "iso" : "third")));
            var bar = new Verre(views, 30, 9);
            var act = new Verre(Ui.Row(gap, take, Ui.IconButton("gear", "Réglages de YAM Camera", () => SettingsWindow(6)), Ui.IconButton("close", "Quitter YAM Camera", EndCamera, "", 20)), 30, 9);
            var low = new VisualElement().Ghost();
            low.style.position = Position.Absolute;
            (low.style.left, low.style.right, low.style.bottom) = (0, 0, 12);
            low.style.flexDirection = FlexDirection.Row;
            low.style.flexWrap = Wrap.Wrap;
            low.style.justifyContent = Justify.Center;
            bar.style.marginRight = 8;
            low.Add(bar);
            low.Add(act);
            _photo.Add(low);
            if (_frame != null)
            {
                var shapes = new Verre(Ui.Row(6, Ui.Segments(new[] { (0f, "Libre"), (16 / 9f, "16:9"), (4 / 3f, "4:3"), (1f, "Carré"), (3 / 4f, "3:4") }, 0f, _frame.Shape, 40).Ghost(),
                    Ui.IconButton("minus", "Réduire le cadre", () => _frame.Grow(1 / 1.12f)), Ui.IconButton("plus", "Agrandir le cadre", () => _frame.Grow(1.12f))), 26, 8);
                var high = new VisualElement().Ghost();
                high.style.position = Position.Absolute;
                (high.style.left, high.style.right, high.style.top) = (0, 0, 12);
                high.style.alignItems = Align.Center;
                high.Add(shapes);
                _photo.Add(high);
                void Fit(GeometryChangedEvent _) => _frame?.Between(high.layout.yMax + Marge.z + 8, _photo.layout.height - low.layout.yMin + Marge.w + 8);
                high.RegisterCallback<GeometryChangedEvent>(Fit);
                low.RegisterCallback<GeometryChangedEvent>(Fit);
            }
            _windows.parent.Insert(_windows.parent.IndexOf(_windows), _photo);
            (_photo.style.left, _photo.style.right, _photo.style.top, _photo.style.bottom) = (Marge.x, Marge.y, Marge.z, Marge.w);
            _hud.Show(false);
            _names.Show(false);
        }

        public void EndCamera()
        {
            if (!Shooting) return;
            _photo.RemoveFromHierarchy();
            _photo = null;
            _frame = null;
            World.Posing = false;
            OnProfile();
        }

        void TakePhoto()
        {
            var r = new Rect(0, 0, 1, 1);
            if (_frame != null)
            {
                var z = _frame.Zone;
                r = new Rect(z.x / Full.x, 1 - z.yMax / Full.y, z.width / Full.x, z.height / Full.y);
            }
            _shot?.Free();
            _shot = Capture.Take(World.Rig.Cam, r);
            // Seule une mission « photo » en cours s'y intéresse ; l'autorité vérifie le lieu.
            if (Yvip.Doing("photo")) _ = Partie.Act("mission_photo", null, true);
            Sons.Play("pop");
            PhotoWindow();
        }

        /// Aperçu, puis les trois choix.
        void PhotoWindow()
        {
            var shot = _shot;
            var w = ShowWindow("Votre photo", 760);
            w.Closed += () => { if (_shot == shot) { shot.Free(); _shot = null; } };
            float high = Mathf.Max(120, Mathf.Min(400, View.y - (Fenetre.Low ? 176 : 300))), wide = Mathf.Min(700, View.x - 80), k = Mathf.Min(wide / shot.Image.width, high / shot.Image.height);
            var pic = Ui.Picture(shot.Image, shot.Image.width * k, shot.Image.height * k);
            pic.name = "aperçu de la photo";
            var say = Ui.Para("", 15, "mal").Class("centre");
            say.Show(false);
            void Tell(string t, bool good) { say.text = t; say.Show(t != ""); say.EnableInClassList("bon", good); say.EnableInClassList("mal", !good); }
            Button album = null, device = null, post = null;
            void Busy(bool on) { foreach (var b in new[] { album, device, post }) b.SetEnabled(!on); }
            async Task Do(Func<Task<string>> job, string done)
            {
                Busy(true);
                Tell("Un instant…", true);
                string bad;
                try { bad = await job(); }
                finally { Busy(false); }
                Tell(bad == "" ? done : bad, bad == "");
            }
            album = Ui.Button("Mes albums", async () =>
            {
                if (Partie.Offline) { await Do(() => Task.FromResult(Photos.Keep(shot)), "Photo rangée dans l'album de cet appareil."); return; }
                await Do(() => Photos.Send(shot), "Photo rangée dans vos albums YAMIN.");
            });
            device = Ui.Button("Mon appareil", async () => await Do(() => Appareil.Garder(shot.Name + ".png", shot.Image.EncodeToPNG()), Appareil.Lieu));
            post = Ui.Button("Publier", async () =>
            {
                if (Partie.Offline) { Tell("Publier demande un compte en ligne. Hors ligne, gardez la photo dans vos albums ou sur votre appareil.", false); return; }
                await Do(() => Photos.Send(shot), "");
                if (shot.Id == "" || Window != w) return;
                EndCamera();
                YaminWindow("publier", shot.Id);
            }, true);
            foreach (var b in new[] { album, device, post }) { b.style.minHeight = 46; b.style.minWidth = 130; }
            var acts = Ui.Flow(8, album, device, post, Ui.Button("Reprendre", CloseWindow));
            acts.style.justifyContent = Justify.Center;
            w.Body.Put(pic, acts, say);
        }

        void CameraTab(Pile body)
        {
            var state = Ui.Label(FullPhoto ? "ON" : "OFF", 15, 700).Size(38);
            var help = Ui.Para("Activé : « Prendre une photo » capture aussitôt toute la scène 3D. Désactivé : un cadre apparaît, vous le déplacez et changez sa taille, et seule la zone du cadre est photographiée. L'interface du jeu n'apparaît jamais sur la photo.", 15, "").Class("fond");
            help.name = "aide photo";
            help.Show(false);
            body.Put(Ui.Row(10, Ui.Label("Photo en plein écran", 16, 700), Ui.IconButton("help", "Aide : Photo en plein écran", () => help.Show(!help.Shown()), "", 22), Ui.Spacer(), state,
                    new Bascule(FullPhoto, on => { FullPhoto = on; state.text = on ? "ON" : "OFF"; }) { name = "Photo en plein écran" }), help,
                Ui.Para("Après chaque photo : « Mes albums » la range dans YAMIN, « Mon appareil » l'enregistre au format PNG, « Publier » la partage sur le fil YAMIN."),
                Ui.Para("Seules les photos prises ici, dans YAM World, entrent dans vos albums et vos publications. Aucune image extérieure ne peut être importée.", 14),
                Ui.Button("Ouvrir YAM Camera", () => { CloseWindow(); EndCamera(); CameraMode(); }, true));
        }
    }
}
