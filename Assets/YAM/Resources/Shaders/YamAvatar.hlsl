// Avatars : MToon (spécification VRMC_materials_mtoon 1.0), teinture du Fashion Studio et matières brillantes.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "YamAmbiance.hlsl"

CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor, _ShadeColor, _MatcapColor, _RimColor, _EmissionColor, _OutlineColor, _Dye, _Dye2, _LayerColor;
    float4 _UvSt, _UvMove, _Tone;
    float _Shift, _Toony, _ShiftScale, _NormalScale, _Bumped, _RimPower, _RimLift, _RimMix, _EmissionStrength, _Cutoff, _Mask, _OutlineWidth, _OutlineMix, _OutlineScreen;
    float _Dressed, _DyeOn, _DyeRef, _MotifSize, _PrintSize, _LayerDye, _LayerRef, _Finish, _Metal, _Rough, _Unlit, _Alpha, _Recul;
CBUFFER_END
float _YamTime, _YamCalm;

TEXTURE2D(_BaseTex); SAMPLER(sampler_BaseTex);
TEXTURE2D(_ShadeTex); SAMPLER(sampler_ShadeTex);
TEXTURE2D(_ShiftTex); SAMPLER(sampler_ShiftTex);
TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
TEXTURE2D(_MatcapTex); SAMPLER(sampler_MatcapTex);
TEXTURE2D(_RimTex); SAMPLER(sampler_RimTex);
TEXTURE2D(_EmissionTex); SAMPLER(sampler_EmissionTex);
TEXTURE2D(_OutlineTex); SAMPLER(sampler_OutlineTex);
TEXTURE2D(_UvMask);
TEXTURE2D(_MetalTex);
TEXTURE2D(_Motif); SAMPLER(sampler_Motif);
TEXTURE2D(_Layer);
TEXTURE2D(_PrintTex); SAMPLER(sampler_PrintTex);

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    float2 fall : TEXCOORD1;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float2 uv : TEXCOORD2;
    float2 fall : TEXCOORD3;
};

Varyings Vert(Attributes v)
{
    Varyings o;
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    if (_Recul > 0)
    {
        // Peau sous un vêtement : dessinée un peu plus loin, elle ne perce plus le tissu quand on bouge.
        float4 far = TransformWorldToHClip(o.positionWS - GetWorldSpaceNormalizeViewDir(o.positionWS) * _Recul);
        o.positionCS.z = far.z / far.w * o.positionCS.w;
    }
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.uv = v.uv;
    o.fall = v.fall;
    return o;
}

float2 Moved(float2 uv)
{
    uv = uv * _UvSt.zw + _UvSt.xy;
    if (dot(abs(_UvMove.xyz), 1) < 0.00001) return uv;
    float k = SAMPLE_TEXTURE2D(_UvMask, sampler_BaseTex, uv).b * _YamTime * (1 - _YamCalm);
    float a = _UvMove.z * k, c = cos(a), s = sin(a);
    uv -= 0.5;
    return float2(c * uv.x - s * uv.y, s * uv.x + c * uv.y) + 0.5 + _UvMove.xy * k;
}

float Clear(float3 c) { return pow(max(dot(c, float3(0.2126, 0.7152, 0.0722)), 0), 0.4545); }

float3 Tinted(float3 c, float3 want, float ref)
{
    float k = clamp(1 + (Clear(c) - ref) / max(ref, 0.62), 0.12, 1.7);
    k = k > 1 ? 1 + (k - 1) * (1 - 0.85 * Clear(want)) : k; // un tissu clair garde ses plis
    return want * pow(k, 2.2);
}

// Teinture, motif, carnation et dessin sur la peau.
float3 Dyed(float3 c, float2 uv, float2 fall)
{
    c *= _Tone.rgb;
    float3 cloth = c;
    if (_DyeOn > 0.5)
    {
        float m = _MotifSize < 0 ? SAMPLE_TEXTURE2D(_Motif, sampler_Motif, float2(0.5, clamp(fall.y, 0.01, 0.99))).r : SAMPLE_TEXTURE2D(_Motif, sampler_Motif, uv * _MotifSize).r;
        c = Tinted(c, lerp(_Dye.rgb, _Dye2.rgb, m), _DyeRef);
    }
    if (_PrintSize > 0)
    {
        float4 p = SAMPLE_TEXTURE2D(_PrintTex, sampler_PrintTex, uv * _PrintSize);
        c = lerp(c, Tinted(cloth, p.rgb, _DyeRef), p.a);
    }
    float4 over = SAMPLE_TEXTURE2D(_Layer, sampler_BaseTex, uv);
    return lerp(c, _LayerDye > 0.5 ? Tinted(over.rgb, _LayerColor.rgb, _LayerRef) : over.rgb, over.a);
}

// Relief sans tangentes : le repère de la texture se déduit des dérivées à l'écran.
float3 Bump(float3 n, float3 p, float2 uv)
{
    if (_Bumped < 0.5) return n;
    float3 t = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv).rgb * 2 - 1;
    t.xy *= _NormalScale;
    float3 px = ddx(p), py = ddy(p);
    float2 ux = ddx(uv), uy = ddy(uv);
    float det = ux.x * uy.y - uy.x * ux.y;
    if (abs(det) < 1e-12) return n;
    float3 du = (px * uy.y - py * ux.y) / det, dv = (py * ux.x - px * uy.x) / det;
    du = normalize(du - n * dot(du, n) + 1e-9);
    dv = normalize(dv - n * dot(dv, n) + 1e-9);
    return normalize(du * t.x - dv * t.y + n * max(t.z, 0.05));
}

void Cut(float a) { if (_Mask > 0.5) clip(a - _Cutoff); }

struct Surface { float3 lit, shade, rim; float shift; float3 n, v; };

float3 Toon(Surface s, Light l, bool sun)
{
    float k = saturate((dot(s.n, l.direction) + s.shift + 1 - _Toony) / max(2 - 2 * _Toony, 0.002));
    float a = l.distanceAttenuation * l.shadowAttenuation;
    // L'ombre portée ramène à la teinte d'ombre, sans noircir.
    if (sun) return (lerp(s.shade, s.lit, k * a) * 0.8 + s.rim * a) * l.color;
    return (lerp(s.shade, s.lit, k) * 0.7 + s.rim) * l.color * a;
}

struct Shine { float3 c, f0, room, n, v; float gloss, metal; };

float3 Shiny(Shine s, Light l, bool sun)
{
    float wrap = saturate((dot(s.n, l.direction) + 0.35) / 1.35);
    float3 h = normalize(l.direction + s.v);
    float spot = min(pow(saturate(dot(s.n, h)), s.gloss) * (s.gloss + 8) * 0.02, 4);
    float a = l.distanceAttenuation * l.shadowAttenuation, shade = sun ? lerp(0.45, 1, a) : a;
    return (s.c * wrap * shade * (1 - s.metal * 0.75) + spot * s.f0 * a + s.room * 0.8 * shade) * l.color;
}

InputData Scene_(Varyings i, float3 n, float3 v)
{
    InputData d = (InputData)0;
    d.positionWS = i.positionWS;
    d.positionCS = i.positionCS;
    d.normalWS = n;
    d.viewDirectionWS = v;
    d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    d.shadowMask = 1;
    return d;
}

// Somme des lumières : soleil, lumière d'appoint, puis lampes.
#define YAM_LIGHTS(sum, FN, s, d) \
    { \
        sum += FN(s, GetMainLight(d.shadowCoord), true); \
        YAM_MORE(sum, FN, s, d) \
    }
#if defined(_ADDITIONAL_LIGHTS)
    #if USE_CLUSTER_LIGHT_LOOP
        #define YAM_MORE(sum, FN, s, d) \
            for (uint q = 0; q < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); q++) sum += FN(s, GetAdditionalLight(q, d.positionWS, half4(1, 1, 1, 1)), true); \
            { InputData inputData = d; uint pixelLightCount = GetAdditionalLightsCount(); LIGHT_LOOP_BEGIN(pixelLightCount) sum += FN(s, GetAdditionalLight(lightIndex, d.positionWS, half4(1, 1, 1, 1)), false); LIGHT_LOOP_END }
    #else
        #define YAM_MORE(sum, FN, s, d) \
            { uint n_ = GetAdditionalLightsCount(); for (uint q = 0; q < n_; q++) { Light l_ = GetAdditionalLight(q, d.positionWS, half4(1, 1, 1, 1)); sum += FN(s, l_, l_.distanceAttenuation > 0.999); } }
    #endif
#else
    #define YAM_MORE(sum, FN, s, d)
#endif

float3 Ambient(InputData d, float3 n)
{
    float3 a = YamAmbiance(n);
    #if defined(_SCREEN_SPACE_OCCLUSION)
    a *= GetScreenSpaceAmbientOcclusion(d.normalizedScreenSpaceUV).indirectAmbientOcclusion;
    #endif
    return a;
}

void Colours(Varyings i, float2 uv, out float4 base, out float3 dark)
{
    float4 tex = SAMPLE_TEXTURE2D(_BaseTex, sampler_BaseTex, uv);
    base = _BaseColor * tex;
    dark = _ShadeColor.rgb * SAMPLE_TEXTURE2D(_ShadeTex, sampler_ShadeTex, uv).rgb;
    Cut(base.a);
    if (_Dressed < 0.5) return;
    // L'ombre garde son écart d'origine avec la lumière.
    float3 gap = saturate(dark / max(base.rgb, 0.02));
    base.rgb = Dyed(_DyeOn > 0.5 ? tex.rgb : base.rgb, uv, i.fall);
    dark = base.rgb * lerp(Clear(gap).xxx, gap, 0.5);
}

float4 FragToon(Varyings i, bool front : SV_IsFrontFace) : SV_Target
{
    float2 uv = Moved(i.uv);
    float4 base;
    Surface s;
    Colours(i, uv, base, s.shade);
    s.v = GetWorldSpaceNormalizeViewDir(i.positionWS);
    s.n = Bump(normalize(i.normalWS) * (front ? 1 : -1), i.positionWS, uv);
    s.lit = base.rgb;
    s.shift = _Shift + SAMPLE_TEXTURE2D(_ShiftTex, sampler_ShiftTex, uv).r * _ShiftScale;
    float3 vx = normalize(cross(s.v, UNITY_MATRIX_V[1].xyz)), vy = cross(vx, s.v);
    float3 rim = _MatcapColor.rgb * SAMPLE_TEXTURE2D(_MatcapTex, sampler_MatcapTex, float2(dot(vx, s.n), -dot(vy, s.n)) * 0.495 + 0.5).rgb;
    rim += pow(saturate(1 - dot(s.n, s.v) + _RimLift), max(_RimPower, 0.00001)) * _RimColor.rgb;
    rim *= SAMPLE_TEXTURE2D(_RimTex, sampler_RimTex, uv).rgb;
    float3 glow = _EmissionColor.rgb * _EmissionStrength * SAMPLE_TEXTURE2D(_EmissionTex, sampler_EmissionTex, uv).rgb;
    if (_DyeOn > 0.5)
    {
        rim *= lerp(_Dye.rgb, 0.5, 0.15);
        glow = Clear(glow) * lerp(_Dye.rgb, 0.6, 0.25);
    }
    s.rim = rim * _RimMix;
    InputData d = Scene_(i, s.n, s.v);
    float3 sum = Ambient(d, s.n) * s.lit + glow + rim * (1 - _RimMix);
    YAM_LIGHTS(sum, Toon, s, d)
    return float4(sum, base.a * _Alpha);
}

Varyings VertEdge(Attributes v)
{
    Varyings o = Vert(v);
    float w = _OutlineWidth * SAMPLE_TEXTURE2D_LOD(_OutlineTex, sampler_OutlineTex, v.uv * _UvSt.zw + _UvSt.xy, 0).g;
    float3 n = normalize(o.normalWS);
    if (_OutlineScreen > 0.5)
    {
        float2 dir = normalize(mul((float3x3)UNITY_MATRIX_VP, n).xy + 1e-6);
        o.positionCS.xy += dir * w * 2 * o.positionCS.w * float2(_ScreenParams.y / _ScreenParams.x, 1);
    }
    else
    {
        o.positionWS += n * w * length(UNITY_MATRIX_M._m01_m11_m21);
        o.positionCS = TransformWorldToHClip(o.positionWS);
    }
    return o;
}

float4 FragEdge(Varyings i) : SV_Target
{
    float4 base;
    Surface s;
    Colours(i, Moved(i.uv), base, s.shade);
    // 0 : couleur du contour telle quelle. 1 : couleur éclairée comme la surface.
    s.lit = base.rgb * _OutlineColor.rgb * _OutlineMix;
    s.shade *= _OutlineColor.rgb * _OutlineMix;
    s.rim = 0;
    s.shift = _Shift;
    s.n = -normalize(i.normalWS);
    s.v = GetWorldSpaceNormalizeViewDir(i.positionWS);
    InputData d = Scene_(i, s.n, s.v);
    float3 sum = Ambient(d, s.n) * s.lit + _OutlineColor.rgb * (1 - _OutlineMix) * 0.8;
    YAM_LIGHTS(sum, Toon, s, d)
    return float4(sum, 1);
}

// --- Matières brillantes. Rien ne clignote : l'holographique suit l'angle de vue, le RGB fait un tour en 24 secondes.

float3 Hue(float h) { return saturate(abs(fmod(h * 6 + float3(0, 4, 2), 6) - 3) - 1); }

float Speck(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    float4 h = frac(sin(float4(dot(i, float2(127.1, 311.7)), dot(i + float2(1, 0), float2(127.1, 311.7)), dot(i + float2(0, 1), float2(127.1, 311.7)), dot(i + 1, float2(127.1, 311.7)))) * 43758.5);
    return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
}

// Studio photo imaginaire : sol sombre, horizon clair et deux panneaux lumineux.
float3 Room(float3 r, float soft)
{
    float up = r.y, a = atan2(r.x, r.z);
    float3 c = lerp(float3(0.16, 0.15, 0.17), float3(0.62, 0.7, 0.85), smoothstep(-0.15 - soft, 0.25 + soft, up));
    c = lerp(c, float3(0.95, 0.97, 1), smoothstep(0.35 - soft, 0.75 + soft, up) * 0.7);
    c += float3(1.1, 1, 0.92) * smoothstep(0.42 + soft, 0.3 - soft * 0.4, abs(a - 0.8)) * smoothstep(-0.2, 0.1, up) * (1 - soft);
    c += float3(0.6, 0.72, 0.95) * smoothstep(0.3 + soft, 0.18 - soft * 0.4, abs(a + 1.4)) * smoothstep(-0.2, 0.1, up) * (1 - soft);
    return c;
}

float4 FragCloth(Varyings i, bool front : SV_IsFrontFace) : SV_Target
{
    float2 uv = Moved(i.uv);
    float4 tex = SAMPLE_TEXTURE2D(_BaseTex, sampler_BaseTex, uv), base = _BaseColor * tex;
    Cut(base.a);
    float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS), n = Bump(normalize(i.normalWS) * (front ? 1 : -1), i.positionWS, uv);
    InputData d = Scene_(i, n, v);
    int finish = (int)(_Finish + 0.5);
    if (finish == 0)
    {
        // Matériau glTF ordinaire.
        float3 e = _EmissionColor.rgb * SAMPLE_TEXTURE2D(_EmissionTex, sampler_EmissionTex, uv).rgb;
        if (_Unlit > 0.5) return float4(base.rgb, base.a * _Alpha);
        float4 mr = SAMPLE_TEXTURE2D(_MetalTex, sampler_BaseTex, uv);
        SurfaceData o = (SurfaceData)0;
        o.albedo = base.rgb;
        o.metallic = _Metal * mr.b;
        o.smoothness = 1 - _Rough * mr.g;
        o.occlusion = 1;
        o.emission = e;
        o.alpha = base.a * _Alpha;
        d.bakedGI = YamAmbiance(n);
        return UniversalFragmentPBR(d, o);
    }
    float3 c = Dyed(_DyeOn > 0.5 ? tex.rgb : base.rgb, uv, i.fall), glow = 0;
    float face = saturate(dot(n, v)), rough = 0.36, metal = 0;
    if (finish == 3)
    {
        float g = Speck(uv * 260) * 0.6 + Speck(uv * 90) * 0.4;
        rough = 0.34 + g * 0.22;
        c *= 0.82 + g * 0.22;
    }
    else if (finish == 4) { rough = 0.3; metal = 0.9; }
    else if (finish == 5) { rough = 0.05; metal = 1; c = lerp(c, 1, 0.25); }
    else if (finish == 6)
    {
        float3 rain = Hue(frac(face * 1.35 + i.fall.y * 0.55 + Speck(uv * 14) * 0.12));
        c = lerp(lerp(c, 0.9, 0.35), rain, 0.55);
        rough = 0.16;
        metal = 0.75;
        glow = rain * pow(1 - face, 1.5) * 0.22;
    }
    else if (finish == 7)
    {
        float3 wave = lerp(0.12, Hue(frac(i.fall.y * 0.45 + i.uv.x * 0.15 + _YamTime * (1 - _YamCalm) / 24)), 0.88);
        float l = 0.45 + 0.75 * Clear(c);
        c = wave * l;
        glow = wave * l * 0.35;
        rough = 0.28;
    }
    Shine s;
    float3 r = reflect(-v, n);
    s.f0 = lerp(0.045, c, metal);
    float3 edge = s.f0 + (max(1 - rough, s.f0) - s.f0) * pow(1 - face, 5);
    s.room = Room(float3(-r.x, r.y, r.z), rough) * edge * (finish == 2 ? 1.6 : 1); // axe x inversé entre les deux moteurs
    if (finish == 2) s.room += c * pow(1 - face, 2.5) * 0.7; // le satin s'éclaire sur les bords des plis
    s.gloss = exp2(9 * (1 - rough) + 1);
    s.metal = metal;
    s.c = c * lerp(1, 0.55, metal);
    s.n = n;
    s.v = v;
    float3 sum = Ambient(d, n) * s.c * (1 - metal * 0.6) + glow;
    YAM_LIGHTS(sum, Shiny, s, d)
    return float4(sum, base.a * _Alpha);
}

void Hidden_(Varyings i) { Cut(_BaseColor.a * SAMPLE_TEXTURE2D(_BaseTex, sampler_BaseTex, Moved(i.uv)).a); }
