Shader "YAM/Eau"
{
    // Eau stylisée : ondulations lentes, sans texture. _YamTime s'arrête presque avec les animations réduites.
    Properties { _Deep ("Fond", Color) = (0.2,0.56,0.62,1) _Light ("Crête", Color) = (0.5,0.86,0.86,1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            half4 _Deep, _Light;
            float _YamTime;
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; };
            V Vert(float4 p : POSITION) { V o; o.ws = TransformObjectToWorld(p.xyz); o.pos = TransformWorldToHClip(o.ws); return o; }
            float Wave(float2 p)
            {
                float t = _YamTime * 0.8;
                return sin(p.x * 7 + t * 1.3) * 0.5 + sin(p.y * 9 - t) * 0.4 + sin((p.x + p.y) * 5 + t * 0.7) * 0.6;
            }
            half4 Frag(V i) : SV_Target
            {
                float h = Wave(i.ws.xz);
                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.positionCS = i.pos;
                d.normalWS = normalize(float3(h - Wave(i.ws.xz + float2(0.02, 0)), 0.55, h - Wave(i.ws.xz + float2(0, 0.02))));
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                d.bakedGI = SampleSH(d.normalWS);
                d.shadowMask = 1;
                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(_Deep.rgb, _Light.rgb, smoothstep(-0.4, 1.3, h));
                s.smoothness = 0.92;
                s.occlusion = 1;
                s.alpha = 1;
                return UniversalFragmentPBR(d, s);
            }
            ENDHLSL
        }
    }
}
