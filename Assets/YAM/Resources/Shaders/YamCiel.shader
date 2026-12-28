Shader "YAM/Ciel"
{
    // Dégradé repris de la v0.5, avec quelques étoiles fixes la nuit.
    Properties { _Top ("Haut", Color) = (0.56,0.82,0.84,1) _Bottom ("Bas", Color) = (0.97,0.85,0.69,1) _Night ("Nuit", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half4 _Top, _Bottom;
            half _Night;
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V Vert(float4 p : POSITION) { V o; o.pos = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 col = lerp(_Bottom.rgb, _Top.rgb, smoothstep(-0.55, 0.45, d.y));
                float3 c = floor(d * 60);
                float h = frac(sin(dot(c, float3(12.98, 78.23, 37.72))) * 43758.5);
                col += step(0.994, h) * smoothstep(0.45, 0.1, length(frac(d * 60) - 0.5)) * _Night * 0.8;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
