// Matériau commun des décors : couleur dans les sommets (sRGB), grain, relief et liseré doux.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "YamAmbiance.hlsl"

CBUFFER_START(UnityPerMaterial)
    half4 _Emission;
    half4 _Overlay;
    float4 _GrainScale;
    half _Metallic, _Smoothness, _Rim, _RimTint, _Grain, _Bump, _World, _Alpha, _Shadowless;
CBUFFER_END
TEXTURE2D(_YamGrain); SAMPLER(sampler_YamGrain);

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    half4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    float3 grainPos : TEXCOORD2;
    half3 grainNormal : TEXCOORD3;
    half4 color : COLOR;
};

Varyings Vert(Attributes v)
{
    Varyings o;
    UNITY_SETUP_INSTANCE_ID(v);
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.grainPos = (_World > 0.5 ? o.positionWS : v.positionOS.xyz) * _GrainScale.xyz;
    o.grainNormal = _World > 0.5 ? o.normalWS : v.normalOS;
    o.color = v.color;
    return o;
}

half3 GrainAt(float3 p, half3 w)
{
    half3 a = SAMPLE_TEXTURE2D(_YamGrain, sampler_YamGrain, p.zy).rgb;
    half3 b = SAMPLE_TEXTURE2D(_YamGrain, sampler_YamGrain, p.xz).rgb;
    half3 c = SAMPLE_TEXTURE2D(_YamGrain, sampler_YamGrain, p.xy).rgb;
    return a * w.x + b * w.y + c * w.z;
}

half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
{
    half3 n = normalize(i.normalWS) * (front ? 1 : -1);
    half3 albedo = SRGBToLinear(saturate(i.color.rgb));
    if (_Grain + _Bump > 0.001)
    {
        half3 w = pow(abs(normalize(i.grainNormal)), 4);
        half3 g = GrainAt(i.grainPos, w / (w.x + w.y + w.z));
        albedo *= lerp(1, lerp(half3(0.75, 0.69, 0.66), 1, g.r), _Grain);
        half3 t = normalize(cross(n, abs(n.y) > 0.9 ? half3(1, 0, 0) : half3(0, 1, 0)));
        n = normalize(n + ((g.g - 0.5) * t + (g.b - 0.5) * cross(n, t)) * _Bump * 2);
    }
    albedo = lerp(albedo, _Overlay.rgb, _Overlay.a);

    InputData d = (InputData)0;
    d.positionWS = i.positionWS;
    d.positionCS = i.positionCS;
    d.normalWS = n;
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
    d.shadowCoord = _Shadowless > 0.5 ? float4(0, 0, 0, 0) : TransformWorldToShadowCoord(i.positionWS);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    d.bakedGI = YamAmbiance(n);
    d.shadowMask = 1;

    SurfaceData s = (SurfaceData)0;
    s.albedo = albedo;
    s.metallic = _Metallic;
    s.smoothness = _Smoothness;
    s.occlusion = 1;
    s.emission = _Emission.rgb;
    s.alpha = i.color.a * _Alpha;
    if (_Rim > 0.001)
    {
        Light sun = GetMainLight(d.shadowCoord);
        half edge = pow(max(0.0001, 1 - saturate(dot(n, d.viewDirectionWS))), (1 - (1 - _Smoothness)) * 16 + 1);
        s.emission += edge * _Rim * lerp(1, albedo, _RimTint) * albedo * sun.color * lerp(0.4, 1, sun.shadowAttenuation);
    }
    return UniversalFragmentPBR(d, s);
}
