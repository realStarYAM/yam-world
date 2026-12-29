using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Main sur le joystick : chaque fauteuil électrique, commande à droite et à gauche, à l'arrêt, en avant et en tournant.
    public partial class EssaiInterface
    {
        static readonly string[] Electric = { "chair_electrique", "chair_rouge", "chair_q4" };

        IEnumerator Joystick(int from_)
        {
            _ = Partie.Act("travel", new Obj { ["room"] = "garden" }, true);
            H.enabled = false;
            H.Root.Show(false);
            foreach (var q in W.People.Values) q.gameObject.SetActive(false);
            W.enabled = false;
            foreach (var f in W.Place.Furniture.Values) f.gameObject.SetActive(false);
            var mid = Rep.Tile(new Vector2Int(8, 8));
            var bases = Catalogue.Wear.Where(e => ((Obj)e.Value).S("slot") == "base").Select(e => e.Key).ToList();
            var cam = W.Rig.Cam;
            const int w = 380, h = 380;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var a = new GameObject("Joystick") { layer = Couche.Person }.AddComponent<Avatar3D>();
            a.transform.position = mid;
            int n = 0;
            foreach (var chair in Electric.Skip(from_).Take(3))
            {
                // Une ligne par état, trois vues pour chaque côté.
                var states = new[] { ("arrêt", 0f, 0f), ("avant", 1f, 0f), ("gauche", 1f, 1f), ("droite", 1f, -1f) };
                var sheet = new Texture2D(w * 6, h * states.Length, TextureFormat.RGB24, false);
                for (int left = 0; left < 2; left++)
                {
                    a.SetLook(Catalogue.DefaultLook().With("base", bases[n++ % bases.Count]).With("chair", chair).With("chair_color", n).With("chair_side", left));
                    for (float t = 0; t < 20 && !a.Ready; t += Time.unscaledDeltaTime) yield return null;
                    a.Face(0, true);
                    a.Speed = 0;
                    yield return new Pause(1.4f);
                    var stick = a.Chair.Stick;
                    var who = $"{chair} {(left == 1 ? "gauche" : "droite")}";
                    _check(stick != null && stick.Left == (left == 1), who + " : commande du bon côté");
                    var side = left == 1 ? "Left" : "Right";
                    for (int k = 0; k < states.Length; k++)
                    {
                        var (name, speed, turn) = states[k];
                        a.Speed = speed;
                        float yaw = 0, miss = 0, off = 0, wrist = 0, low = 999, high = 0;
                        for (float t = 0; t < 1.1f; t += Time.deltaTime)
                        {
                            a.Face(yaw += turn * 130 * Time.deltaTime);
                            yield return new WaitForEndOfFrame();
                            if (t < 0.5f) continue;
                            var (m, o, p, e) = Hold(a, side, stick.Knob);
                            miss = Mathf.Max(miss, m);
                            off = Mathf.Max(off, o);
                            wrist = Mathf.Max(wrist, p);
                            low = Mathf.Min(low, e);
                            high = Mathf.Max(high, e);
                        }
                        var lean = stick.Lean;
                        Debug.Log($"YAM joystick : {who} {name} : main {miss * 100:0.0} cm, doigts {off * 100:0.0} cm, poignet {wrist:0}°, coude {low:0} à {high:0}°, joystick {lean.x:0.0} {lean.y:0.0}");
                        _check(miss < 0.01f, $"{who} {name} : main arrivée, {miss * 100:0.0} cm");
                        _check(off < 0.03f, $"{who} {name} : poignée entre les doigts, {off * 100:0.0} cm");
                        _check(wrist < 45, $"{who} {name} : poignet naturel, {wrist:0}°");
                        _check(low > 55 && high < 172, $"{who} {name} : coude naturel, {low:0} à {high:0}°");
                        _check(turn == 0 ? Mathf.Abs(lean.x) < 0.1f && Mathf.Abs(lean.y - speed) < 0.1f : lean.x * turn > 0.3f && lean.y > 0.3f, $"{who} {name} : joystick dans la direction, {lean.x:0.0} {lean.y:0.0}");
                        for (int v = 0; v < 3; v++)
                        {
                            float s = left == 1 ? 1 : -1;
                            // De côté, de face au-dessus, puis tout le corps.
                            var from = v == 0 ? new Vector3(s * 0.85f, 0.25f, 0.25f) : v == 1 ? new Vector3(s * 0.1f, 0.5f, 0.75f) : new Vector3(s * 2.1f, 1.1f, 3);
                            a.Face(yaw += turn * 130 * Time.deltaTime);
                            yield return new WaitForEndOfFrame();
                            var at = v == 2 ? a.transform.position + Vector3.up * 0.75f : stick.Knob;
                            cam.fieldOfView = v == 2 ? 26 : 24;
                            cam.nearClipPlane = 0.05f;
                            cam.transform.position = at + a.transform.rotation * Rep.V(from);
                            cam.transform.LookAt(at);
                            cam.targetTexture = rt;
                            cam.Render();
                            cam.targetTexture = null;
                            RenderTexture.active = rt;
                            sheet.ReadPixels(new Rect(0, 0, w, h), (left * 3 + v) * w, (states.Length - 1 - k) * h);
                            RenderTexture.active = null;
                        }
                    }
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(Options.Get("essai"), "joystick_" + chair + ".jpg"), sheet.EncodeToJPG(88));
                UnityEngine.Object.Destroy(sheet);
            }
        }

        /// Fauteuils manuels et hybride : pas de joystick, mains sur la main courante ou au guidon.
        IEnumerator Propulsion()
        {
            _ = Partie.Act("travel", new Obj { ["room"] = "garden" }, true);
            H.enabled = false;
            H.Root.Show(false);
            foreach (var q in W.People.Values) q.gameObject.SetActive(false);
            W.enabled = false;
            foreach (var f in W.Place.Furniture.Values) f.gameObject.SetActive(false);
            var mid = Rep.Tile(new Vector2Int(8, 8));
            var cam = W.Rig.Cam;
            cam.fieldOfView = 26;
            const int w = 380, h = 380;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var a = new GameObject("Propulsion") { layer = Couche.Person }.AddComponent<Avatar3D>();
            a.transform.position = mid;
            var ids = new[] { "chair_ville", "chair_sport", "chair_royal", "chair_cloud", "chair_ichair", "chair_epilot" };
            var sheet = new Texture2D(w * 6, h * ids.Length, TextureFormat.RGB24, false);
            for (int row = 0; row < ids.Length; row++)
            {
                var chair = ids[row];
                bool hybrid = chair == "chair_epilot";
                a.Speed = 0;
                a.SetLook(Catalogue.DefaultLook().With("chair", chair).With("chair_color", row + 1));
                for (float t = 0; t < 20 && !a.Ready; t += Time.unscaledDeltaTime) yield return null;
                yield return new Pause(1.4f);
                _check(a.Chair.Stick == null, chair + " : aucun joystick");
                _check(!a.Chair.Powered && a.Chair.Manual != hybrid && Monde.Power(chair) == (hybrid ? "hybrid" : "manual") && Monde.Pushable(chair), chair + " : bonne catégorie");
                for (int k = 0; k < 3; k++)
                {
                    a.Speed = k == 0 ? 0 : 1;
                    float miss = 0, far = 0, low = 999, move = 0;
                    var first = Vector3.zero;
                    for (float t = 0; t < (k == 2 ? 0.45f : 1.3f); t += Time.deltaTime)
                    {
                        yield return new WaitForEndOfFrame();
                        if (k == 0 || k == 1 && t < 0.5f) continue;
                        miss = Mathf.Max(miss, a.Body.HandMiss);
                        foreach (var side in new[] { "Left", "Right" })
                        {
                            var hand = Rep.V(a.transform.InverseTransformPoint(a.Body.Bone(side + "Hand").position));
                            if (first == Vector3.zero) { first = hand; Debug.Log($"YAM bras {chair} : épaule {Rep.V(a.transform.InverseTransformPoint(a.Body.Bone(side + "UpperArm").position))}, bras {a.Body.Span.arm:0.00}"); }
                            if (side == "Left") move = Mathf.Max(move, Vector3.Distance(first, hand));
                            var s = a.Body.Seat;
                            far = Mathf.Max(far, Mathf.Abs(new Vector2(hand.y - s.Wheel.y, hand.z - s.Wheel.z).magnitude - s.WheelR));
                            Vector3 P(string b) => a.Body.Bone(side + b).position;
                            low = Mathf.Min(low, Vector3.Angle(P("UpperArm") - P("LowerArm"), P("Hand") - P("LowerArm")));
                        }
                    }
                    if (k > 0)
                    {
                        Debug.Log($"YAM propulsion : {chair} : main {miss * 100:0.0} cm, main courante {far * 100:0.0} cm, course {move * 100:0} cm, coude dès {low:0}°");
                        _check(miss < 0.025f, $"{chair} : mains arrivées, {miss * 100:0.0} cm");
                        if (hybrid) _check(move < 0.03f, chair + " : mains tenues au guidon");
                        else _check(far < 0.025f && (k == 2 || move > 0.12f), $"{chair} : mains sur la main courante, {far * 100:0.0} cm, course {move * 100:0} cm");
                    }
                    for (int v = 0; v < 2; v++)
                    {
                        cam.transform.position = mid + Rep.V(v == 0 ? new Vector3(3.3f, 0.9f, 0.4f) : new Vector3(-1.4f, 1.3f, 2.9f));
                        cam.transform.LookAt(mid + Rep.V(0, 0.7f, 0));
                        cam.targetTexture = rt;
                        cam.Render();
                        cam.targetTexture = null;
                        RenderTexture.active = rt;
                        sheet.ReadPixels(new Rect(0, 0, w, h), (k * 2 + v) * w, (ids.Length - 1 - row) * h);
                        RenderTexture.active = null;
                    }
                }
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(Options.Get("essai"), "propulsion.jpg"), sheet.EncodeToJPG(88));
        }

        /// Studio : les trois catégories et l'aperçu de chaque fauteuil.
        IEnumerator Categories()
        {
            H.AccessWindow();
            yield return new Pause(1);
            yield return Press("Avec handicap");
            yield return new Pause(0.5f);
            foreach (var id in new[] { "chair_ville", "chair_royal", "chair_cloud", "chair_ichair", "chair_rouge", "chair_q4", "chair_epilot" })
            {
                var studio = H.Window.Q<StudioMode>();
                studio.ShowSection("Accessibilité", "chair");
                yield return new Pause(0.4f);
                yield return Click(H.Window.Query<Button>().Where(q => q.userData as string == id).First(), id);
                yield return new Pause(1.4f);
                var titles = H.Window.Query<Label>().ToList().Select(l => l.text).ToList();
                _check(new[] { "Fauteuils manuels", "Fauteuils électriques", "Fauteuil hybride, avec assistance électrique" }.All(t => titles.Contains(Langue.T(t))), id + " : trois catégories");
                _check(titles.Contains(Langue.T("Commande du fauteuil")) == (Monde.Power(id) == "electric"), id + " : réglage de la commande");
                yield return _shot("studio_" + id);
            }
        }

        /// Écart de la main à son but, du creux des doigts à la poignée, pli du poignet et ouverture du coude.
        static (float miss, float off, float wrist, float elbow) Hold(Avatar3D a, string side, Vector3 knob)
        {
            Vector3 P(string b) => a.Body.Bone(side + b).position;
            Vector3 arm = P("UpperArm"), elbow = P("LowerArm"), hand = P("Hand"), palm = P("MiddleProximal"), tip = P("MiddleDistal");
            return (a.Body.HandMiss, Vector3.Distance((palm + tip) * 0.5f, knob), Vector3.Angle(hand - elbow, palm - hand), Vector3.Angle(arm - elbow, hand - elbow));
        }
    }
}
