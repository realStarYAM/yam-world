Shader "YAM/Herbe"
{
    // Brins d'herbe : léger balancement au vent, supprimé avec les animations réduites.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "YamAmbiance.hlsl"
            float _YamTime, _YamCalm;
            struct A { float4 p : POSITION; half4 col : COLOR; float3 at : TEXCOORD0; }; // at : pied de la touffe, hauteur du sommet
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; half4 col : COLOR; };
            V Vert(A v)
            {
                V o;
                o.ws = TransformObjectToWorld(v.p.xyz);
                o.ws.x += sin(_YamTime * 1.4 + v.at.x * 0.9 + v.at.y * 0.7) * 0.05 * (1 - _YamCalm) * v.at.z;
                o.pos = TransformWorldToHClip(o.ws);
                o.col = half4(SRGBToLinear(v.col.rgb) * lerp(0.72, 1.12, v.at.z), 1);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 light = sun.color * sun.shadowAttenuation * (sun.direction.y * 0.5 + 0.5) + YamAmbiance(half3(0, 1, 0));
                return half4(i.col.rgb * light, 1);
            }
            ENDHLSL
        }
    }
}
