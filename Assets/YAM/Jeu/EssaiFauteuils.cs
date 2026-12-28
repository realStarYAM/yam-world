using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Planche des fauteuils roulants : chaque modèle, plusieurs corps, au repos, en roulant et en dansant.
    public partial class EssaiInterface
    {
        static readonly string[] ChairIds = { "chair_ville", "chair_sport", "chair_electrique", "chair_rouge", "chair_epilot", "chair_royal", "chair_cloud", "chair_ichair", "chair_q4" };

        IEnumerator Chairs()
        {
            _ = Partie.Act("travel", new Obj { ["room"] = "garden" }, true);
            H.enabled = false;
            H.Root.Show(false);
            foreach (var q in W.People.Values) q.gameObject.SetActive(false);
            W.enabled = false;
            foreach (var f in W.Place.Furniture.Values) f.gameObject.SetActive(false);
            var cam = W.Rig.Cam.transform;
            W.Rig.Cam.fieldOfView = 24;
            var mid = Rep.Tile(new Vector2Int(8, 8));
            var bases = Catalogue.Wear.Where(e => ((Obj)e.Value).S("slot") == "base").Select(e => e.Key).ToList();
            var all = new List<Avatar3D>();
            int round = 0;
            foreach (var (name, first, bottom) in new[] { ("a", 0, "bottom_jean"), ("b", 4, "bottom_jupe") })
            {
                for (int i = 0; i < ChairIds.Length; i++)
                {
                    if (round == 0)
                    {
                        var o = new GameObject("Assis " + ChairIds[i]) { layer = Couche.Person };
                        o.transform.position = mid + Rep.V((i % 5 - 2) * 1.5f, 0, i / 5 * -3);
                        all.Add(o.AddComponent<Avatar3D>());
                    }
                    var look = Catalogue.DefaultLook();
                    look["base"] = bases[(i + first) % bases.Count];
                    look["bottom"] = bottom;
                    look["chair"] = ChairIds[i];
                    all[i].SetLook(look);
                }
                round++;
                for (float t = 0; t < 40 && !all.All(a => a.Ready); t += Time.unscaledDeltaTime) yield return null;
                _check(all.All(a => a.Ready), "avatars habillés");
                IEnumerator Sheet(string what)
                {
                    for (int r = 0; r < 2; r++)
                        foreach (var (view, at, aim) in new[] { ("profil", new Vector3(3.6f, 0.9f, 0), 0.62f), ("face", new Vector3(1.2f, 1.2f, 3.6f), 0.62f) })
                        {
                            if (r == 1 && what != "repos") continue;
                            // Un gros plan par fauteuil, assemblé en une seule image.
                            var ids = Enumerable.Range(0, 9).ToList();
                            if (r == 1) { if (view == "face") continue; }
                            const int w = 420, h = 420;
                            var sheet = new Texture2D(w * 5, h * 2, TextureFormat.RGB24, false);
                            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                            foreach (int i in ids)
                            {
                                var c = W.Rig.Cam;
                                var spot = r == 1 ? new Vector3(-1.3f, 1.2f, -2.8f) : at;
                                foreach (var o in all) o.gameObject.SetActive(o == all[i]);
                                all[i].transform.position = mid;
                                cam.position = mid + Rep.V(spot);
                                cam.LookAt(mid + Rep.V(0, aim, 0));
                                yield return new Pause(0.25f);
                                yield return new WaitForEndOfFrame();
                                c.targetTexture = rt;
                                c.Render();
                                c.targetTexture = null;
                                RenderTexture.active = rt;
                                sheet.ReadPixels(new Rect(0, 0, w, h), i % 5 * w, (1 - i / 5) * h);
                                RenderTexture.active = null;
                            }
                            foreach (var o in all) o.gameObject.SetActive(true);
                            sheet.Apply();
                            File.WriteAllBytes(Path.Combine(Options.Get("essai"), $"{name}_{what}_{(r == 1 ? "dos" : view)}.jpg"), sheet.EncodeToJPG(88));
                            UnityEngine.Object.Destroy(sheet);
                            UnityEngine.Object.Destroy(rt);
                        }
                }
                yield return new Pause(1);
                yield return Sheet("repos");
                if (round == 2) continue;
                foreach (var a in all) a.Speed = 1;
                yield return Sheet("roule");
                foreach (var a in all) { a.Speed = 0; a.Pose = "dance"; a.Dance = "gangnam"; }
                yield return Sheet("danse");
                foreach (var a in all) a.Pose = "";
            }
        }

        /// Chaque haut et chaque veste sur les neuf fauteuils : une ligne par vêtement, une planche par vue.
        IEnumerator Tops()
        {
            _ = Partie.Act("travel", new Obj { ["room"] = "garden" }, true);
            H.enabled = false;
            H.Root.Show(false);
            foreach (var q in W.People.Values) q.gameObject.SetActive(false);
            W.enabled = false;
            foreach (var f in W.Place.Furniture.Values) f.gameObject.SetActive(false);
            var cam = W.Rig.Cam.transform;
            W.Rig.Cam.fieldOfView = 24;
            var mid = Rep.Tile(new Vector2Int(8, 8));
            string S(KeyValuePair<string, object> e) => ((Obj)e.Value).S("slot");
            var bases = Catalogue.Wear.Where(e => S(e) == "base").Select(e => e.Key).ToList();
            var tops = Catalogue.Wear.Where(e => S(e) == "top" || S(e) == "jacket").Select(e => (id: e.Key, slot: S(e))).ToList();
            var all = new List<Avatar3D>();
            foreach (var id in ChairIds) all.Add(new GameObject("Assis " + id) { layer = Couche.Person }.AddComponent<Avatar3D>());
            const int w = 300, h = 300;
            var views = new[] { ("face", new Vector3(1.3f, 1.2f, 2.6f)), ("dos", new Vector3(-1.5f, 1.4f, -2.4f)), ("profil", new Vector3(2.9f, 1.1f, 0)), ("danse", new Vector3(0.8f, 1.2f, 2.8f)) };
            var sheets = views.Select(_ => new Texture2D(w * 9, h * tops.Count, TextureFormat.RGB24, false)).ToList();
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            for (int row = 0; row < tops.Count; row++)
            {
                Debug.Log($"YAM haut {row} : {tops[row].id}");
                for (int i = 0; i < 9; i++)
                {
                    var look = Catalogue.DefaultLook();
                    look["base"] = bases[(i + row * 2) % bases.Count];
                    look["chair"] = ChairIds[i];
                    look[tops[row].slot] = tops[row].id;
                    all[i].gameObject.SetActive(true);
                    all[i].transform.position = mid + Rep.V((i - 4) * 1.5f, 0, 0);
                    all[i].Pose = "";
                    all[i].SetLook(look);
                }
                for (float t = 0; t < 30 && !all.All(a => a.Ready); t += Time.unscaledDeltaTime) yield return null;
                yield return new Pause(0.6f);
                for (int v = 0; v < views.Length; v++)
                {
                    if (views[v].Item1 == "danse") { foreach (var a in all) { a.Pose = "dance"; a.Dance = "gangnam"; } yield return new Pause(1.2f); }
                    for (int i = 0; i < 9; i++)
                    {
                        var c = W.Rig.Cam;
                        for (int k = 0; k < 9; k++) foreach (var r in all[k].GetComponentsInChildren<Renderer>()) r.forceRenderingOff = k != i;
                        cam.position = all[i].transform.position + Rep.V(views[v].Item2);
                        cam.LookAt(all[i].transform.position + Rep.V(0, 0.85f, 0));
                        yield return new WaitForEndOfFrame();
                        c.targetTexture = rt;
                        c.Render();
                        c.targetTexture = null;
                        RenderTexture.active = rt;
                        sheets[v].ReadPixels(new Rect(0, 0, w, h), i * w, (tops.Count - 1 - row) * h);
                        RenderTexture.active = null;
                    }
                    foreach (var a in all) foreach (var r in a.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = false;
                }
            }
            for (int v = 0; v < views.Length; v++)
            {
                sheets[v].Apply();
                File.WriteAllBytes(Path.Combine(Options.Get("essai"), "hauts_" + views[v].Item1 + ".jpg"), sheets[v].EncodeToJPG(90));
            }
        }
    }
}
