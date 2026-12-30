using System.Collections.Generic;
using UnityEngine;
using static Yam.Calc;

namespace Yam
{
    /// Aide à la marche tenue par un avatar : béquilles, déambulateur, canne, canne blanche.
    /// Adaptée à la morphologie réelle de l'avatar actif (YAM ou VRoid) et alignée sur ses mains et avant-bras.
    public class Equipement
    {
        const float Tall = 1.6f, Grip = 0.85f, Long = 1.15f;
        public readonly GameObject Root;
        public readonly string Kind;
        readonly List<StickPart> _sticks = new List<StickPart>();
        readonly List<Transform> _wheels = new List<Transform>();
        readonly List<Object> _mine = new List<Object>();
        readonly float[] _held = { 1, 1 };
        Transform _frame;
        float _swing;

        class StickPart
        {
            public int Side; // +1 gauche, -1 droite
            public Transform Root, Shaft, Tip, Upper, Cuff;
            public Vector3 WantGrip, WantTip, ParkGrip, ParkTip;
            public float CuffRadius = 0.056f, BaseRadius = 0.056f;
        }

        public Equipement(Obj look, Transform parent)
        {
            Kind = look.S("aid");
            Root = new GameObject("Aide à la marche") { layer = parent.gameObject.layer };
            Root.transform.SetParent(parent, false);
            Color frame = Catalogue.Col("CLOTH_COLORS", look.I("chair_color")), dark = Catalogue.Col("35263d"), pale = Catalogue.Col("e8e2ea");
            if (Kind == "aid_deambulateur") { Walker(frame, dark); return; }
            for (int s = Kind == "aid_bequilles" ? 1 : -1; s >= -1; s -= 2)
            {
                if (Kind == "aid_canne_blanche") _sticks.Add(WhiteCane(s, dark, pale));
                else if (Kind == "aid_canne") _sticks.Add(WalkingCane(s, frame, dark, pale));
                else _sticks.Add(Crutch(s, frame, dark, pale));
            }
        }

        StickPart WalkingCane(int s, Color frame, Color dark, Color pale)
        {
            var root = Node("Canne", Root.transform);
            // Poignée derby centrée à l'origine (creux de la paume), sans dépasser dans le poignet.
            var handle = new Forme();
            handle.Tube("plastic", new[] { new Vector3(0, -0.014f, -0.042f), new Vector3(0, 0.002f, -0.004f), new Vector3(0, 0f, 0.078f) }, new[] { 0.013f, 0.016f, 0.014f }, dark, 10);
            Show(root, handle);
            // Tige de longueur unitaire de (0,0,0) vers (0,-1,0), étirée exactement jusqu'au sol.
            var shaftRoot = Node("Tige", root);
            shaftRoot.localPosition = Rep.V(0, -0.004f, -0.008f);
            var sg = new Forme();
            sg.Tube("metal", new[] { Vector3.zero, new Vector3(0, -0.55f, 0) }, new[] { 0.013f, 0.013f }, frame, 8);
            sg.Tube("metal", new[] { new Vector3(0, -0.53f, 0), new Vector3(0, -1f, 0) }, new[] { 0.010f, 0.010f }, pale, 8);
            Show(shaftRoot, sg);
            // Embout caoutchouc à taille fixe, toujours posé au sol.
            var tipRoot = Node("Embout", root);
            var tg = new Forme();
            tg.Tube("plastic", new[] { new Vector3(0, 0.048f, 0), Vector3.zero }, new[] { 0.015f, 0.021f }, dark, 10);
            Show(tipRoot, tg);
            return new StickPart { Side = s, Root = root, Shaft = shaftRoot, Tip = tipRoot };
        }

        StickPart WhiteCane(int s, Color dark, Color pale)
        {
            var root = Node("Canne blanche", Root.transform);
            // Le manche s'arrête au talon de la paume (+0,036 m) et file vers l'avant dans les doigts : jamais derrière le poignet.
            var hg = new Forme();
            hg.Tube("plastic", new[] { new Vector3(0, 0.036f, 0), new Vector3(0, -0.135f, 0) }, new[] { 0.0135f, 0.0135f }, dark, 10);
            Show(root, hg);
            // Tige blanche et bande rouge inférieure, longueur unitaire de 0 à -1.
            var shaftRoot = Node("Tige", root);
            shaftRoot.localPosition = Rep.V(0, -0.13f, 0);
            var sg = new Forme();
            sg.Tube("metal", new[] { Vector3.zero, new Vector3(0, -0.78f, 0) }, new[] { 0.009f, 0.0085f }, Color.white, 8);
            sg.Tube("metal", new[] { new Vector3(0, -0.78f, 0), new Vector3(0, -1f, 0) }, new[] { 0.0085f, 0.0085f }, Catalogue.Col("d6342f"), 8);
            Show(shaftRoot, sg);
            // Boule roulante centrée en (0,0,0) : avec tip.y = 0,020 m, elle effleure exactement le sol quelle que soit l'inclinaison.
            var tipRoot = Node("Boule", root);
            var tg = new Forme();
            tg.Ball("plastic", Vector3.zero, Vector3.one * 0.020f, pale, null, 10);
            Show(tipRoot, tg);
            return new StickPart { Side = s, Root = root, Shaft = shaftRoot, Tip = tipRoot };
        }

        StickPart Crutch(int s, Color frame, Color dark, Color pale)
        {
            var root = Node("Béquille", Root.transform);
            // Poignée horizontale centrée dans la paume (0,0,0), reliée au tube à l'arrière (-0,056) loin du poignet.
            var hg = new Forme();
            hg.Tube("plastic", new[] { new Vector3(0, 0, -0.056f), new Vector3(0, 0, 0.046f) }, new[] { 0.0155f, 0.016f }, dark, 10);
            Show(root, hg);
            // Tige basse du raccord arrière de la poignée jusqu'au sol (longueur unitaire le long de -Y).
            var shaftRoot = Node("Tige", root);
            var sg = new Forme();
            sg.Tube("metal", new[] { Vector3.zero, new Vector3(0, -0.54f, 0) }, new[] { 0.013f, 0.013f }, frame, 8);
            sg.Tube("metal", new[] { new Vector3(0, -0.52f, 0), new Vector3(0, -1f, 0) }, new[] { 0.010f, 0.010f }, pale, 8);
            Show(shaftRoot, sg);
            // Embout caoutchouc au sol.
            var tipRoot = Node("Embout", root);
            var tg = new Forme();
            tg.Tube("plastic", new[] { new Vector3(0, 0.048f, 0), Vector3.zero }, new[] { 0.015f, 0.021f }, dark, 10);
            Show(tipRoot, tg);
            // Montant d'avant-bras (longueur unitaire le long de +Y), relié au dos du brassard.
            var upperRoot = Node("Montant", root);
            var ug = new Forme();
            ug.Tube("metal", new[] { Vector3.zero, new Vector3(0, 1f, 0) }, new[] { 0.012f, 0.0115f }, frame, 8);
            Show(upperRoot, ug);
            // Brassard ouvert vers l'avant (+Z), centré sur l'axe réel de l'avant-bras juste sous le coude.
            const float baseR = 0.056f;
            var cuffRoot = Node("Brassard", root);
            var cg = new Forme();
            cg.Ring("plastic", Vector3.zero, baseR, 0.0105f, dark, Rot(90), Mathf.PI * 0.78f, Mathf.PI * 2.22f, 22);
            Show(cuffRoot, cg);
            return new StickPart { Side = s, Root = root, Shaft = shaftRoot, Tip = tipRoot, Upper = upperRoot, Cuff = cuffRoot, BaseRadius = baseR };
        }

        void Walker(Color frame, Color dark)
        {
            _frame = Node("Cadre", Root.transform);
            var g = new Forme();
            for (int s = -1; s < 2; s += 2)
            {
                float x = 0.27f * s;
                g.Tube("metal", new[] { new Vector3(x, 0.05f, 0.04f), new Vector3(x, Grip - 0.03f, 0.13f), new Vector3(x, Grip, 0.18f), new Vector3(x, Grip, 0.36f), new Vector3(x, Grip - 0.04f, 0.42f), new Vector3(x, 0.09f, 0.54f) }, new[] { 0.013f, 0.013f, 0.013f, 0.013f, 0.013f, 0.013f }, frame, 8);
                g.Tube("plastic", new[] { new Vector3(x, Grip, 0.17f), new Vector3(x, Grip, 0.32f) }, new[] { 0.019f, 0.019f }, dark, 10);
                g.Tube("plastic", new[] { new Vector3(x, 0, 0.034f), new Vector3(x, 0.06f, 0.041f) }, new[] { 0.024f, 0.017f }, dark, 10);
                g.Tube("metal", new[] { new Vector3(x, 0.36f, 0.083f), new Vector3(x, 0.36f, 0.487f) }, new[] { 0.01f, 0.01f }, frame, 6);
            }
            foreach (float y in new[] { 0.42f, 0.66f }) g.Tube("metal", new[] { new Vector3(-0.27f, y, 0.42f + (Grip - 0.04f - y) * 0.19f), new Vector3(0.27f, y, 0.42f + (Grip - 0.04f - y) * 0.19f) }, new[] { 0.012f, 0.012f }, frame, 8);
            Show(_frame, g);
            for (int s = -1; s < 2; s += 2)
            {
                var hub = Node("Roue", _frame);
                hub.localPosition = Rep.V(new Vector3(0.3f * s, 0.075f, 0.545f));
                var w = new Forme();
                w.Ring("cloth", Vector3.zero, 0.06f, 0.015f, dark, Rot(0, 90), 0, 2 * Mathf.PI, 22);
                w.Drum("plastic", new Vector3(-0.007f, 0, 0), 0.05f, 0.014f, frame, Rot(0, 0, -90), 16);
                w.Tube("metal", new[] { new Vector3(0, -0.045f, 0), new Vector3(0, 0.045f, 0) }, new[] { 0.01f, 0.01f }, Color.white, 6);
                _wheels.Add(Show(hub, w));
            }
        }

        Transform Node(string name, Transform up)
        {
            var t = new GameObject(name) { layer = Root.layer }.transform;
            t.SetParent(up, false);
            return t;
        }

        Transform Show(Transform up, Forme g)
        {
            var (mesh, mats) = g.Build();
            _mine.Add(mesh);
            var r = Formes.Show(up, "Pièce", mesh, true, mats);
            r.gameObject.layer = Root.layer;
            return r.transform;
        }

        public void Free()
        {
            foreach (var o in _mine) Object.Destroy(o);
            if (Root != null)
            {
                Root.SetActive(false);
                Object.Destroy(Root);
            }
        }

        /// Calcule la pose IK d'une main dont la paume entoure exactement `grip` (poignée de rayon `radius`).
        static Corps.Main_ Grasp(Vector3 grip, Vector3 elbow, Vector3 fingers, Vector3 palm, float handLen, float radius, float along = 0.74f)
        {
            var f = fingers.normalized;
            var p = (palm - f * Vector3.Dot(palm, f)).normalized;
            return new Corps.Main_
            {
                At = grip - f * (handLen * along) - p * (radius + 0.012f),
                Elbow = elbow,
                Fingers = f,
                Palm = p,
            };
        }

        /// Mesures utiles du squelette au repos (épaules, bras, hanches), compatibles YAM et VRoid.
        static void Morph(Corps body, out float shY, out float shZ, out float shHalf, out float l1, out float l2, out float hipY, out float palm)
        {
            if (body != null && body.HasArms)
            {
                var shL = body.RestBone(Poses.LArm);
                var shR = body.RestBone(Poses.RArm);
                shY = (shL.y + shR.y) * 0.5f;
                shZ = (shL.z + shR.z) * 0.5f;
                shHalf = Mathf.Max(Mathf.Abs(shL.x - shR.x) * 0.5f, 0.12f);
                l1 = body.Segment(Poses.LArm);
                l2 = body.Segment(Poses.LArm + 1);
                hipY = body.RestBone(Poses.Hips).y;
                palm = body.Palm;
            }
            else
            {
                float k = (body?.Height ?? Tall) / Tall;
                (shY, shZ, shHalf, l1, l2, hipY, palm) = (1.32f * k, 0, 0.17f * k, 0.26f * k, 0.24f * k, 0.90f * k, 0.075f * k);
            }
        }

        /// Étape 1 (avant `Corps.Step`) : calcule les dimensions adaptées à l'avatar et place les cibles IK des mains.
        public void Step(float delta, float phase, float pace, bool left, bool right, Corps body, float floor)
        {
            float height = body?.Height ?? Tall;
            float k = height / Tall, a = phase * 2 * Mathf.PI;
            _swing += delta * pace;
            Root.transform.localPosition = Vector3.up * floor;
            _held[0] = Mathf.MoveTowards(_held[0], left ? 1 : 0, delta * 3);
            _held[1] = Mathf.MoveTowards(_held[1], right ? 1 : 0, delta * 3);
            Morph(body, out float shY, out float shZ, out float shHalf, out float l1, out float l2, out float hipY, out float palm);
            float arm = l1 + l2;
            var hands = body?.Carry;

            if (_frame != null)
            {
                // Déambulateur : hauteur, largeur et profondeur calées sur les bras et les mains de l'avatar, coudes pliés vers l'avant.
                float w = Mathf.SmoothStep(0, 1, Mathf.Max(_held[0], _held[1]));
                float gripX = Mathf.Clamp(shHalf + 0.085f, 0.23f, 0.34f);
                float gripY = Mathf.Clamp(shY - arm * 0.80f, Mathf.Max(0.56f, hipY - 0.08f), shY - l1 * 0.72f);
                float gripZ = Mathf.Clamp(shZ + arm * 0.56f, 0.24f, 0.38f);
                float sy = gripY / Grip, sx = gripX / 0.27f;
                _frame.localScale = new Vector3(sx, sy, sy);
                float zOn = gripZ - 0.245f * sy;
                // Lâché, le déambulateur attend juste derrière.
                _frame.localPosition = Rep.V(0, 0, Mathf.Lerp(-0.85f * sy, zOn, w));
                foreach (var t in _wheels) t.Rotate(Vector3.right, delta * pace * Pas.Walk / (0.075f * sy) * Mathf.Rad2Deg, Space.Self);
                if (hands != null)
                    for (int i = 0; i < 2; i++)
                    {
                        if (!(i == 0 ? left : right) || w <= 0.9f) continue;
                        int s = i == 0 ? 1 : -1;
                        hands[i] = Grasp(new Vector3(s * gripX, gripY + floor, gripZ), new Vector3(s * 0.45f, -0.68f, -0.58f), new Vector3(-s * 0.10f, -0.34f, 0.93f), new Vector3(-s * 0.35f, -0.92f, -0.14f), palm, 0.019f);
                    }
                return;
            }

            foreach (var p in _sticks)
            {
                int s = p.Side, i = s > 0 ? 0 : 1;
                float w = Mathf.SmoothStep(0, 1, _held[i]), wave = Mathf.Sin(a) * -s * pace, lift = Mathf.Max(0, Mathf.Cos(a) * -s) * 0.045f * pace;
                if (Kind == "aid_canne_blanche")
                {
                    // Avant-bras légèrement fléchi vers l'avant, balayage doux au ras du sol.
                    float turn = Mathf.Sin(_swing * 2 * Mathf.PI / 1.24f) * 0.36f * pace;
                    float gx = -Mathf.Clamp(shHalf * 0.45f, 0.06f, 0.11f);
                    float gy = Mathf.Clamp(shY - l1 * 0.86f - l2 * 0.28f, Mathf.Max(0.62f, hipY - 0.02f), shY - l1 * 0.65f);
                    float gz = shZ + arm * 0.52f;
                    var grip = new Vector3(gx, gy, gz);
                    float far = Mathf.Clamp(gy * 0.92f, 0.72f, 1.08f);
                    var tip = new Vector3(gx + Mathf.Sin(turn) * far, 0.020f, gz + Mathf.Cos(turn) * far);
                    p.WantGrip = grip;
                    p.WantTip = tip;
                    p.ParkGrip = new Vector3(0.43f * s * k, Long * k, -0.03f);
                    p.ParkTip = new Vector3(0.43f * s * k, 0.020f, -0.03f);
                    if (hands != null && (s > 0 ? left : right) && w >= 0.9f)
                    {
                        var caneDown = (tip - grip).normalized;
                        var f = Vector3.Slerp(new Vector3(0.14f, -0.32f, 0.93f).normalized, caneDown, 0.62f).normalized;
                        hands[i] = Grasp(grip + Vector3.up * floor, new Vector3(-0.55f, -0.68f, -0.48f), f, new Vector3(0.95f, -0.28f, 0.04f), palm, 0.0135f, 0.62f);
                    }
                }
                else if (Kind == "aid_canne")
                {
                    float gx = -(shHalf + 0.085f);
                    float gy = Mathf.Clamp(shY - arm * 0.86f, Mathf.Max(0.54f, hipY - 0.12f), shY - l1 * 0.8f);
                    float gz = shZ + 0.14f + 0.085f * wave;
                    var grip = new Vector3(gx, gy, gz);
                    var tip = new Vector3(gx - 0.025f, lift, gz + 0.03f + 0.11f * wave);
                    p.WantGrip = grip;
                    p.WantTip = tip;
                    p.ParkGrip = new Vector3(-0.43f * k, gy, -0.03f);
                    p.ParkTip = new Vector3(-0.43f * k, 0, -0.03f);
                    if (hands != null && right && w >= 0.9f)
                        hands[i] = Grasp(grip + Vector3.up * floor, new Vector3(-0.48f, -0.58f, -0.66f), new Vector3(0.08f, -0.18f, 0.98f), new Vector3(0.28f, -0.95f, -0.10f), palm, 0.016f);
                }
                else
                {
                    // Béquilles d'avant-bras : écartement et hauteur calés sur la morphologie de l'avatar.
                    float armR = body?.ArmRadius ?? 0.045f * k;
                    p.CuffRadius = Mathf.Clamp(armR + 0.010f, 0.040f, 0.070f);
                    float gx = s * Mathf.Clamp(shHalf + 0.095f, 0.23f, 0.34f);
                    float gy = Mathf.Clamp(shY - arm * 0.84f, Mathf.Max(0.54f, hipY - 0.10f), shY - l1 * 0.78f);
                    float gz = shZ + 0.135f + 0.08f * wave;
                    var grip = new Vector3(gx, gy, gz);
                    var tip = new Vector3(gx + s * 0.055f, lift, gz + 0.045f + 0.11f * wave);
                    p.WantGrip = grip;
                    p.WantTip = tip;
                    p.ParkGrip = new Vector3(0.43f * s * k, gy, -0.03f);
                    p.ParkTip = new Vector3(0.43f * s * k, 0, -0.03f);
                    if (hands != null && (s > 0 ? left : right) && w >= 0.9f)
                        hands[i] = Grasp(grip + Vector3.up * floor, new Vector3(s * 0.45f, -0.58f, -0.68f), new Vector3(-s * 0.08f, -0.32f, 0.94f), new Vector3(-s * 0.34f, -0.93f, -0.10f), palm, 0.016f, 0.68f);
                }
            }
            // Placement provisoire avant `Corps.Step` (affiné ensuite dans `Align`).
            Align(body, floor);
        }

        /// Étape 2 (juste après `Corps.Step`) : ancre directement cannes et béquilles sur les os réels de la main et de l'avant-bras.
        public void Align(Corps body, float floor)
        {
            if (_frame != null || body == null) return;
            bool hasArms = body.HasArms;
            float palm = body.Palm;
            foreach (var p in _sticks)
            {
                int s = p.Side, i = s > 0 ? 0 : 1;
                float w = Mathf.SmoothStep(0, 1, _held[i]);
                float r = Kind == "aid_canne_blanche" ? 0.0135f : 0.016f;
                float along = Kind == "aid_canne_blanche" ? 0.62f : Kind == "aid_bequilles" ? 0.68f : 0.74f;
                Vector3 grip = Vector3.Lerp(p.ParkGrip, p.WantGrip, w);
                Vector3 tip = Vector3.Lerp(p.ParkTip, p.WantTip, w);
                Vector3 handFwd = Vector3.forward;
                Vector3 wrist = Vector3.zero, elbow = Vector3.zero;
                bool live = hasArms && w > 0.05f;
                if (live)
                {
                    var (hw, hf, hp) = body.HandPose(s);
                    wrist = hw - Vector3.up * floor;
                    elbow = body.PoseBone(s > 0 ? Poses.LArm + 1 : Poses.RArm + 1) - Vector3.up * floor;
                    var liveGrip = wrist + hf * (palm * along) + hp * (r + 0.012f);
                    grip = Vector3.Lerp(p.ParkGrip, liveGrip, w);
                    handFwd = hf;
                }

                if (Kind == "aid_canne_blanche")
                {
                    var up = (grip - tip).normalized;
                    if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
                    var ahead = Vector3.Cross(Vector3.right, up);
                    if (ahead.sqrMagnitude < 1e-6f) ahead = Vector3.forward;
                    ahead.Normalize();
                    p.Root.localPosition = Rep.V(grip);
                    p.Root.localRotation = Rep.Q(Quaternion.LookRotation(ahead, up));
                    float len = Vector3.Distance(grip, tip);
                    float shaftLen = Mathf.Max(len - 0.13f - 0.020f, 0.05f);
                    p.Shaft.localScale = new Vector3(1, shaftLen, 1);
                    p.Tip.localPosition = Rep.V(0, -len, 0);
                    continue;
                }

                if (Kind == "aid_canne")
                {
                    var up = (grip - tip).normalized;
                    if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
                    var ahead = Vector3.ProjectOnPlane(live ? handFwd : Vector3.forward, up);
                    if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.Cross(Vector3.right, up);
                    ahead.Normalize();
                    var q = Quaternion.LookRotation(ahead, up);
                    p.Root.localPosition = Rep.V(grip);
                    p.Root.localRotation = Rep.Q(q);
                    // Tige de la base de la poignée jusqu'au haut de l'embout posé au sol.
                    var topAt = grip + q * new Vector3(0, -0.004f, -0.008f);
                    var dir = tip - topAt;
                    float len = Mathf.Max(dir.magnitude, 0.15f);
                    var invQ = Quaternion.Inverse(q);
                    var localDown = (invQ * dir).normalized;
                    p.Shaft.localPosition = Rep.V(0, -0.004f, -0.008f);
                    p.Shaft.localRotation = Rep.Q(Quaternion.FromToRotation(Vector3.down, localDown));
                    p.Shaft.localScale = new Vector3(1, Mathf.Max(len - 0.03f, 0.1f), 1);
                    p.Tip.localPosition = Rep.V(invQ * (tip - grip));
                    p.Tip.localRotation = Rep.Q(Quaternion.FromToRotation(Vector3.down, localDown));
                    continue;
                }

                // Béquille d'avant-bras : poignée dans la paume, tige basse jusqu'au sol, montant + brassard sur l'axe réel de l'avant-bras.
                Vector3 foreDir, foreCenter;
                float foreLen;
                if (live && (elbow - wrist).sqrMagnitude > 1e-4f)
                {
                    foreDir = (elbow - wrist).normalized;
                    foreLen = Vector3.Distance(elbow, wrist);
                    foreCenter = wrist + foreDir * (foreLen * 0.58f);
                }
                else
                {
                    foreDir = new Vector3(0, 0.94f, -0.34f).normalized;
                    foreLen = 0.24f;
                    foreCenter = grip + foreDir * 0.21f;
                }
                var parkDir = new Vector3(0, 0.94f, -0.34f).normalized;
                foreDir = Vector3.Slerp(parkDir, foreDir, w).normalized;
                foreCenter = Vector3.Lerp(p.ParkGrip + parkDir * 0.21f, foreCenter, w);

                var shaftUp = (grip - tip).normalized;
                if (shaftUp.sqrMagnitude < 1e-6f) shaftUp = Vector3.up;
                var gripAhead = Vector3.ProjectOnPlane(live ? handFwd : Vector3.forward, shaftUp);
                if (gripAhead.sqrMagnitude < 1e-4f) gripAhead = Vector3.Cross(Vector3.right, shaftUp);
                gripAhead.Normalize();
                var qGrip = Quaternion.LookRotation(gripAhead, shaftUp);
                var invGrip = Quaternion.Inverse(qGrip);
                p.Root.localPosition = Rep.V(grip);
                p.Root.localRotation = Rep.Q(qGrip);

                // Point d'attache arrière de la poignée, sous et derrière le poignet.
                var jointW = grip + qGrip * new Vector3(0, 0, -0.056f);
                var lowVec = tip - jointW;
                float lowLen = Mathf.Max(lowVec.magnitude, 0.15f);
                var lowLocalDir = (invGrip * lowVec).normalized;
                p.Shaft.localPosition = Rep.V(0, 0, -0.056f);
                p.Shaft.localRotation = Rep.Q(Quaternion.FromToRotation(Vector3.down, lowLocalDir));
                p.Shaft.localScale = new Vector3(1, Mathf.Max(lowLen - 0.03f, 0.1f), 1);
                p.Tip.localPosition = Rep.V(invGrip * (tip - grip));
                p.Tip.localRotation = Rep.Q(Quaternion.FromToRotation(Vector3.down, lowLocalDir));

                // Brassard centré sur l'avant-bras juste sous le coude, ouvert vers l'avant.
                var cuffAhead = Vector3.ProjectOnPlane(gripAhead, foreDir);
                if (cuffAhead.sqrMagnitude < 1e-4f) cuffAhead = Vector3.ProjectOnPlane(Vector3.forward, foreDir);
                if (cuffAhead.sqrMagnitude < 1e-4f) cuffAhead = Vector3.Cross(Vector3.right, foreDir);
                cuffAhead.Normalize();
                var qCuff = Quaternion.LookRotation(cuffAhead, foreDir);
                float scaleR = p.CuffRadius / p.BaseRadius;
                p.Cuff.localPosition = Rep.V(invGrip * (foreCenter - grip));
                p.Cuff.localRotation = Rep.Q(invGrip * qCuff);
                p.Cuff.localScale = Vector3.one * scaleR;

                // Montant métallique reliant l'arrière de la poignée au dos du brassard, le long de l'arrière de l'avant-bras (sans le traverser).
                var cuffBackW = foreCenter - cuffAhead * p.CuffRadius;
                var upVec = cuffBackW - jointW;
                float upLen = Mathf.Max(upVec.magnitude, 0.08f);
                var upLocalDir = (invGrip * upVec).normalized;
                p.Upper.localPosition = Rep.V(0, 0, -0.056f);
                p.Upper.localRotation = Rep.Q(Quaternion.FromToRotation(Vector3.up, upLocalDir));
                p.Upper.localScale = new Vector3(1, upLen, 1);
            }
        }

        /// Main refermée sur une poignée horizontale, dans le sens de la marche.
        public static Corps.Main_ Along(int s, Vector3 grip) => Grasp(grip, new Vector3(s * 0.45f, -0.65f, -0.6f), new Vector3(-s * 0.1f, -0.35f, 0.93f), new Vector3(-s * 0.35f, -0.92f, -0.14f), 0.075f, 0.018f);

        /// Main à plat contre le dossier d'un fauteuil sans poignées.
        public static Corps.Main_ Against(int s, Vector3 back, float palm = 0.075f) => new Corps.Main_ { At = back + new Vector3(0, -palm * 0.6f, -0.03f), Elbow = new Vector3(s * 0.6f, -0.7f, -0.45f), Fingers = new Vector3(-s * 0.15f, 1, 0.12f), Palm = new Vector3(0, -0.12f, 1), Close = -1 };

        /// Main posée sur une poignée de poussée, le poignet en arrière.
        public static Corps.Main_ Behind(int s, Vector3 grip, float palm = 0.075f) => new Corps.Main_ { At = grip + new Vector3(s * 0.012f, palm * 0.6f, -palm * 0.66f), Elbow = new Vector3(s * 0.6f, -0.7f, -0.45f), Fingers = new Vector3(-s * 0.25f, -0.55f, 0.85f), Palm = new Vector3(-s * 0.45f, -0.85f, -0.2f) };
    }
}
