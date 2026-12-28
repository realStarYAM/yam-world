Shader "YAM/Halo"
{
    // Néon : halo coloré au sol sous un véhicule ou un fauteuil (_Pool = 1), ou liseré lumineux.
    Properties
    {
        [HDR] _Neon ("Couleur", Color) = (0,0,0,1)
        _Pool ("Au sol", Float) = 1
        [HideInInspector] _Src ("", Float) = 5
        [HideInInspector] _Dst ("", Float) = 10
        [HideInInspector] _ZW ("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend [_Src] [_Dst] ZWrite [_ZW] Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Neon;
            float _Pool, _Src, _Dst, _ZW;
            CBUFFER_END
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0) { V o; o.p = TransformObjectToHClip(p.xyz); o.uv = uv; return o; }
            float4 Frag(V i) : SV_Target
            {
                float most = saturate(max(_Neon.r, max(_Neon.g, _Neon.b)));
                if (_Pool < 0.5) return float4(_Neon.rgb * 1.6 + 0.6 * (1 - 0.8 * saturate(most * 3)), 1);
                float d = 1 - smoothstep(0.35, 1, length(pow(abs(i.uv - 0.5) * 2, 1.6)));
                return float4(_Neon.rgb, d * d * 0.5 * most);
            }
            ENDHLSL
        }
    }
}
