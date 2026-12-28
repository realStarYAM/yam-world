Shader "YAM/Piece"
{
    // Pièce de monnaie : couleur peinte et reflets de métal calculés, sans image d'environnement.
    Properties
    {
        _BaseMap ("Couleur", 2D) = "white" {}
        _Shine ("Couleur des reflets", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _Shine;
            CBUFFER_END
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; };
            V Vert(float4 p : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0)
            {
                V o;
                o.p = TransformObjectToHClip(p.xyz);
                o.uv = float2(uv.x, 1 - uv.y); // les fichiers GLB comptent les images depuis le haut
                o.n = mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(n)); // vue de la caméra : elle est fixe
                return o;
            }
            float4 Frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float light = 0.62 + 0.55 * saturate(dot(n, normalize(float3(-0.45, 0.65, 0.6))));
                float gloss = pow(saturate(dot(n, normalize(float3(-0.3, 0.42, 0.86)))), 26);
                float band = smoothstep(0.35, 0.75, n.y) * 0.16 + smoothstep(0.5, 0.95, -n.x) * 0.12;
                return float4(saturate(c * light + _Shine.rgb * (gloss * 0.42 + band)), 1);
            }
            ENDHLSL
        }
    }
}
