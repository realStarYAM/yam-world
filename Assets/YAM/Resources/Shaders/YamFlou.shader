Shader "YAM/Flou"
{
    // Copie réduite et floutée de l'image, pour les panneaux de verre.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        float4 _FlouPas;
        half3 At(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb; }
        ENDHLSL
        Pass
        {
            Name "Reduire"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float2 d = _BlitTexture_TexelSize.xy;
                half3 c = (At(i.texcoord + d * float2(-1, -1)) + At(i.texcoord + d * float2(1, -1)) + At(i.texcoord + d * float2(-1, 1)) + At(i.texcoord + d * float2(1, 1))) * 0.25;
                return half4(saturate(c), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Flouter"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float2 d = _BlitTexture_TexelSize.xy * _FlouPas.xy;
                half3 c = At(i.texcoord) * 0.2270 + (At(i.texcoord + d * 1.3846) + At(i.texcoord - d * 1.3846)) * 0.3162 + (At(i.texcoord + d * 3.2308) + At(i.texcoord - d * 3.2308)) * 0.0703;
                if (_FlouPas.z > 0.5)
                {
                    // Un verre légèrement plus coloré que le monde.
                    half3 g = LinearToSRGB(c);
                    g = saturate(lerp(dot(g, half3(0.299, 0.587, 0.114)).xxx, g, 1.25));
                    c = SRGBToLinear(g);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
