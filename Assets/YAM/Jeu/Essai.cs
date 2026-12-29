using UnityEngine.UIElements;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Essai automatique du jeu réel : --essai=dossier --save=dossier. Prend des images et vérifie les déplacements.
    /// N'utilise jamais la partie du joueur : refuse de démarrer sans --save.
    public class Essai : MonoBehaviour
    {
        int _fails, _count, _errors;
        string _dir;

        void Check(bool ok, string label)
        {
            _count++;
            if (ok) return;
            _fails++;
            Debug.LogError("ÉCHEC : " + label);
        }

        IEnumerator Start()
        {
            Folder = _dir = Options.Get("essai");
            if (!Options.Has("save")) { Debug.LogError("Essai refusé sans --save"); Application.Quit(2); yield break; }
            Directory.CreateDirectory(_dir);
            Application.logMessageReceived += (text, stack, type) => { if (type == LogType.Exception || type == LogType.Error && !text.StartsWith("ÉCHEC")) _errors++; };
            if (Options.Get("ui") != "creation" && Options.Get("ui") != "intro" && Partie.Profile.S("name") == "") _ = Partie.Act("create_profile", new Obj { ["name"] = "Essai", ["look"] = Catalogue.DefaultLook() });
            if (Options.Get("ui") == "texte") { yield return new Pause(1); yield return Shot("texte"); if (Ui.Font() == null) Debug.Log("YAM police : intégrée"); }
            else if (Options.Get("ui") == "oui") yield return Interface();
            else if (Options.Has("ui")) yield return new EssaiInterface(Check, Shot).Run(Options.Get("ui"));
            else if (Options.Has("avatars")) yield return Avatars();
            else
            {
                yield return Lieux();
                yield return Marche();
            }
            if (Options.Has("refs")) yield return Refs();
            Check(_errors == 0, $"{_errors} erreur(s) pendant l'essai");
            if (Fond.Web) Debug.Log($"YAM mesure : {Fond.Jobs} travaux, {Fond.Took:0.0} s en tout, {Fond.Longest * 1000:0} ms au plus, {Fichiers.Received / 1e6:0.0} Mo reçus");
            Debug.Log($"YAM essai : {_count} vérifications, {_fails} échec(s)");
            Application.Quit(_fails > 0 ? 1 : 0);
        }

        public static string Folder = "";

        IEnumerator Shot(string name)
        {
            yield return new WaitForSeconds(0.6f);
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), t.EncodeToPNG());
            if (Options.Has("ui")) Readable(t, name);
            Destroy(t);
        }

        /// Le texte est-il vraiment dessiné ? On mesure le contraste à l'endroit d'une légende du menu ou d'un titre.
        void Readable(Texture2D t, string name)
        {
            bool Shown(VisualElement e) { for (var p = e; p != null; p = p.parent) if (p.resolvedStyle.display == DisplayStyle.None) return false; return e.worldBound.width > 8; }
            var labels = Jeu.Ecran.Bars.SelectMany(b => b.Query<Label>().ToList()).ToList();
            if (Jeu.Ecran.Window != null) labels.AddRange(Jeu.Ecran.Window.Query<Label>().ToList());
            var label = labels.FirstOrDefault(l => l.text.Length > 3 && l.worldBound.y >= 0 && Shown(l) && (l.panel.Pick(l.worldBound.center) is VisualElement hit) && (hit == l || hit.Contains(l) || Jeu.Ecran.Window == null));
            if (label == null) return;
            var r = label.worldBound;
            float k = Screen.width / Hud.Full.x, min = 1, max = 0;
            for (int x = (int)(r.xMin * k); x < r.xMax * k; x++)
                for (int y = (int)(r.yMin * k); y < r.yMax * k; y++)
                {
                    if (x < 0 || y < 0 || x >= t.width || y >= t.height) continue;
                    float g = t.GetPixel(x, t.height - 1 - y).grayscale;
                    (min, max) = (Mathf.Min(min, g), Mathf.Max(max, g));
                }
            Check(max - min > 0.15f, $"texte lisible ({name}) : « {label.text} », contraste {max - min:0.00}");
        }

        /// Ouvre chaque fenêtre, en clair puis en sombre.
        IEnumerator Interface()
        {
            Reglages.Put("daytime", "jour");
            yield return new WaitForSeconds(2);
            yield return Shot("hud");
            foreach (var w in new[] { "map", "wardrobe", "studio", "shop", "games", "events", "safety" })
            {
                Jeu.Ecran.Open(w);
                yield return new WaitForSeconds(1.5f);
                Check(Jeu.Ecran.Window != null, "fenêtre : " + w);
                yield return Shot(w);
                Jeu.Ecran.CloseWindow();
            }
            Reglages.Put("theme", "sombre");
            Jeu.Ecran.SettingsWindow(1);
            yield return Shot("sombre");
        }

        IEnumerator Lieux()
        {
            foreach (var id in new[] { "plaza", "cafe", "garden", "home", "city" })
            {
                _ = Partie.Act("travel", new Obj { ["room"] = id }, true);
                yield return null;
                Check(Partie.Room.S("id") == (id == "home" ? "home:local" : id), "voyage : " + id);
                Check(Jeu.Vue.Place.Furniture.Count == Partie.Room.L("items").Count, "meubles : " + id);
                yield return Shot(id);
                int frames = 0;
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 1.5f) { frames++; yield return null; }
                Debug.Log($"YAM mesure {id} : {frames / 1.5f:0} images/s ({SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {Screen.width}x{Screen.height}, niveau {Qualite.Rank})");
            }
        }

        /// Planche d'avatars : tenues variées, puis les mêmes dans toutes les poses.
        IEnumerator Avatars()
        {
            _ = Partie.Act("travel", new Obj { ["room"] = "garden" }, true);
            Reglages.Put("daytime", "jour");
            foreach (var q in Jeu.Vue.People.Values) q.gameObject.SetActive(false);
            Jeu.Vue.enabled = false;
            foreach (var f in Jeu.Vue.Place.Furniture.Values) f.gameObject.SetActive(false);
            var cam = Jeu.Vue.Rig.Cam.transform;
            var mid = Rep.Tile(new Vector2Int(8, 8));
            var all = new List<Avatar3D>();
            var looks = new List<object>();
            var bases = Catalogue.Wear.Where(e => ((Obj)e.Value).S("slot") == "base").Select(e => e.Key).ToList();
            float t0 = Time.realtimeSinceStartup;
            for (int i = 0; i < 12; i++)
            {
                var o = new GameObject("Mannequin " + i) { layer = Couche.Person };
                o.transform.position = mid + Rep.V((i % 6 - 2.5f) * 0.95f, 0, i / 6 * -1.3f);
                var a = o.AddComponent<Avatar3D>();
                var look = Catalogue.RandomLook(new System.Random(40 + i));
                look["base"] = bases[i % bases.Count];
                if (i % 4 == 3) look["chair"] = new[] { "chair_ville", "chair_sport", "chair_electrique" }[i / 4];
                else look["chair"] = "";
                a.SetLook(look);
                looks.Add(look);
                all.Add(a);
            }
            File.WriteAllText(Path.Combine(_dir, "tenues.json"), Json.Write(new Obj { ["fov"] = (double)Jeu.Vue.Rig.Cam.fieldOfView, ["looks"] = looks }));
            for (float t = 0; t < 40 && !all.All(a => a.Ready); t += Time.unscaledDeltaTime) yield return null;
            Check(all.All(a => a.Ready), $"{all.Count(a => a.Ready)} avatars habillés sur 12");
            Debug.Log($"YAM mesure : 12 avatars habillés en {Time.realtimeSinceStartup - t0:0.0} s");
            foreach (var a in all.Where(a => a.Ready))
            {
                Check(Penderie.Decent(a.Body.Worn), "avatar couvert : " + a.name);
                Check(a.Body.Height > 1.3f && a.Body.Height < 1.95f, $"taille {a.Body.Height:0.00} : {a.name}");
            }
            IEnumerator Vue(string name, Vector3 at, Vector3 look)
            {
                cam.position = mid + Rep.V(at);
                cam.LookAt(mid + Rep.V(look));
                yield return Shot(name);
            }
            yield return new WaitForSeconds(1);
            yield return Vue("debout", new Vector3(0, 1.9f, 6), new Vector3(0, 0.8f, 0));
            yield return Vue("visages", new Vector3(-1.45f, 1.5f, 1.7f), new Vector3(-1.45f, 1.35f, 0));
            yield return Vue("dos", new Vector3(0, 1.9f, -7), new Vector3(0, 0.8f, 0));
            foreach (var a in all) a.Speed = 1;
            yield return Vue("marche", new Vector3(3.5f, 1.6f, 5), new Vector3(0, 0.8f, 0));
            foreach (var a in all) { a.Speed = 0; a.Pose = "dance"; }
            yield return Vue("danse", new Vector3(0, 1.9f, 6), new Vector3(0, 0.8f, 0));
            foreach (var a in all) a.Pose = "sit";
            yield return Vue("assis", new Vector3(3, 1.6f, 5), new Vector3(0, 0.5f, 0));
            foreach (var a in all) a.Pose = "";
            yield return new WaitForSeconds(0.6f);
            var emotes = new[] { "wave", "clap", "love", "laugh", "sad", "sleep", "jump" };
            for (int i = 0; i < 12; i++) all[i].Play(emotes[i % 7]);
            yield return new WaitForSeconds(0.5f);
            yield return Vue("gestes", new Vector3(0, 1.9f, 6), new Vector3(0, 0.9f, 0));
            yield return new WaitForSeconds(2.5f);
            // Toutes les matières, de l'origine au RGB.
            for (int i = 0; i < 12; i++)
            {
                var l = ((Obj)looks[i]).Copy();
                foreach (var (k, v) in new (string, object)[] { ("chair", ""), ("jacket", ""), ("neck", ""), ("top", "top_tee"), ("bottom", "bottom_jean"), ("top_mat", i % 8), ("bottom_mat", (i + 4) % 8), ("top_tex", 0), ("top_color", 1 + i % 9), ("bottom_color", 1 + (i + 3) % 9) }) l[k] = v;
                all[i].SetLook(l);
            }
            for (float t = 0; t < 20 && !all.All(a => a.Ready); t += Time.unscaledDeltaTime) yield return null;
            yield return new WaitForSeconds(1);
            yield return Vue("matieres", new Vector3(0, 1.5f, 4), new Vector3(0, 0.85f, 0));
            if (Options.Has("modeles"))
            {
                var files = Directory.GetFiles(Options.Get("modeles")).OrderBy(f => f).ToArray();
                for (int i = 0; i < 12; i++)
                {
                    all[i].gameObject.SetActive(i < files.Length);
                    if (i >= files.Length) continue;
                    var a = all[i];
                    var st = Penderie.Empty();
                    if (i % 2 == 1) st["look"] = new Obj { ["head"] = "head_bonnet" };
                    a.SetStyle(st);
                    var job = a.Use(files[i]);
                    while (!job.IsCompleted) yield return null;
                    Check(job.Result == "", $"import {Path.GetFileName(files[i])} : {job.Result}");
                    var x = Penderie.Survey(a.Body.M, st);
                    Debug.Log($"YAM import {Path.GetFileName(files[i])} : {a.Body.M.Data.Kind}, taille {a.Body.Height:0.00}, ressorts {a.Body.SpringCount}, emplacements {string.Join(",", x.Slots)}{(x.Locked ? ", verrouillé" : "")}");
                }
                yield return new WaitForSeconds(1.5f);
                yield return Vue("imports", new Vector3(0, 1.9f, 6), new Vector3(0, 0.8f, 0));
                for (int i = 0; i < 12; i++) if (i % 3 == 0) all[i].Pose = "sit"; else if (i % 3 == 1) all[i].Speed = 1; else all[i].Play("clap");
                yield return new WaitForSeconds(1);
                yield return Vue("imports2", new Vector3(2.5f, 1.7f, 5), new Vector3(0, 0.7f, 0));
            }
            int frames = 0;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 2) { frames++; yield return null; }
            Debug.Log($"YAM mesure : 12 avatars, {frames / 2f:0} images/s sans limite");
        }

        /// Mêmes vues que la v0.5, pour comparer les couleurs.
        IEnumerator Refs()
        {
            foreach (var s in new[] { "plaza jour", "plaza soir", "plaza nuit", "cafe jour", "garden jour", "home jour", "home nuit", "city jour", "city nuit" })
            {
                var q = s.Split(' ');
                Reglages.Put("daytime", q[1]);
                _ = Partie.Act("travel", new Obj { ["room"] = q[0] }, true);
                yield return Shot("ref_" + q[0] + "_" + q[1]);
            }
        }

        IEnumerator Marche()
        {
            _ = Partie.Act("travel", new Obj { ["room"] = "plaza" }, true);
            yield return new WaitForSeconds(0.3f);
            var v = Jeu.Vue;
            // Un vrai clic au sol, à l'écran.
            var goal = new Vector2Int(6, 9);
            v.Click(v.Rig.Cam.WorldToScreenPoint(Rep.Tile(goal)), false);
            yield return null;
            Check(v.Me.Walking, "un clic au sol fait marcher");
            float worst = 0;
            var last = v.Me.transform.position;
            for (float t = 0; t < 8 && v.Me.Walking; t += Time.deltaTime)
            {
                yield return null;
                worst = Mathf.Max(worst, Vector3.Distance(last, v.Me.transform.position) / Mathf.Max(Time.deltaTime, 0.001f));
                last = v.Me.transform.position;
            }
            Check(Vector2.Distance(v.Me.Pos, goal) < 1.5f, "arrivée à la case cliquée");
            Check(worst < Pas.Walk * 1.7f, $"marche sans saut ({worst:0.0} cases/s au plus)");
            var bench = v.Place.Furniture.Values.First(f => f.Item == "banc");
            v.GoAnd("interact", bench.Uid, bench.Area, Approche.FrontOf(bench.Item, bench.Rot));
            for (float t = 0; t < 9 && (v.Me.State != "sit" || v.Me.Settling); t += Time.deltaTime) yield return null;
            Check(v.Me.State == "sit", "s'asseoir sur un banc");
            yield return Shot("banc");
            Reglages.Put("camera", "third");
            yield return new WaitForSeconds(1.2f);
            yield return Shot("troisieme");
            Reglages.Put("camera", "iso");
            foreach (var day in new[] { "soir", "nuit" })
            {
                Reglages.Put("daytime", day);
                yield return Shot(day);
            }
        }
    }

    /// Attente en temps réel et en images : un appareil très lent a le temps d'afficher la suite.
    public class Pause : CustomYieldInstruction
    {
        readonly float _end;
        readonly int _frame;
        public Pause(float seconds) { _end = Time.realtimeSinceStartup + seconds; _frame = Time.frameCount + (int)(seconds * 12); }
        public override bool keepWaiting => Time.realtimeSinceStartup < _end || Time.frameCount < _frame;
    }
}
