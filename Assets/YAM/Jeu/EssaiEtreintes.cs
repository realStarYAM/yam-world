using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Câlin, bisou et baiser mesurés hors ligne : debout, fauteuil manuel, fauteuil électrique, puis tous les modèles entre eux.
    public partial class EssaiInterface
    {
        static readonly string[] AllChairs = { "chair_ville", "chair_sport", "chair_electrique", "chair_rouge", "chair_epilot", "chair_royal", "chair_cloud", "chair_ichair", "chair_q4" };

        IEnumerator Embraces()
        {
            var me = W.Me;
            // Une seconde personne, à part des habitants qui se promènent.
            var o = new GameObject().AddComponent<Personne>();
            o.transform.SetParent(me.transform.parent, false);
            o.View = W;
            o.Setup(new Obj { ["id"] = "essai", ["name"] = "Essai B", ["look"] = Catalogue.DefaultLook(), ["x"] = 3, ["y"] = 3, ["dir"] = 0, ["state"] = "" }, false, null);
            yield return Until(() => me.Avatar.Ready && o.Avatar.Ready, "avatars prêts", 40);
            // Deux cases voisines dégagées, loin des autres.
            var g = W.Grid;
            var at = Enumerable.Range(2, g.Size.x - 5).SelectMany(x => Enumerable.Range(2, g.Size.y - 5).Select(y => new Vector2Int(x, y)))
                .First(t => Enumerable.Range(-1, 4).All(x => Enumerable.Range(-1, 3).All(y => g.Free(t + new Vector2Int(x, y)))));
            int turn = 0;
            void Put(Personne p, Vector2Int t, string chair)
            {
                p.Settle(new Obj { ["x"] = t.x, ["y"] = t.y, ["dir"] = p == me ? 0 : 2, ["state"] = "", ["jump"] = true }, null);
                p.Dress(Catalogue.DefaultLook().With("base", p == me ? "base_mina" : new[] { "base_ren", "base_nils", "base_victoria", "base_shibu", "base_alma" }[turn % 5]).With("chair", chair).With("chair_color", p == me ? 3 : 6).With("top_color", p == me ? 1 : 5).With("hair", p == me ? "hair_boucles" : "").With("hair_color", p == me ? 1 : 3));
            }
            var pairs = new[] { ("", ""), ("", "chair_ville"), ("chair_epilot", ""), ("", "chair_electrique"), ("chair_royal", ""), ("chair_ville", "chair_sport"), ("chair_ville", "chair_electrique"), ("chair_epilot", "chair_royal"), ("chair_q4", "chair_ichair") };
            foreach (var (a, b) in pairs)
            {
                turn++;
                string mark = (a == "" ? "debout" : a.Substring(6)) + "_" + (b == "" ? "debout" : b.Substring(6));
                foreach (var kind in new[] { "calin", "bisou", "embrasser" })
                {
                    Put(me, at, a);
                    Put(o, at + Vector2Int.right, b);
                    yield return Until(() => me.Avatar.Ready && o.Avatar.Ready, "tenues prêtes : " + mark, 20);
                    yield return new Pause(0.45f);
                    float hipA = me.Avatar.Body.HipHeight, hipB = o.Avatar.Body.HipHeight;
                    me.Meet(o, "duo_" + kind + "_a");
                    o.Meet(me, "duo_" + kind + "_b");
                    float worst = 9;
                    for (float t = 0; t < 2.1f; t += Time.deltaTime) { if (t > 0.35f) worst = Mathf.Min(worst, Apart(me, o)); yield return null; }
                    var (x, y) = (me.Avatar.Body, o.Avatar.Body);
                    var side = me.Avatar.Grip.Cheek + o.Avatar.Grip.Cheek;
                    Vector3 from = x.Face_(kind == "calin" ? Contact.Head : Contact.Lips), to = y.Face_(kind == "calin" ? Contact.Head : kind == "bisou" ? Contact.Cheek : Contact.Lips, side);
                    float near = Vector3.Distance(from, to);
                    Debug.Log($"YAM mesure : {kind} {mark} : visages {near * 100:0.0} cm, manque {x.Missed * 100:0.0} et {y.Missed * 100:0.0} cm, fauteuils {worst * 100:0} cm, corps {Vector2.Distance(Rep.Grid(me.Body.position), Rep.Grid(o.Body.position)):0.00} m, genoux {me.Avatar.Grip.Drop:0.00} {o.Avatar.Grip.Drop:0.00}, mains {x.HandMiss * 100:0} {y.HandMiss * 100:0}");
                    if (kind == "calin") _check(near > 0.13f && near < 0.26f, $"câlin {mark} : têtes côte à côte, {near * 100:0.0} cm");
                    else _check(near < 0.03f, $"{kind} {mark} : contact à {near * 100:0.0} cm");
                    _check(worst > 0, $"{kind} {mark} : aucun chevauchement au sol");
                    if (a != "") _check(Mathf.Abs(x.HipHeight - hipA) < 0.02f, $"{kind} {mark} : reste assis");
                    if (b != "") _check(Mathf.Abs(y.HipHeight - hipB) < 0.02f, $"{kind} {mark} : l'autre reste assis");
                    yield return Close(me, o, kind + "_" + mark);
                    me.Avatar.StopEmote();
                    o.Avatar.StopEmote();
                    yield return Until(() => me.Body.localPosition.magnitude < 0.02f && o.Body.localPosition.magnitude < 0.02f, "retour à sa place", 4);
                }
            }
            // Tous les fauteuils entre eux, dans les trois gestes : place libre au sol et contact à portée.
            foreach (var a in AllChairs.Append(""))
            {
                Put(me, at, a);
                foreach (var b in AllChairs.Append(""))
                {
                    if (a == "" && b == "") continue;
                    Put(o, at + Vector2Int.right, b);
                    foreach (var kind in new[] { "calin", "bisou", "embrasser" })
                    {
                        var (p, q) = Etreinte.Plan(me.Avatar, o.Avatar, at, at + Vector2Int.right, "duo_" + kind, t => true);
                        float free = Etreinte.Gap(Etreinte.Floor(me.Avatar, p.Place, p.Yaw, p.Drop), Etreinte.Floor(o.Avatar, q.Place, q.Yaw, q.Drop));
                        if (free < 0.01f || Vector2.Distance(p.Place, q.Place) > 1.15f) _check(false, $"plan {kind} {a} {b} : {free * 100:0} cm, {Vector2.Distance(p.Place, q.Place):0.00} m");
                    }
                }
                yield return null;
            }
            _check(true, "99 associations de fauteuils calculées");
        }

        static float Apart(Personne a, Personne b) => a.Avatar.Rolling || b.Avatar.Rolling
            ? Etreinte.Gap(Etreinte.Floor(a.Avatar, Rep.Grid(a.Body.position), a.Avatar.Turned, 0), Etreinte.Floor(b.Avatar, Rep.Grid(b.Body.position), b.Avatar.Turned, 0)) : 1;

        /// Deux vues de près, côte à côte.
        IEnumerator Close(Personne a, Personne b, string name)
        {
            const int w = 420, h = 480;
            var rt = new RenderTexture(w, h, 24);
            var cam = new GameObject("Vue d'essai").AddComponent<Camera>();
            cam.fieldOfView = 26;
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.8f, 0.85f, 0.9f);
            var all = new Texture2D(w * 3, h, TextureFormat.RGB24, false);
            var mid = (a.Body.position + b.Body.position) * 0.5f;
            var dir = (b.transform.position - a.transform.position).normalized;
            var side = Vector3.Cross(Vector3.up, dir);
            float me_ = a.Avatar.Grip.At.y;
            var eyes = new[] { side * 3.6f + Vector3.up * 1.5f, -side * 3.4f + dir * 1.2f + Vector3.up * 1.6f, side * 1.5f + Vector3.up * (me_ + 0.15f) };
            for (int i = 0; i < 3; i++)
            {
                cam.transform.position = mid + eyes[i];
                cam.nearClipPlane = i == 1 ? 2.6f : 0.3f;
                cam.transform.LookAt(mid + Vector3.up * (i == 2 ? me_ : 0.8f));
                yield return null;
                yield return new WaitForEndOfFrame();
                RenderTexture.active = rt;
                all.ReadPixels(new Rect(0, 0, w, h), w * i, 0);
                RenderTexture.active = null;
            }
            File.WriteAllBytes(Path.Combine(Essai.Folder, name + ".png"), all.EncodeToPNG());
            UnityEngine.Object.Destroy(cam.gameObject);
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(all);
        }
    }
}
