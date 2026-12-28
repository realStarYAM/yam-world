Shader "YAM/Vehicule"
{
    Properties
    {
        _Paint ("Peinture", Vector) = (0.02,0.023,0.03,1)
        _Cloth ("Tissu", Vector) = (0.045,0.05,0.06,1)
        _Neon ("Liseré", Vector) = (0,0,0,1)
        _Lights ("Phares, jour, frein, recul", Vector) = (0,0,0,0)
        _Blink ("Clignotants", Vector) = (0,0,0,0)
        _Hurt ("Chocs", Vector) = (0,0,0,0)
        _Lost ("Pièces tombées", Vector) = (0,0,0,0)
        _Zone ("Coupes", Vector) = (1.6,-1.6,0.7,1)
        _Crushing ("Zone froissable", Vector) = (2.1,-2.1,1,0.5)
        _Piece ("Pièce seule", Float) = 0
        _Mode ("Sorte", Float) = 0
        _Veil ("Flou de jante", Float) = 0
        _Sheet ("Lettrage", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _HURT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "YamVehicule.hlsl"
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
            #pragma multi_compile_local _ _HURT
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "YamVehicule.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            struct S { float4 p : SV_POSITION; float3 spot : TEXCOORD0; };
            S VertS(Attributes v)
            {
                S o;
                float4 spot;
                float3 p = TransformObjectToWorld(Placed(v.p.xyz, spot)), n = TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - p);
                #else
                float3 l = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l)));
                o.spot = spot.xyz;
                return o;
            }
            half4 FragS(S i) : SV_Target
            {
                #if _HURT
                if (Gone(i.spot)) discard;
                #endif
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragP
            #pragma multi_compile_local _ _HURT
            #include "YamVehicule.hlsl"
            half4 FragP(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                #if _HURT
                if (Gone(i.spot.xyz)) discard;
                #endif
                return half4(normalize(i.normalWS) * (front ? 1 : -1), 0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragP
            #pragma multi_compile_local _ _HURT
            #include "YamVehicule.hlsl"
            half4 FragP(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                #if _HURT
                if (Gone(i.spot.xyz)) discard;
                #endif
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
}
