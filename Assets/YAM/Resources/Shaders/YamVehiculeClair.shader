Shader "YAM/VehiculeClair"
{
    // Vitres, lettrages et flou des jantes lancées.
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
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off Cull Back Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment FragClear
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
    }
}
