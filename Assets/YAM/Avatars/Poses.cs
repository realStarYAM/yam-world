using System;
using System.Collections.Generic;
using UnityEngine;
using static Yam.Calc;

namespace Yam
{
    /// Pose d'un squelette humanoïde de référence : rotation de chaque os et position du bassin.
    public class Pose
    {
        public readonly Quaternion[] Q = new Quaternion[Poses.Count];
        public Vector3 Hip;
        public float Free; // 1 : geste enregistré, le corps peut toucher le sol autrement que par les pieds

        public void Clear()
        {
            for (int i = 0; i < Q.Length; i++) Q[i] = Quaternion.identity;
            Hip = Vector3.zero;
            Free = 0;
        }

        /// Mélange vers `o`. `upper` : seulement le haut du corps.
        public void Mix(Pose o, float k, bool upper = false)
        {
            if (k <= 0) return;
            for (int i = 0; i < Q.Length; i++)
                if (!upper || Poses.Upper[i]) Q[i] = Quaternion.Slerp(Q[i], o.Q[i], k);
            if (upper) return;
            Hip = Vector3.Lerp(Hip, o.Hip, k);
            Free = Mathf.Lerp(Free, o.Free, k);
        }

        public void Copy(Pose o) { Array.Copy(o.Q, Q, Q.Length); Hip = o.Hip; Free = o.Free; }
    }

    /// Animations écrites sous forme de poses calculées, identiques à celles de la v0.5.
    /// Repos en T, face à +Z, main gauche vers +X.
    public static class Poses
    {
        public const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, LArm = 5, RArm = 8, LLeg = 11, RLeg = 14, Count = 17;
        public static readonly string[] Names = { "Hips", "Spine", "Chest", "Neck", "Head", "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "RightUpperLeg", "RightLowerLeg", "RightFoot" };
        public static readonly int[] Up = { -1, 0, 1, 2, 3, 2, 5, 6, 2, 8, 9, 0, 11, 12, 0, 14, 15 };
        public static readonly bool[] Upper = { false, true, true, true, true, true, true, true, true, true, true, false, false, false, false, false, false };

        static readonly Dictionary<string, float> Lengths = new Dictionary<string, float>
        {
            ["duo_calin_a"] = 5, ["duo_calin_b"] = 5, ["duo_bisou_a"] = 4, ["duo_bisou_b"] = 4, ["duo_embrasser_a"] = 4.4f, ["duo_embrasser_b"] = 4.4f, ["duo_amour_a"] = 4.4f, ["duo_amour_b"] = 4.4f, ["duo_danse_a"] = 9, ["duo_danse_b"] = 9,
            ["idle"] = 4.4f, ["walk"] = 0.62f, ["run"] = 0.46f, ["sit"] = 3.2f, ["drive"] = 3.6f, ["ride"] = 3.6f, ["steer"] = 3.2f, ["dance"] = 1.9f, ["chair_idle"] = 3, ["chair_push"] = 0.9f, ["chair_dance"] = 2.4f, ["dance_robot"] = 4, ["dance_wave"] = 2.8f, ["dance_step"] = 2.2f, ["dance_royale"] = 3.2f,
        };

        public static float Length(string id) => Lengths.TryGetValue(id, out float l) ? l : 3;
        public static bool Known(string emote) => Array.IndexOf(new[] { "wave", "laugh", "love", "clap", "jump", "sad", "sleep", "cheer", "bow", "vip_salut" }, emote) >= 0 || emote.StartsWith("duo_");

        /// Danses calculées, vendues dans YAM Shop.
        public static bool Dances(string dance) => dance != "" && Lengths.ContainsKey("dance_" + dance);

        /// s = +1 à gauche, -1 à droite. down : bras baissé ; swing : avant (+) ou arrière (-).
        static void Arm(Pose p, int s, float down, float swing, float bend, float lift = 0)
        {
            int i = s > 0 ? LArm : RArm;
            p.Q[i] = Rot(-swing) * Rot(0, 0, -s * down);
            p.Q[i + 1] = Rot(0, -s * bend) * Rot(0, 0, s * lift);
        }

        static void Leg(Pose p, int s, float swing, float knee, float foot = 0, float spread = 0)
        {
            int i = s > 0 ? LLeg : RLeg;
            p.Q[i] = Rot(-swing, 0, s * spread);
            p.Q[i + 1] = Rot(knee);
            p.Q[i + 2] = Rot(foot);
        }

        /// Monte au début du geste, tient, puis redescend.
        static float Hold(float k) => Calc.Step(0.12f, 0.3f, k) * (1 - Calc.Step(0.78f, 0.96f, k));

        /// Écrit dans `p` la pose de l'animation `id` à l'instant k, entre 0 et 1.
        public static void Write(Pose p, string id, float k)
        {
            p.Clear();
            const float tau = 2 * Mathf.PI;
            float a = k * tau, breath = Mathf.Sin(a);
            Arm(p, 1, 74, 4, 14);
            Arm(p, -1, 74, 4, 14);
            switch (id)
            {
                case "idle":
                    p.Q[Chest] = Rot(breath * 1.2f);
                    p.Q[Head] = Rot(-breath, breath * 4);
                    // Coudes souples, bras un peu écartés, un côté légèrement en avance sur l'autre.
                    Arm(p, 1, 71 - breath * 1.6f, 5 + Mathf.Sin(a - 0.6f) * 1.6f, 24 + breath * 2);
                    Arm(p, -1, 71 - Mathf.Sin(a - 0.5f) * 1.6f, 3 + Mathf.Sin(a - 1.3f) * 1.6f, 21 + Mathf.Sin(a - 0.5f) * 2);
                    // Le poids passe doucement d'une jambe à l'autre.
                    p.Hip = new Vector3(breath * 0.006f, breath * 0.003f, 0);
                    p.Q[Hips] = Rot(0, 0, breath * 0.7f);
                    p.Q[Spine] = Rot(0, 0, breath * -1.1f);
                    for (int s = -1; s < 2; s += 2) Leg(p, s, 1, 2.5f, -1.5f, breath * -0.7f + s * 1.2f);
                    break;
                case "walk":
                case "run":
                    bool run = id == "run";
                    for (int s = -1; s < 2; s += 2)
                    {
                        float w = breath * s, amp = run ? 44 : 30;
                        // Jambe qui avance (cos > 0) : genou plié, pied levé. Jambe d'appui : presque tendue.
                        float knee = Mathf.Max(0, Mathf.Cos(a) * s) * (run ? 92 : 56) + (run ? 14 : 6);
                        // Le pied se pose par le talon, reste à plat, puis pousse sur la pointe.
                        float sole = Mathf.Lerp(-12, 26, 0.5f - 0.5f * w) - 7;
                        Leg(p, s, w * amp, knee, Mathf.Clamp(w * amp - knee + sole, -38, 32));
                        // Le bras suit la jambe opposée avec un léger retard ; le coude plie davantage vers l'avant.
                        float back = -Mathf.Sin(a - 0.25f) * s;
                        Arm(p, s, (run ? 66 : 70) - Mathf.Abs(back) * 3, back * (run ? 50 : 27) + (run ? 0 : 3), (run ? 76 : 24) + Mathf.Max(back, 0) * 16);
                    }
                    // Le bassin bascule du côté de la jambe levée, le buste compense.
                    p.Q[Hips] = Rot(run ? 9 : 2, breath * 6, Mathf.Cos(a) * -2.6f);
                    p.Q[Chest] = Rot(3 + Mathf.Abs(breath) * 1.2f, -breath * 9, Mathf.Cos(a) * 2.2f);
                    p.Q[Head] = Rot(run ? -8 : -2, breath * 4);
                    p.Hip = new Vector3(Mathf.Cos(a) * -0.009f, Mathf.Abs(Mathf.Cos(a)) * (run ? 0.05f : 0.025f) - 0.015f, 0);
                    break;
                case "sit":
                    for (int s = -1; s < 2; s += 2) { Leg(p, s, 86, 84, 0, 4); Arm(p, s, 62, 34, 26); }
                    p.Q[Chest] = Rot(breath * 1.4f);
                    p.Q[Head] = Rot(0, breath * 7);
                    break;
                case "drive":
                    for (int s = -1; s < 2; s += 2) { Leg(p, s, 80, 62, -6, 3); Arm(p, s, 66, 62, 30 + breath); }
                    p.Q[Chest] = Rot(-5 + breath);
                    p.Q[Head] = Rot(4, breath * 5);
                    break;
                case "ride":
                    // À califourchon, buste penché vers le guidon, tête relevée.
                    for (int s = -1; s < 2; s += 2) { Leg(p, s, 62, 104, 12, 26); Arm(p, s, 52, 74, 16 + breath); }
                    p.Q[Hips] = Rot(14);
                    p.Q[Spine] = Rot(14 + breath * 0.6f);
                    p.Q[Chest] = Rot(10);
                    p.Q[Head] = Rot(-26, breath * 3);
                    break;
                case "steer":
                    // Joystick à droite, main gauche sur l'accoudoir.
                    for (int s = -1; s < 2; s += 2) Leg(p, s, 78, 70, 0, 3);
                    Arm(p, 1, 60, 30 + breath, 40);
                    Arm(p, -1, 62, 34 + breath, 34);
                    p.Q[Chest] = Rot(2 + breath);
                    p.Q[Head] = Rot(-2, breath * 5);
                    break;
                case "dance":
                    float b = Mathf.Sin(a * 2);
                    for (int s = -1; s < 2; s += 2)
                    {
                        Leg(p, s, Mathf.Max(0, b * s) * 34, Mathf.Max(0, b * s) * 52 + 8, 0, 6);
                        Arm(p, s, -18 - b * s * 26, 10, 40 + 16 * b * s, 34);
                    }
                    p.Q[Hips] = Rot(0, breath * 22, b * 9);
                    p.Q[Chest] = Rot(0, -breath * 12, -b * 10);
                    p.Q[Head] = Rot(4 * Mathf.Abs(b), 0, b * 9);
                    p.Hip = new Vector3(b * 0.045f, Mathf.Abs(b) * 0.04f - 0.01f, 0);
                    break;
                case "chair_idle":
                case "chair_push":
                case "chair_dance":
                    bool dance = id == "chair_dance", push = id == "chair_push";
                    for (int s = -1; s < 2; s += 2)
                    {
                        Leg(p, s, 78, 70, 0, 3);
                        if (dance) Arm(p, s, -14 - Mathf.Sin(a * 2) * s * 26, 10, 40, 34);
                        else if (push) Arm(p, s, 52, 12 + breath * 34, 52 - Mathf.Cos(a) * 22);
                        else Arm(p, s, 60, 26 + breath, 46);
                    }
                    p.Q[Chest] = Rot(push ? 2 + (0.5f + 0.5f * breath) * 4 : breath * 1.2f, 0, dance ? Mathf.Sin(a * 2) * 10 : 0);
                    p.Q[Head] = Rot(-4, push || dance ? 0 : breath * 6, dance ? -Mathf.Sin(a * 2) * 8 : 0);
                    break;
                case "wave":
                    Arm(p, -1, -38, 0, 0, 52 + Mathf.Sin(k * tau * 5) * 24);
                    p.Q[Head] = Rot(0, 0, -7);
                    break;
                case "laugh":
                    float q = Mathf.Sin(k * tau * 9);
                    p.Q[Chest] = Rot(-6 + q * 3);
                    p.Q[Head] = Rot(-14 + q * 3);
                    Arm(p, 1, 60, 40, 96);
                    Arm(p, -1, 60, 40, 96);
                    break;
                case "love":
                    p.Q[Head] = Rot(4, 0, Mathf.Sin(a * 2) * 9);
                    Arm(p, 1, 48, 52, 104);
                    Arm(p, -1, 48, 52, 104);
                    break;
                case "clap":
                    float c = Mathf.Abs(Mathf.Sin(k * tau * 4));
                    for (int s = -1; s < 2; s += 2) Arm(p, s, 40, 62, 58 + 34 * (1 - c));
                    p.Q[Head] = Rot(-4);
                    break;
                case "jump":
                    float j = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 5));
                    for (int s = -1; s < 2; s += 2) { Arm(p, s, -30 * j + 20 * (1 - j), 0, 10, 20); Leg(p, s, 24 * (1 - j), 44 * (1 - j)); }
                    p.Hip = new Vector3(0, j * 0.4f - 0.04f * (1 - j), 0);
                    break;
                case "sad":
                    p.Q[Chest] = Rot(14);
                    p.Q[Head] = Rot(24 + breath * 2, breath * 6);
                    Arm(p, 1, 80, 10, 6);
                    Arm(p, -1, 80, 10, 6);
                    break;
                case "cheer":
                    // Les deux poings montent, le corps rebondit.
                    float up = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 5));
                    for (int s = -1; s < 2; s += 2) Arm(p, s, -42 - up * 22, 6, 18 + up * 10, 26);
                    p.Q[Chest] = Rot(-6 - up * 4);
                    p.Q[Head] = Rot(-10 - up * 4);
                    break;
                case "bow":
                    // Une main sur le cœur, l'autre ouverte, puis le buste s'incline et se relève.
                    float dip = Mathf.Sin(Mathf.Clamp01(k * 1.15f) * Mathf.PI);
                    p.Q[Spine] = Rot(20 * dip);
                    p.Q[Chest] = Rot(24 * dip);
                    p.Q[Head] = Rot(16 * dip);
                    Arm(p, -1, 52, 46, 100);
                    Arm(p, 1, 74 - 44 * dip, -8 * dip, 14);
                    break;
                case "vip_salut":
                    // Une main sur la hanche, l'autre monte en grand cercle puis salue doucement.
                    float rise = Mathf.Sin(Mathf.Clamp01(k * 1.1f) * Mathf.PI), soft2 = Mathf.Sin(k * Mathf.PI * 6) * rise;
                    Arm(p, 1, 48, -12, 96);
                    Arm(p, -1, 70 - 118 * rise, 10 * rise, 14 + 14 * rise + soft2 * 16, 10 * rise);
                    p.Q[Chest] = Rot(-4 * rise, 6 * rise, -3 * rise);
                    p.Q[Head] = Rot(-5 * rise + soft2 * 2, 8 * rise);
                    break;
                case "duo_calin_a":
                case "duo_calin_b":
                case "duo_bisou_a":
                case "duo_bisou_b":
                case "duo_embrasser_a":
                case "duo_embrasser_b":
                    // Le buste, la tête et les mains sont placés par « Embrace » dans Corps.
                    for (int s = -1; s < 2; s += 2) Arm(p, s, 74, 6, 14);
                    break;
                case "duo_amour_a":
                    // Une main sur le cœur, l'autre offerte.
                    p.Q[Chest] = Rot(7 * Hold(k));
                    p.Q[Head] = Rot(-4 * Hold(k), 0, Mathf.Sin(a) * 5);
                    break;
                case "duo_amour_b":
                    p.Q[Chest] = Rot(-3 * Hold(k));
                    p.Q[Head] = Rot(6 * Hold(k), 0, Mathf.Sin(a * 2) * 8);
                    break;
                case "duo_danse_a":
                case "duo_danse_b":
                    // Pas de côté, en miroir l'un de l'autre.
                    float lead = Mathf.Sin(a * 6) * (id == "duo_danse_a" ? 1 : -1);
                    for (int s = -1; s < 2; s += 2) { float lift = Mathf.Max(0, lead * s); Leg(p, s, 4 + 20 * lift, 8 + 34 * lift, -4 - 8 * lift, 4); }
                    p.Q[Hips] = Rot(0, 0, lead * 3);
                    p.Q[Chest] = Rot(-2, lead * 4, -lead * 4);
                    p.Q[Head] = Rot(-2, 0, lead * 5);
                    p.Hip = new Vector3(lead * 0.03f, Mathf.Abs(lead) * 0.012f - 0.012f, 0);
                    break;
                case "dance_royale":
                    // Grands arcs lents des bras, demi-tours du buste, pas glissés.
                    float arc = Mathf.Sin(a), glide = Mathf.Cos(a), twice = Mathf.Sin(a * 2);
                    Arm(p, 1, 18 - 46 * arc, 14, 16 + 12 * glide, 18 * arc);
                    Arm(p, -1, 18 + 46 * arc, 14, 16 - 12 * glide, -18 * arc);
                    p.Q[Hips] = Rot(0, 16 * glide, 4 * arc);
                    p.Q[Chest] = Rot(-4, 12 * glide, -6 * arc);
                    p.Q[Head] = Rot(-5, -14 * glide, -5 * arc);
                    for (int s = -1; s < 2; s += 2) { float lift = Mathf.Max(0, s * twice); Leg(p, s, 6 + 24 * lift, 12 + 40 * lift, -6 - 6 * lift, 6); }
                    p.Hip = new Vector3(0.07f * arc, -0.012f + 0.018f * Mathf.Abs(twice), 0);
                    break;
                case "dance_robot":
                    // Huit poses tenues, reliées par des gestes secs.
                    float eight = k * 8, hold = Calc.Step(0, 0.32f, eight % 1);
                    int beat = (int)eight % 8, prev = (beat + 7) % 8;
                    float Key(float[] v) => Mathf.Lerp(v[prev], v[beat], hold);
                    p.Q[Hips] = Rot(0, Key(new float[] { 0, 18, 18, 0, 0, -18, -18, 0 }));
                    p.Q[Chest] = Rot(Key(new float[] { 0, 0, 12, 0, 0, 0, 12, 0 }), Key(new float[] { 0, 10, 10, 0, 0, -10, -10, 0 }));
                    p.Q[Head] = Rot(0, Key(new float[] { 0, 24, -24, 0, 0, -24, 24, 0 }));
                    Arm(p, 1, Key(new float[] { 74, 10, 10, 60, 74, 60, 60, 10 }), 6, Key(new float[] { 14, 88, 88, 88, 14, 88, 40, 88 }), Key(new float[] { 0, 60, -60, 0, 0, 0, 0, 60 }));
                    Arm(p, -1, Key(new float[] { 74, 60, 60, 10, 74, 10, 10, 60 }), 6, Key(new float[] { 14, 88, 40, 88, 14, 88, 88, 88 }), Key(new float[] { 0, 0, 0, 60, 0, 60, -60, 0 }));
                    for (int s = -1; s < 2; s += 2) { float bent = Key(new float[] { 4, 12, 12, 4, 4, 12, 12, 4 }); Leg(p, s, bent, bent * 2, -bent, 5); }
                    break;
                case "dance_wave":
                    // L'onde passe d'une main à l'autre par les épaules.
                    float W(float late) => Mathf.Sin(a * 2 - late);
                    Arm(p, 1, 4 - W(1) * 20, 4, 6, W(0) * 30);
                    Arm(p, -1, 4 - W(2.4f) * 20, 4, 6, W(3.4f) * 30);
                    p.Q[Chest] = Rot(3, 0, W(1.7f) * 9);
                    p.Q[Head] = Rot(0, breath * 14, -W(1.7f) * 7);
                    p.Q[Hips] = Rot(0, 0, -W(1.7f) * 5);
                    for (int s = -1; s < 2; s += 2) { float soft = 8 + W(1.7f) * s * 7; Leg(p, s, soft, soft * 2, -soft, 5); }
                    p.Hip = new Vector3(W(1.7f) * 0.035f, 0, 0);
                    break;
                case "dance_step":
                    // Deux pas d'un côté, deux de l'autre, bras en balancier.
                    float pace = Mathf.Sin(a * 4), side = -Mathf.Cos(a);
                    for (int s = -1; s < 2; s += 2)
                    {
                        float lift = Mathf.Max(0, pace * s);
                        Leg(p, s, lift * 26, lift * 46 + 8, -lift * 8, 7);
                        Arm(p, s, 48 - pace * s * 14, pace * s * 30, 70);
                    }
                    p.Q[Chest] = Rot(5, -pace * 10, 0);
                    p.Q[Head] = Rot(-3, side * 12);
                    p.Hip = new Vector3(side * 0.08f, Mathf.Abs(pace) * 0.03f - 0.02f, 0);
                    break;
                case "sleep":
                    p.Q[Head] = Rot(20 + breath * 4, 0, 16);
                    p.Q[Chest] = Rot(6 + breath * 2);
                    break;
            }
        }
    }

    /// Enchaîne les animations : déplacement mélangé, états fondus, puis expression superposée.
    public class Mouvement
    {
        const float Fade = 0.22f, In = 0.18f, Out = 0.25f;
        public string State = "walk", Dance = ""; // danse enregistrée, ou "" pour la danse d'origine
        public float Speed, Push; // vitesse mélangée : 0 arrêt, 1 marche, 2 course
        public readonly Pose Now = new Pose();
        public float Phase => _step % 1; // pas en cours
        readonly Pose _a = new Pose(), _b = new Pose(), _old = new Pose();
        float _t = UnityEngine.Random.value * 5, _fade = 1, _step, _roll, _shotT, _shotK;
        string _shot = "", _was = "walk", _dance = "";
        float _danceT;
        bool _full, _over = true;

        public void Play(string id, bool full)
        {
            if (_shotK > 0) Leave();
            (_shot, _full, _shotT, _over) = (id, full, 0, false);
        }

        /// Quitte la position actuelle en douceur, geste en cours compris.
        void Leave()
        {
            _old.Copy(Now);
            _fade = _shotK = 0;
        }

        public void Stop() => _over = true;

        public void Step(float delta)
        {
            _t += delta;
            if (State != _was || Dance != _dance)
            {
                // Une danse remplace le geste en cours.
                if (State.EndsWith("dance")) { Leave(); _over = true; }
                else _old.Copy(Now);
                (_fade, _was, _dance, _danceT) = (0, State, Dance, 0);
            }
            switch (State)
            {
                case "walk":
                    // Les pas de la marche et de la course restent en phase pendant le mélange.
                    _step += delta / Mathf.Lerp(Poses.Length("walk"), Poses.Length("run"), Speed - 1);
                    Poses.Write(Now, "idle", _t / Poses.Length("idle") % 1);
                    if (Speed > 0.01f)
                    {
                        Poses.Write(_a, "walk", _step % 1);
                        if (Speed > 1.01f) { Poses.Write(_b, "run", _step % 1); _a.Mix(_b, Speed - 1); }
                        Now.Mix(_a, Mathf.Min(Speed, 1));
                    }
                    else _step = 0;
                    break;
                case "roll":
                    _roll += delta / Poses.Length("chair_push");
                    Poses.Write(Now, "chair_idle", _t / Poses.Length("chair_idle") % 1);
                    if (Push > 0.01f) { Poses.Write(_a, "chair_push", _roll % 1); Now.Mix(_a, Push); }
                    break;
                case "dance" when Gestes.Has(Dance):
                    Gestes.Write(Now, Dance, _danceT += delta);
                    break;
                case "dance" when Poses.Dances(Dance):
                    Poses.Write(Now, "dance_" + Dance, (_danceT += delta) / Poses.Length("dance_" + Dance) % 1);
                    break;
                case "roll_dance" when Poses.Dances(Dance):
                    Poses.Write(Now, "chair_idle", _t / Poses.Length("chair_idle") % 1);
                    Poses.Write(_a, "dance_" + Dance, (_danceT += delta) / Poses.Length("dance_" + Dance) % 1);
                    Now.Mix(_a, 1, true);
                    break;
                case "roll_dance" when Gestes.Has(Dance) && !Gestes.OnFloor(Dance):
                    // En fauteuil, le haut du corps danse.
                    Poses.Write(Now, "chair_idle", _t / Poses.Length("chair_idle") % 1);
                    Gestes.Write(_a, Dance, _danceT += delta);
                    Now.Mix(_a, 1, true);
                    break;
                default:
                    var id = State == "roll_dance" ? "chair_dance" : State;
                    Poses.Write(Now, id, _t / Poses.Length(id) % 1);
                    break;
            }
            if (_fade < 1)
            {
                _fade = Mathf.Min(1, _fade + delta / Fade);
                Now.Mix(_old, 1 - _fade);
            }
            _shotK = Mathf.MoveTowards(_shotK, _over ? 0 : 1, delta / (_over ? Out : In));
            bool made = Gestes.Has(_shot);
            if (_shotK <= 0 || !made && !Poses.Known(_shot)) return;
            _shotT += delta;
            if (made) Gestes.Write(_a, _shot, _shotT);
            else Poses.Write(_a, _shot, _shotT / Poses.Length(_shot) % 1);
            Now.Mix(_a, _shotK, !_full);
        }
    }
}
