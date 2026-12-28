// Introduction : logos vectoriels en verre liquide. Passes 0 et 1 : un tracé SVG vers distance et couleur. Passe 2 : l'image à l'écran.
Shader "YAM/Logo"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        V vert(uint id : SV_VertexID)
        {
            V o;
            o.pos = GetFullScreenTriangleVertexPosition(id);
            o.uv = GetFullScreenTriangleTexCoord(id);
            return o;
        }
        Texture2D<float4> _Lignes; // une image de nombres : lisible aussi dans un navigateur
        float4 _Plage, _Forme, _DegradeU, _DegradeV, _Teintes[8];
        float _Reperes[8], _Pixel;

        // Distance signée au tracé, négative à l'intérieur.
        float Trace(float2 p)
        {
            float d = 16;
            int w = 0, n = 0;
            for (int i = (int)_Plage.x; i < (int)(_Plage.x + _Plage.y); i++)
            {
                float4 l = _Lignes.Load(int3(i & 255, i >> 8, 0));
                float2 pa = p - l.xy, ba = l.zw - l.xy;
                float2 e = pa - ba * saturate(dot(pa, ba) / dot(ba, ba));
                d = min(d, dot(e, e));
                float s = ba.x * pa.y - ba.y * pa.x;
                bool up = l.y <= p.y && l.w > p.y, down = l.y > p.y && l.w <= p.y;
                if (up && s > 0) { w++; n++; }
                if (down && s < 0) { w--; n++; }
            }
            d = sqrt(d);
            if (_Plage.w > 0) return d - _Plage.w;
            return (_Plage.z > 0.5 ? (n & 1) == 1 : w != 0) ? -d : d;
        }
        ENDHLSL

        Pass
        {
            BlendOp Min
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { return float4(abs(Trace(float2(i.uv.x, 1 - i.uv.y))), 1, 0, 0); }
            ENDHLSL
        }

        Pass
        {
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                float2 p = float2(i.uv.x, 1 - i.uv.y);
                float a = saturate(0.5 - Trace(p) / _Pixel);
                float2 g = float2(dot(_DegradeU.xyz, float3(p, 1)), dot(_DegradeV.xyz, float3(p, 1)));
                float t = _Forme.y > 0.5 ? length(g - 0.5) * 2 : g.x;
                float4 c = _Teintes[0];
                for (int k = 1; k < (int)_Forme.x; k++) c = lerp(c, _Teintes[k], saturate((t - _Reperes[k - 1]) / max(_Reperes[k] - _Reperes[k - 1], 1e-4)));
                a *= c.a * _Forme.z;
                return float4(SRGBToLinear(c.rgb) * a, a);
            }
            ENDHLSL
        }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_DistA); TEXTURE2D(_DistB); TEXTURE2D(_CoulA); TEXTURE2D(_CoulB); TEXTURE2D(_Monde);
            SAMPLER(sampler_LinearClamp); SAMPLER(sampler_TrilinearClamp);
            float4 _Cadre;  // centre (pixels), côté, présence du monde flouté
            float4 _Ecran;  // taille
            float4 _Etat;   // morphing, verre, entrée, sortie
            float4 _Lueur;  // anneau, angle, balayage, calme
            float4 _Fond;

            float2 Dist(float2 p)
            {
                float2 q = saturate(p);
                float o = length(p - q);
                float2 u = float2(q.x, 1 - q.y);
                return float2(SAMPLE_TEXTURE2D_LOD(_DistA, sampler_LinearClamp, u, 0).r, SAMPLE_TEXTURE2D_LOD(_DistB, sampler_LinearClamp, u, 0).r) + o;
            }

            // Le morphing traverse le logo de gauche à droite, en ondulant.
            float Wave(float2 p)
            {
                float t = _Etat.x * 1.7 - 0.7 * saturate(p.x + 0.05 * sin(p.y * 9));
                return smoothstep(0, 1, t);
            }

            float Melt(float2 d, float m, float2 p)
            {
                float mid = 4 * m * (1 - m);
                // Au milieu, les deux formes gonflent et fusionnent comme un liquide.
                return lerp(d.x, d.y, m) - mid * (0.010 + 0.004 * sin(p.x * 21 + _Lueur.y * 2) * sin(p.y * 17 - _Lueur.y));
            }

            float3 Tint(TEXTURE2D(t), float2 p)
            {
                float4 c = SAMPLE_TEXTURE2D_LOD(t, sampler_TrilinearClamp, float2(p.x, 1 - p.y), 0);
                float4 w = SAMPLE_TEXTURE2D_LOD(t, sampler_TrilinearClamp, float2(p.x, 1 - p.y), 4);
                return c.a > 0.02 ? c.rgb / c.a : w.rgb / max(w.a, 0.02);
            }

            // Fond de nuit, reflet au sol et anneau de lumière.
            float3 Night(float2 p)
            {
                float m = _Etat.x, on = _Etat.z;
                float3 c = _Fond.rgb;
                float2 f = p - float2(lerp(0.52, 0.60, m), 0.815);
                float floor_ = exp(-f.x * f.x / 0.055) * exp(-f.y * f.y / (f.y < 0 ? 0.00025 : 0.0075));
                c += on * floor_ * lerp(float3(0.006, 0.005, 0.05), float3(0.018, 0.035, 0.30), m);
                float2 v = p - float2(0.24, 0.86);
                c += on * m * exp(-dot(v * float2(3.2, 7), v * float2(3.2, 7))) * float3(0.07, 0.008, 0.10);
                float2 e = p - float2(0.5, 0.475);
                float s = sin(-0.16), k = cos(-0.16);
                e = float2(k * e.x - s * e.y, s * e.x + k * e.y) / float2(0.435, 0.335);
                float r = length(e), a = atan2(e.y, e.x), ring = 0;
                float3 tone = 0;
                for (int i = 0; i < 2; i++)
                {
                    float lag = frac((_Lueur.y - a + i * PI) / TWO_PI);
                    float tail = max(exp(-lag * 5.5), exp(-(1 - lag) * 22)); // sans couture entre la tête et la traîne
                    float w = 0.0016 + 0.006 * max(exp(-lag * 9), exp(-(1 - lag) * 30));
                    float line_ = w / (abs(r - 1) + w);
                    ring += tail * (line_ * line_ * 1.5 + 0.10 * exp(-abs(r - 1) * 9));
                    tone += tail * (i == 0 ? float3(0.42, 0.10, 1.0) : float3(0.10, 0.28, 1.0));
                }
                c += _Lueur.x * 1.5 * ring * (tone / max(max(tone.r, tone.g), max(tone.b, 1e-3)) + 0.35 * saturate(ring - 0.5));
                return c;
            }

            float4 frag(V i) : SV_Target
            {
                float2 px = float2(i.uv.x, 1 - i.uv.y) * _Ecran.xy;
                float2 p = (px - _Cadre.xy) / _Cadre.z + 0.5;
                float one = 1 / _Cadre.z, out_ = _Etat.w, calm = _Lueur.w;
                float2 d2 = Dist(p);
                float h = 0.0022;
                float2 dl = Dist(p - float2(h, 0)), dr = Dist(p + float2(h, 0)), du = Dist(p - float2(0, h)), dd = Dist(p + float2(0, h));
                float m = Wave(p), glass = _Etat.y;
                float2 ga = float2(dr.x - dl.x, dd.x - du.x) / (2 * h), gb = float2(dr.y - dl.y, dd.y - du.y) / (2 * h);
                float2 g = lerp(ga, gb, m);
                g /= max(length(g), 0.2);
                float d = Melt(d2, m, p);

                float3 tint = lerp(Tint(_CoulA, p - ga * max(d2.x + 0.004, 0)), Tint(_CoulB, p - gb * max(d2.y + 0.004, 0)), m);
                float cover = saturate(0.5 - d / one) * _Etat.z;

                float edge = saturate(1 + d / 0.016);
                float2 light = normalize(float2(-0.55, -0.83));
                float face = dot(g, light);
                float rim = edge * edge * edge * (0.10 + 0.95 * pow(saturate(face), 2) + 0.45 * pow(saturate(-face), 3));
                float2 bend = g * edge * edge;
                float3 night = Night(p + bend * 0.055);
                float back = 1 - smoothstep(0, 0.75, out_);
                float3 world = SAMPLE_TEXTURE2D_LOD(_Monde, sampler_LinearClamp, i.uv + float2(bend.x, -bend.y) * 0.03, 0).rgb;
                float3 through = lerp(lerp(night, world, _Cadre.w), night, back);
                float g1 = max(glass, (1 - calm) * smoothstep(0, 0.45, out_));
                // Verre teinté : violet, bleu et rose glissent selon l'orientation du bord et la position.
                float3 irid = 0.5 + 0.5 * cos(TWO_PI * (p.x * 0.55 + p.y * 0.3 + face * 0.22 * edge + _Lueur.y * 0.05) + float3(1.1, 3.0, 0.0));
                irid = lerp(float3(0.34, 0.12, 1.0), irid * float3(0.95, 0.45, 1.0), 0.5);
                float3 crystal = through * (0.8 + 0.3 * tint) + tint * lerp(0.05, 0.035, back) + irid * (0.20 + 0.55 * edge * edge) * lerp(0.55, 1, back) + rim * (0.9 + 0.5 * irid);
                float3 solid = tint + rim * 0.28 * (1 - calm * 0.5);
                // Reflet qui glisse une fois sur le logo, lent et large pour ne jamais faire d'éclat.
                float sweep = p.x + p.y * 0.35 - _Lueur.z;
                float3 body = lerp(solid, crystal, g1 * 0.9) + (0.10 + 0.16 * g1) * exp(-sweep * sweep / 0.010) * (1 - calm);

                float near = max(d, 0);
                float3 halo = lerp(float3(0.10, 0.09, 0.16), float3(0.36, 0.09, 0.90), saturate(m + 0.6 * glass));
                float strength = lerp(0.06, 0.42, m) + 0.25 * glass;
                float3 bg = Night(p) + _Etat.z * halo * strength * (0.75 * exp(-near / 0.012) + 0.30 * exp(-near / 0.038));
                // Reflet du logo sur le sol.
                float2 mirror = float2(p.x, 1.60 - p.y);
                float2 md = Dist(mirror);
                bg += _Etat.z * halo * 0.16 * smoothstep(0.78, 0.86, p.y) * exp(-(p.y - 0.8) * 7) * exp(-max(lerp(md.x, md.y, m), 0) / 0.03);

                // Sortie : le verre s'efface de gauche à droite, comme il est arrivé.
                cover *= calm > 0.5 ? 1 - smoothstep(0, 1, out_) : 1 - smoothstep(0, 1, (out_ - 0.45) / 0.55 * 1.5 - 0.5 * saturate(p.x));
                float alpha = 1 - (1 - back) * (1 - cover);
                float3 rgb = (body * cover + bg * back * (1 - cover)) / max(alpha, 1e-3);
                // Grain fixe d'un demi-ton : pas de bandes dans les dégradés sombres.
                float grain = frac(52.9829189 * frac(dot(floor(px), float2(0.06711056, 0.00583715)))) - 0.5;
                rgb = LinearToSRGB(saturate(rgb)) + grain / 255;
                return float4(SRGBToLinear(saturate(rgb)), alpha);
            }
            ENDHLSL
        }

        Pass
        {
            BlendOp Min
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                float d = Trace(float2(i.uv.x, 1 - i.uv.y));
                return float4(_Plage.w > 0 ? abs(d) : 16, d < 0 ? -1 : 1, 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_Brut);
            SAMPLER(sampler_PointClamp);
            float4 frag(V i) : SV_Target { float2 b = SAMPLE_TEXTURE2D_LOD(_Brut, sampler_PointClamp, i.uv, 0).rg; return b.r * b.g; }
            ENDHLSL
        }
    }
}
