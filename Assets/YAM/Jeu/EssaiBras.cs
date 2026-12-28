using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Yam
{
    /// Bras et cadre du fauteuil : place libre autour de chaque bras, pour plusieurs avatars et tous les fauteuils.
    public partial class EssaiInterface
    {
        IEnumerator Arms()
        {
            _ = Partie.Act("travel", new Obj { ["room"] = "garden" }, true);
            H.enabled = false;
            H.Root.Show(false);
            foreach (var q in W.People.Values) q.gameObject.SetActive(false);
            W.enabled = false;
            foreach (var f in W.Place.Furniture.Values) f.gameObject.SetActive(false);
            var mid = Rep.Tile(new Vector2Int(8, 8));
            var files = new List<string> { "" };
            if (Options.Get("modeles") != "") files.AddRange(Directory.GetFiles(Options.Get("modeles"), "*.vrm").OrderBy(f => f));
            var cam = W.Rig.Cam;
            cam.fieldOfView = 24;
            const int w = 420, h = 420;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var o = new GameObject("Bras") { layer = Couche.Person };
            o.transform.position = mid;
            var a = o.AddComponent<Avatar3D>();
            foreach (var file in files)
            {
                var name = file == "" ? "yam" : Path.GetFileNameWithoutExtension(file);
                var sheet = new Texture2D(w * ChairIds.Length, h * 3, TextureFormat.RGB24, false);
                if (file != "")
                {
                    var load = a.Use(file);
                    while (!load.IsCompleted) yield return null;
                    _check(load.Result == "", name + " chargé " + load.Result);
                }
                for (int i = 0; i < ChairIds.Length; i++)
                {
                    var look = Catalogue.DefaultLook();
                    look["chair"] = ChairIds[i];
                    a.SetLook(look);
                    for (float t = 0; t < 20 && a.Body == null; t += Time.unscaledDeltaTime) yield return null;
                    yield return new Pause(file == "" && i == 0 ? 2 : 1.1f);
                    var frame = new HashSet<Collider>();
                    foreach (var mf in a.Chair.Root.GetComponentsInChildren<MeshFilter>().Where(m => m.name != "Halo" && m.sharedMesh.isReadable))
                    {
                        var c = mf.gameObject.AddComponent<MeshCollider>();
                        c.sharedMesh = mf.sharedMesh;
                        frame.Add(c);
                    }
                    Physics.SyncTransforms();
                    var line = new StringBuilder($"YAM bras {name} {ChairIds[i]}");
                    foreach (var side in new[] { "Right", "Left" })
                    {
                        Vector3 s = a.Body.Bone(side + "UpperArm").position, e = a.Body.Bone(side + "LowerArm").position, k = a.Body.Bone(side + "Hand").position;
                        float room = Free(s, e, k, frame);
                        _check(room >= 0.03f, $"bras à l'écart du cadre : {name}, {ChairIds[i]}, {side}, {room * 100:0.0} cm");
                        line.Append($" | {side} {room * 100:0.0} :");
                        // Le coude tourne autour de la ligne épaule-main : 0 en bas, 90 vers l'extérieur.
                        var axis = (k - s).normalized;
                        float l1 = Vector3.Distance(s, e), l2 = Vector3.Distance(e, k), d = Vector3.Distance(s, k), along = (l1 * l1 - l2 * l2 + d * d) / (2 * d), r = Mathf.Sqrt(Mathf.Max(l1 * l1 - along * along, 0));
                        var low = Vector3.ProjectOnPlane(Vector3.down, axis).normalized;
                        var outer = Vector3.ProjectOnPlane(s - a.Body.Bone((side == "Right" ? "Left" : "Right") + "UpperArm").position, axis);
                        outer = Vector3.ProjectOnPlane(outer, low).normalized;
                        line.Append($" angle {Mathf.Atan2(Vector3.Dot(e - s, outer), Vector3.Dot(e - s, low)) * Mathf.Rad2Deg:0} [");
                        for (int g = -30; g <= 120; g += 15)
                            line.Append($" {g}:{Free(s, s + axis * along + (low * Mathf.Cos(g * Mathf.Deg2Rad) + outer * Mathf.Sin(g * Mathf.Deg2Rad)) * r, k, frame) * 100:0.0}");
                        line.Append(" ]");
                    }
                    Debug.Log(line);
                    Debug.Log($"YAM cheveux {name} {ChairIds[i]} {Through(a, name + ", " + ChairIds[i])}");
                    foreach (var c in frame) UnityEngine.Object.Destroy(c);
                    for (int v = 0; v < 3; v++)
                    {
                        cam.transform.position = mid + Rep.V(v == 0 ? new Vector3(-3f, 1.1f, 0.2f) : v == 1 ? new Vector3(-1.6f, 1.4f, -2.4f) : new Vector3(1.3f, 1.7f, 2.4f));
                        cam.transform.LookAt(mid + Rep.V(0, 0.8f, 0));
                        yield return new WaitForEndOfFrame();
                        cam.targetTexture = rt;
                        cam.Render();
                        cam.targetTexture = null;
                        RenderTexture.active = rt;
                        sheet.ReadPixels(new Rect(0, 0, w, h), i * w, (2 - v) * h);
                        RenderTexture.active = null;
                    }
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(Options.Get("essai"), $"bras_{name}.jpg"), sheet.EncodeToJPG(88));
                UnityEngine.Object.Destroy(sheet);
            }
        }

        /// Sommets de cheveux pris dans le dossier ou qui le percent, mèche par mèche.
        string Through(Avatar3D a, string what)
        {
            var wall = a.Body.Seat?.Wall;
            if (wall == null) return "sans dossier";
            var head = a.Body.Bone("Head");
            bool Soft(Transform b) => b != head && b.IsChildOf(head) || b.name.ToLowerInvariant().Contains("tail");
            var by = new Dictionary<string, (int n, Vector3 far)>();
            int seen = 0, bad = 0, out_ = 0;
            foreach (var r in a.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.enabled && r.sharedMesh != null && r.sharedMesh.isReadable))
            {
                var bones = r.bones;
                var weights = r.sharedMesh.boneWeights;
                if (!bones.Any(b => b != null && Soft(b))) continue;
                var mesh = new Mesh();
                r.BakeMesh(mesh, true);
                var v = mesh.vertices;
                for (int i = 0; i < v.Length && i < weights.Length; i++)
                {
                    var b = bones[weights[i].boneIndex0];
                    if (!Soft(b)) continue;
                    seen++;
                    var p = Rep.V(a.transform.InverseTransformPoint(r.transform.TransformPoint(v[i])));
                    if (p.y > wall.Top - 0.01f || Mathf.Abs(p.x) > wall.Half - 0.01f) continue;
                    var (front, back) = wall.At(p.y);
                    if (p.z > front - 0.005f || a.Body.HairBehind && p.z < back + 0.005f) continue;
                    bad++;
                    if (!a.Body.HairBehind && p.z < back) out_++;
                    by.TryGetValue(b.name, out var e);
                    by[b.name] = (e.n + 1, e.n == 0 || p.z < e.far.z ? p : e.far);
                }
                UnityEngine.Object.Destroy(mesh);
            }
            _check(bad <= seen * 0.02f && out_ <= 5, $"cheveux et queue hors du dossier : {what}, {bad} points sur {seen}, dont {out_} visibles derrière");
            return $"{bad}/{seen} derriere {out_} " + string.Join(" ", by.OrderByDescending(e => e.Value.n).Take(8).Select(e => $"{e.Key}:{e.Value.n}@{e.Value.far.x:0.00}/{e.Value.far.y:0.00}/{e.Value.far.z:0.00} os {At(a, e.Key)}"));
        }

        static string At(Avatar3D a, string bone)
        {
            var t = a.Body.Bone("Hips").GetComponentsInChildren<Transform>().First(b => b.name == bone);
            var p = Rep.V(a.transform.InverseTransformPoint(t.position));
            var q = t.childCount > 0 ? Rep.V(a.transform.InverseTransformPoint(t.GetChild(0).position)) : p;
            return $"{p.x:0.00}/{p.y:0.00}/{p.z:0.00}>{q.x:0.00}/{q.y:0.00}/{q.z:0.00} de {t.parent.name}";
        }

        /// Rayon libre autour du bras, sans l'épaule ni la main, qui touchent normalement le dossier et l'accoudoir. En mètres, 0 s'il traverse le cadre.
        static float Free(Vector3 shoulder, Vector3 elbow, Vector3 hand, HashSet<Collider> frame)
        {
            float free = 0;
            for (float r = 0.005f; r <= 0.0801f; r += 0.005f)
            {
                if (Physics.OverlapCapsule(Vector3.Lerp(shoulder, elbow, 0.35f), elbow, r).Concat(Physics.OverlapCapsule(elbow, Vector3.Lerp(elbow, hand, 0.45f), r)).Any(frame.Contains)) break;
                free = r;
            }
            return free;
        }
    }
}
