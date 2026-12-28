Shader "YAM/Toon"
{
    Properties
    {
        _BaseColor ("Couleur", Color) = (1,1,1,1)
        _BaseTex ("Texture", 2D) = "white" {}
        _ShadeColor ("Ombre", Color) = (0,0,0,1)
        _ShadeTex ("Texture d'ombre", 2D) = "white" {}
        _Shift ("Décalage", Float) = 0
        _Toony ("Netteté", Float) = 0.9
        _ShiftTex ("Texture de décalage", 2D) = "black" {}
        _ShiftScale ("Force du décalage", Float) = 0
        _NormalTex ("Relief", 2D) = "grey" {}
        _NormalScale ("Force du relief", Float) = 1
        _Bumped ("Avec relief", Float) = 0
        _MatcapColor ("Matcap", Color) = (1,1,1,1)
        _MatcapTex ("Texture matcap", 2D) = "black" {}
        _RimColor ("Liseré", Color) = (0,0,0,1)
        _RimPower ("Finesse du liseré", Float) = 5
        _RimLift ("Étendue du liseré", Float) = 0
        _RimMix ("Liseré éclairé", Float) = 1
        _RimTex ("Texture du liseré", 2D) = "white" {}
        _EmissionColor ("Lumière propre", Color) = (0,0,0,1)
        _EmissionStrength ("Force de la lumière", Float) = 1
        _EmissionTex ("Texture de lumière", 2D) = "white" {}
        _Cutoff ("Découpe", Float) = 0.5
        _Mask ("Avec découpe", Float) = 0
        _UvMove ("Défilement", Vector) = (0,0,0,0)
        _UvSt ("Placement", Vector) = (0,0,1,1)
        _UvMask ("Masque du défilement", 2D) = "white" {}
        _OutlineWidth ("Contour", Float) = 0
        _OutlineColor ("Couleur du contour", Color) = (0,0,0,1)
        _OutlineMix ("Contour éclairé", Float) = 1
        _OutlineScreen ("Contour à l'écran", Float) = 0
        _OutlineTex ("Texture du contour", 2D) = "white" {}
        _Dressed ("Retouché", Float) = 0
        _DyeOn ("Teint", Float) = 0
        _Dye ("Teinture", Color) = (1,1,1,1)
        _Dye2 ("Seconde teinture", Color) = (1,1,1,1)
        _DyeRef ("Clarté d'origine", Float) = 0.6
        _Tone ("Carnation", Vector) = (1,1,1,1)
        _Motif ("Motif", 2D) = "black" {}
        _MotifSize ("Taille du motif", Float) = 1
        _Layer ("Dessin sur la peau", 2D) = "clear" {}
        _PrintTex ("Image personnelle", 2D) = "clear" {}
        _PrintSize ("Taille de l'image", Float) = 0
        _LayerDye ("Dessin teint", Float) = 0
        _LayerColor ("Couleur du dessin", Color) = (1,1,1,1)
        _LayerRef ("Clarté du dessin", Float) = 0.3
        _Finish ("Matière", Float) = 0
        _Metal ("Métal", Float) = 0
        _Rough ("Rugosité", Float) = 1
        _MetalTex ("Texture métal et rugosité", 2D) = "white" {}
        _Unlit ("Sans éclairage", Float) = 0
        _Alpha ("Opacité", Float) = 1
        _Recul ("Recul sous le tissu", Float) = 0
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
            #pragma vertex Vert
            #pragma fragment FragToon
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "YamAvatar.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Contour"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex VertEdge
            #pragma fragment FragEdge
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "YamAvatar.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex VertS
            #pragma fragment FragS
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "YamAvatar.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            Varyings VertS(Attributes v)
            {
                Varyings o = Vert(v);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - o.positionWS);
                #else
                float3 l = _LightDirection;
                #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, l)));
                return o;
            }
            half4 FragS(Varyings i) : SV_Target { Hidden_(i); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragN
            #include "YamAvatar.hlsl"
            half4 FragN(Varyings i) : SV_Target { Hidden_(i); return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragD
            #include "YamAvatar.hlsl"
            half FragD(Varyings i) : SV_Target { Hidden_(i); return i.positionCS.z; }
            ENDHLSL
        }
    }
}
