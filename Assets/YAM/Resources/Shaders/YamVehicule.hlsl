// Véhicule, sans texture : tout est porté par les sommets, donc net à toutes les distances.
// COLOR : couleur (sRGB), alpha = part de peinture teintable. TEXCOORD0 : rugosité, métal, sorte d'optique.
// 1 phare, 2 feu de jour, 3 feu arrière, 4 clignotant gauche, 5 clignotant droit, 6 recul, 7 rampe bleue, 8 troisième feu stop,
// 9 verre liquide, 10 holographique (couleurs fixées à l'endroit, jamais au temps), 11 liseré lumineux, 12 tissu.
#define _CLEARCOAT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "YamAmbiance.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _Paint, _Cloth, _Neon;
    float4 _Lights; // phares, jour, frein, recul
    float4 _Blink;
    // Tôle froissée. _Hurt : avant, arrière, gauche, droite, de 0 à 1. _Lost : pièces tombées, dans le même ordre.
    // _Zone : lignes des pare-chocs avant et arrière, hauteur de coupe, écart des rétroviseurs.
    // _Crushing : bouts avant et arrière, demi-largeur, longueur froissable. _Piece : 0 tout, 1 à 4 seulement la pièce tombée.
    float4 _Hurt, _Lost, _Zone, _Crushing;
    float _Piece, _Mode, _Veil;
CBUFFER_END
TEXTURE2D(_Sheet); SAMPLER(sampler_Sheet);

struct Attributes { float4 p : POSITION; float3 n : NORMAL; half4 color : COLOR; float4 uv : TEXCOORD0; };
struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    float4 uv : TEXCOORD2;
    float4 spot : TEXCOORD3; // place dans les axes de la v0.5, froissement
    half3 way : TEXCOORD4;
    nointerpolation float kind : TEXCOORD5;
    half4 color : COLOR;
};

float Lump(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    float s = 0;
    for (int k = 0; k < 8; k++)
    {
        float3 c = float3(k & 1, (k >> 1) & 1, (k >> 2) & 1), w = lerp(1 - f, f, c);
        s += w.x * w.y * w.z * frac(sin(dot(i + c, float3(127.1, 311.7, 74.7))) * 43758.5453);
    }
    return s;
}

float Crush(inout float3 v)
{
    float n = Lump(v * 4.3), m = Lump(v * 9 + 7), deep = _Crushing.w;
    float a = _Hurt.x * smoothstep(_Crushing.x - deep * 2, _Crushing.x, v.z);
    float b = _Hurt.y * (1 - smoothstep(_Crushing.y, _Crushing.y + deep * 2, v.z));
    float low = 1 - smoothstep(_Crushing.z * 0.6, _Crushing.z * 2.1, v.y);
    float l = _Hurt.z * smoothstep(_Crushing.z * 0.62, _Crushing.z, v.x) * low;
    float r = _Hurt.w * smoothstep(_Crushing.z * 0.62, _Crushing.z, -v.x) * low;
    v.z += (b - a) * deep * (0.45 + 0.75 * n);
    v.y += (a + b) * deep * (0.35 * (m - 0.35) + 0.3 * sin(v.z * 9) * smoothstep(0.5, 1, v.y));
    v.x += (r - l) * deep * 0.42 * (0.35 + 0.9 * n);
    return saturate(max(max(a, b), max(l, r)) * (0.55 + 0.6 * n));
}

bool Gone(float3 p)
{
    int k = 0;
    if (p.y < _Zone.z) k = p.z > _Zone.x ? 1 : p.z < _Zone.y ? 2 : 0;
    else k = p.x > _Zone.w ? 3 : p.x < -_Zone.w ? 4 : 0;
    if (_Piece > 0.5) return k != (int)(_Piece + 0.5);
    return k > 0 && _Lost[k - 1] > 0.5;
}

float Scuff(float3 spot, float dent) { return smoothstep(0.5, 0.62, Lump(spot * 13) * 0.6 + dent * 0.55) * smoothstep(0.12, 0.4, dent) * 0.8; }

float3 Placed(float3 os, out float4 spot)
{
    float3 v = float3(-os.x, os.y, os.z);
    spot = float4(v, 0);
    #if _HURT
    spot.w = Crush(v);
    #endif
    return float3(-v.x, v.y, v.z);
}

Varyings Vert(Attributes v)
{
    Varyings o;
    o.positionWS = TransformObjectToWorld(Placed(v.p.xyz, o.spot));
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.n);
    o.uv = v.uv;
    o.way = half3(-v.n.x, v.n.y, v.n.z);
    o.kind = v.uv.z;
    o.color = v.color;
    return o;
}

/// Facettes franches, comme une feuille d'aluminium chiffonnée.
half3 Crumple(half3 n, float3 at, float dent)
{
    float3 f = cross(ddy(at), ddx(at));
    f = f / max(length(f), 1e-9);
    if (dot(f, n) < 0) f = -f;
    return normalize(lerp(n, f, clamp(dent * 1.8, 0, 0.9)));
}

half4 Shade(Varyings i, half3 n, half3 albedo, half rough, half metal, half coat, half coatRough, half3 light, half alpha)
{
    InputData d = (InputData)0;
    d.positionWS = i.positionWS;
    d.positionCS = i.positionCS;
    d.normalWS = n;
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
    d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    d.bakedGI = YamAmbiance(n);
    d.shadowMask = 1;
    SurfaceData s = (SurfaceData)0;
    s.albedo = albedo;
    s.metallic = metal;
    s.smoothness = 1 - rough;
    s.occlusion = 1;
    s.emission = light;
    s.alpha = alpha;
    s.clearCoatMask = coat;
    s.clearCoatSmoothness = 1 - coatRough;
    return UniversalFragmentPBR(d, s);
}

half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
{
    half3 n = normalize(i.normalWS);
    float dent = i.spot.w;
    #if _HURT
    if (Gone(i.spot.xyz)) discard;
    n = Crumple(n, i.positionWS, dent);
    #endif
    if (!front) return Shade(i, -n, half3(0.045, 0.045, 0.05), 0.95, 0, 0, 1, 0, 1); // dos de la tôle, vu depuis l'habitacle
    half mask = i.color.a, rough = i.uv.x, metal = i.uv.y, coat = mask * 0.45, coatRough = 0.14;
    half3 col = SRGBToLinear(i.color.rgb), albedo = lerp(col, _Paint.rgb, mask), e = 0;
    int k = (int)(i.kind + 0.5);
    if (k == 9 || k == 10)
    {
        float rim = 1 - saturate(dot(n, GetWorldSpaceNormalizeViewDir(i.positionWS)));
        half3 tone;
        if (k == 9)
        {
            // Bleu glacé dessus, rose sur les rondeurs, rouge au bas des portes.
            float wave = 0.5 + 0.5 * sin(i.spot.z * 1.9 + i.spot.y * 3.2 + i.way.x * 0.8 + rim * 0.9);
            float low = (1 - smoothstep(0.55, 0.98, i.spot.y)) * (1 - smoothstep(0.55, 1.15, abs(i.spot.z + 0.05)));
            tone = lerp(half3(0.10, 0.24, 0.80), half3(0.80, 0.26, 0.46), wave);
            tone = lerp(tone, half3(0.62, 0.02, 0.06), low * 0.85) + half3(0.25, 0.45, 0.6) * rim * rim * rim;
        }
        else
        {
            float t = i.spot.z * 0.24 + i.spot.y * 0.5 + i.way.y * 0.1 + rim * 0.22;
            tone = lerp(half3(0.62, 0.66, 0.72), 0.5 + 0.5 * cos(6.28318 * (t + half3(0, 0.33, 0.67))), 0.62);
        }
        albedo = tone * col;
        coat = 0.6;
        coatRough = 0.1;
    }
    float lights = _Lights.x, day = _Lights.y, brake = _Lights.z;
    if (k == 12) albedo = _Cloth.rgb;
    else if (k == 1) e = half3(1, 0.95, 0.86) * (lights * 2.2 + day * 0.12);
    else if (k == 2) e = half3(0.92, 0.96, 1) * max(day * 0.9, lights * 1.8);
    else if (k == 3) e = half3(1, 0.03, 0.02) * (day * 0.12 + lights * 0.45 + brake * 1.7);
    else if (k == 4) e = half3(1, 0.36, 0.02) * _Blink.x * 1.8;
    else if (k == 5) e = half3(1, 0.36, 0.02) * _Blink.y * 1.8;
    else if (k == 6) e = half3(1, 0.98, 0.94) * _Lights.w * 1.5;
    else if (k == 7) e = half3(0.04, 0.2, 1) * (0.12 + 0.9 * day);
    else if (k == 8) e = half3(1, 0.03, 0.02) * brake * 1.7;
    else if (k == 11)
    {
        e = _Neon.rgb * 1.6;
        albedo *= 1 - 0.8 * saturate(max(_Neon.r, max(_Neon.g, _Neon.b)) * 3);
    }
    #if _HURT
    half worn = Scuff(i.spot.xyz, dent);
    albedo = lerp(albedo, half3(0.05, 0.048, 0.046), worn);
    rough = lerp(rough, 0.9, worn);
    coat *= 1 - worn;
    e *= 1 - 0.8 * step(0.75, dent);
    #endif
    return Shade(i, n, albedo, rough, metal, coat, coatRough, e, 1);
}

/// Pièces transparentes. _Mode : 0 vitre, 1 lettrage, 2 flou de jante lancée (sans lui, les branches paraîtraient clignoter).
half4 FragClear(Varyings i) : SV_Target
{
    half3 n = normalize(i.normalWS);
    float dent = i.spot.w;
    #if _HURT
    if (Gone(i.spot.xyz)) discard;
    #endif
    if (_Mode < 0.5)
    {
        // Le soleil n'y fait pas de tache blanche : on doit voir le conducteur.
        half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
        half edge = pow(1 - saturate(dot(n, view)), 4), crack = 0;
        #if _HURT
        crack = (1 - smoothstep(0, 0.035, abs(Lump(i.spot.xyz * 7) - 0.5))) * smoothstep(0.08, 0.3, dent);
        #endif
        half3 sky = GlossyEnvironmentReflection(reflect(-view, n), 0.05, 1);
        return half4(lerp(half3(0.03, 0.045, 0.055), 0.85, crack) * YamAmbiance(n) + sky * (0.05 + 0.6 * edge), clamp(0.26 + edge * 0.5 + crack * 0.6, 0, 0.88));
    }
    half3 col = SRGBToLinear(i.color.rgb);
    if (_Mode > 1.5) return Shade(i, n, col, 0.4, 0.4, 0, 1, 0, _Veil * i.color.a);
    half a = SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, float2(i.uv.x, 1 - i.uv.y)).r;
    #if _HURT
    a *= 1 - Scuff(i.spot.xyz, dent);
    #endif
    return Shade(i, n, col, 0.35, 0, 0, 1, 0, a);
}
