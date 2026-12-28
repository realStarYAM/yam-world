Shader "YAM/Lettres"
{
    // Enseignes : texte posé sur une façade, caché par ce qui passe devant.
    Properties { _MainTex ("Police", 2D) = "white" {} _Color ("Couleur", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha ZWrite Off Cull Back Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0) { V o; o.p = TransformObjectToHClip(p.xyz); o.uv = uv; return o; }
            half4 Frag(V i) : SV_Target { return half4(_Color.rgb, _Color.a * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a); }
            ENDHLSL
        }
    }
}
