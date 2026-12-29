using UnityEngine;

namespace Yam
{
    /// Partie du visage qui rejoint l'autre personne.
    public enum Contact { Head, Lips, Cheek }

    /// Ce qu'un corps doit atteindre pendant un câlin, un bisou ou un baiser. Tout est dans nos axes, repère du monde.
    public class Accroche
    {
        public Vector2 Place;      // cases : où le corps se tient
        public float Yaw;          // cap du corps ou du fauteuil
        public Vector3 At;         // point de contact
        public Vector3 Front, To;  // direction du visage, direction de l'autre personne
        public Contact With;
        public float Cheek;        // joue tendue : +1 à gauche, -1 à droite
        public float Roll, Pitch, Drop; // inclinaisons de la tête ; genoux pliés, en mètres
        public int Near = -1;      // main la plus proche de l'autre personne
        public bool Seated, PeerSeated;
        public Corps Peer;
    }

    /// Prépare une interaction rapprochée : place des deux personnes, sans que fauteuils et jambes se touchent, puis point de contact commun.
    /// Le résultat ne dépend que des deux avatars et de leurs cases : chaque appareil obtient le même.
    public static class Etreinte
    {
        public static bool Handles(string emote) => emote.StartsWith("duo_calin") || emote.StartsWith("duo_bisou") || emote.StartsWith("duo_embrasser");

        /// Rectangle au sol, dans nos axes : centre, demi-tailles et cap.
        public struct Socle { public Vector2 At, Half; public float Yaw; }

        static Vector2 Dir(float yaw) => new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));

        /// Espace libre entre deux rectangles. Négatif s'ils se chevauchent.
        public static float Gap(Socle a, Socle b)
        {
            float best = float.NegativeInfinity;
            foreach (var yaw in new[] { a.Yaw, a.Yaw + 90, b.Yaw, b.Yaw + 90 })
            {
                var axis = Dir(yaw);
                float Span(Socle s) => Mathf.Abs(Vector2.Dot(Dir(s.Yaw), axis)) * s.Half.y + Mathf.Abs(Vector2.Dot(Dir(s.Yaw + 90), axis)) * s.Half.x;
                best = Mathf.Max(best, Mathf.Abs(Vector2.Dot(b.At - a.At, axis)) - Span(a) - Span(b));
            }
            return best;
        }

        /// Recul à ajouter de chaque côté pour que deux fauteuils pivotent sans se toucher.
        public static float Aside(Avatar3D a, Vector2 pa, Avatar3D b, Vector2 pb)
        {
            if (!a.Rolling && !b.Rolling) return 0;
            var dir = (pb - pa).normalized;
            float back = 0;
            for (; back < 0.4f; back += 0.02f)
                if (Gap(Floor(a, pa - dir * back, a.Turned, 0), Floor(b, pb + dir * back, b.Turned, 0)) >= 0.02f) break;
            return back;
        }

        /// Encombrement au sol d'un fauteuil, ou des jambes d'une personne debout.
        public static Socle Floor(Avatar3D a, Vector2 at, float yaw, float drop)
        {
            var box = a.Rolling ? a.Chair.Box : new Rect(-0.15f, -0.13f, 0.3f, 0.26f + drop * 0.55f);
            return new Socle { At = at + Dir(yaw) * box.center.y + Dir(yaw + 90) * box.center.x, Half = box.size * 0.5f, Yaw = yaw };
        }

        /// Colonne vue de côté : articulations du bassin à la tête, puis le visage, et l'amplitude de chacune.
        class Buste
        {
            public Vector2[] P; // avancée, hauteur
            public (int bone, float most)[] Most;
            public float Pitch;
            public float Z => P[0].x;

            /// Place du visage quand chaque articulation donne la part `u` de son amplitude.
            public Vector2 Tip(float u)
            {
                Vector2 Turn(Vector2 v, float deg) { float c = Mathf.Cos(deg * Mathf.Deg2Rad), n = Mathf.Sin(deg * Mathf.Deg2Rad); return new Vector2(v.x * c + v.y * n, v.y * c - v.x * n); }
                var at = P[0];
                float sum = 0;
                for (int k = 0; k < Most.Length; k++) at += Turn(P[k + 1] - P[k], sum += Most[k].most * u);
                return at + Turn(P[P.Length - 1] - P[P.Length - 2], Pitch);
            }

            public float Far(float u) => Tip(u).x - P[0].x;

            /// Hauteur du visage quand il avance de `far`.
            public float High(float far)
            {
                float lo = -0.3f, hi = 1;
                for (int i = 0; i < 14; i++) { float u = (lo + hi) * 0.5f; if (Far(u) < far) lo = u; else hi = u; }
                return Tip(lo).y;
            }
        }

        static Buste Measure(Avatar3D a, Contact with, float cheek, float pitch) =>
            new Buste { P = a.Body.Trunk(a.Rolling ? a.Chair.Seat : null, with, cheek), Most = a.Rolling ? Corps.Sitting : Corps.Standing, Pitch = pitch };

        /// `free` indique si une case est libre ; il sert à tourner les fauteuils du côté dégagé.
        public static (Accroche a, Accroche b) Plan(Avatar3D a, Avatar3D b, Vector2 pa, Vector2 pb, string emote, System.Func<Vector2, bool> free)
        {
            var dir = (pb - pa).normalized;
            float heading = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            bool ra = a.Rolling, rb = b.Rolling, kiss = emote.StartsWith("duo_embrasser"), cheek = emote.StartsWith("duo_bisou");
            float side = 1;
            int Room(float s) => (ra && free(pa + Dir(heading + 90 * s)) ? 1 : 0) + (rb && free(pb + Dir(heading + 180 + 90 * s)) ? 1 : 0);
            if (Room(-1) > Room(1)) side = -1;
            const float turn = 80;
            float yawA = heading + (ra ? turn * side : 0), yawB = heading + 180 + (rb ? turn * side : 0);
            Contact wa = kiss || cheek ? Contact.Lips : Contact.Head, wb = kiss ? Contact.Lips : cheek ? Contact.Cheek : Contact.Head;
            // Debout devant une personne assise : l'un baisse un peu le visage, l'autre le lève.
            float pitchA = ra == rb ? 0 : ra ? -14 : 18, pitchB = -pitchA;
            Buste ma = Measure(a, wa, 0, pitchA), mb = Measure(b, wb, -side, pitchB);
            var middle = (pa + pb) * 0.5f;
            float dropA = 0, dropB = 0, gap = 0, farA = 0, high = 0;
            Vector2 atA = pa, atB = pb;
            // Plier les genoux prend de la place, et l'écart change la hauteur du visage : quelques passes suffisent.
            for (int pass = 0; pass < 4; pass++)
            {
                gap = !ra && !rb ? kiss ? 0.33f : cheek ? 0.34f : 0.29f : ra == rb ? 0.3f : 0.68f;
                for (; gap < 1.1f; gap += 0.01f)
                {
                    // Les bassins se font face, quelle que soit la place de l'assise dans le fauteuil.
                    atA = middle - dir * (gap * 0.5f) - Dir(yawA) * (ra ? ma.Z : 0);
                    atB = middle + dir * (gap * 0.5f) - Dir(yawB) * (rb ? mb.Z : 0);
                    if (!ra && !rb || Gap(Floor(a, atA, yawA, dropA), Floor(b, atB, yawB, dropB)) >= 0.03f) break;
                }
                float backA = ra ? 0 : dropA * 0.3f - ma.Z, backB = rb ? 0 : dropB * 0.3f - mb.Z, whole = gap + backA + backB;
                // La personne assise se penche moins que celle qui est debout.
                float sit = kiss || cheek ? Mathf.Min(whole * 0.36f, 0.24f) : Mathf.Min(whole * 0.28f, 0.17f);
                farA = ra == rb ? whole * 0.5f : ra ? sit : whole - sit;
                // Deux assises de hauteurs différentes : la personne la plus haute s'incline davantage.
                if (ra && rb)
                {
                    float lo = whole * 0.2f, hi = whole * 0.8f;
                    for (int i = 0; i < 12; i++) { farA = (lo + hi) * 0.5f; if (ma.High(farA) > mb.High(whole - farA)) lo = farA; else hi = farA; }
                }
                farA = Mathf.Clamp(farA, whole - mb.Far(0.95f), ma.Far(0.95f));
                float ha = ma.High(farA), hb = mb.High(whole - farA);
                high = Mathf.Min(ha, hb);
                if (!ra) dropA = Mathf.Clamp(ha - high, 0, 0.3f);
                if (!rb) dropB = Mathf.Clamp(hb - high, 0, 0.3f);
                farA -= backA;
            }
            var spot = middle - dir * (gap * 0.5f) + dir * farA;
            Vector3 to = new Vector3(dir.x, 0, dir.y), left = new Vector3(dir.y, 0, -dir.x), at = new Vector3(spot.x + 0.5f, high, spot.y + 0.5f);
            var o = (new Accroche { Place = atA, Yaw = yawA, With = wa, To = to, Front = to, Drop = dropA, Pitch = pitchA, Seated = ra, PeerSeated = rb, Peer = b.Body, Near = ra ? -(int)side : -1, At = at },
                     new Accroche { Place = atB, Yaw = yawB, With = wb, To = -to, Front = -to, Drop = dropB, Pitch = pitchB, Seated = rb, PeerSeated = ra, Peer = a.Body, Near = rb ? -(int)side : -1, At = at });
            if (kiss)
            {
                // Têtes inclinées chacune de son côté : les nez se croisent.
                o.Item1.Roll = o.Item2.Roll = 15 * side;
                o.Item1.At -= to * 0.004f;
                o.Item2.At += to * 0.004f;
            }
            else if (cheek)
            {
                o.Item1.Roll = 9 * side;
                o.Item2.Roll = -4 * side;
                o.Item2.Cheek = -side;
                o.Item2.Front = Quaternion.AngleAxis(58 * side, Vector3.up) * -to;
                o.Item1.At -= to * 0.005f;
            }
            else
            {
                // Joue contre joue : chaque tête passe à côté de l'autre.
                o.Item1.Roll = o.Item2.Roll = -7 * side;
                float past = ra && rb ? 0 : 0.03f;
                o.Item1.At += left * (0.092f * side) + to * past;
                o.Item2.At += -left * (0.092f * side) - to * past;
            }
            return o;
        }
    }
}
