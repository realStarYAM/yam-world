Shader "YAM/Objet"
{
    Properties
    {
        [HDR] _Emission ("Lumière propre", Color) = (0,0,0,0)
        _Overlay ("Surlignage", Color) = (0,0,0,0)
        _GrainScale ("Échelle du grain", Vector) = (1,1,1,0)
        _Metallic ("Métal", Range(0,1)) = 0
        _Smoothness ("Lissé", Range(0,1)) = 0.25
        _Rim ("Liseré", Range(0,1)) = 0
        _RimTint ("Teinte du liseré", Range(0,1)) = 0
        _Grain ("Grain", Range(0,1)) = 0
        _Bump ("Relief", Range(0,2)) = 0
        _World ("Grain fixé au monde", Float) = 0
        _Alpha ("Opacité", Range(0,1)) = 1
        _Shadowless ("Sans ombre reçue", Float) = 0
        _Src ("Source", Float) = 1
        _Dst ("Destination", Float) = 0
        _ZW ("Profondeur", Float) = 1
        _Cull ("Faces cachées", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst], One OneMinusSrcAlpha
            ZWrite [_ZW] Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "YamObjet.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex VertS
            #pragma fragment FragS
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "YamObjet.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 VertS(Attributes v) : SV_POSITION
            {
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - p);
                #else
                float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l)));
            }
            half4 FragS() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragN
            #include "YamObjet.hlsl"
            half4 FragN(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragD
            #include "YamObjet.hlsl"
            half FragD(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }
}
