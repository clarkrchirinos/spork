// The sky over the makers' meadow: pale by the hills, deeper overhead, with heaps of soft clouds. The same at any time of day.
Shader "Spork/MeadowSky"
{
    Properties
    {
        _Low ("By the hills", Color) = (1, 1, 1, 1)
        _Mid ("Above them", Color) = (1, 1, 1, 1)
        _High ("Overhead", Color) = (1, 1, 1, 1)
        _Cloud ("Clouds, in the light", Color) = (1, 1, 1, 1)
        _Belly ("Clouds, in the shade", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+20" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Space.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Low, _Mid, _High, _Cloud, _Belly;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.pos = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
            float Thick(float3 q) { return SpaceCloud(q * 0.62 + 4, 3) * 1.2 - 0.56 + (SpaceBillow(q * 1.9) - 0.5) * 0.24 + (SpaceBillow(q * 6.5 + 9) - 0.5) * 0.08; }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = max(d.y, 0);
                half3 c = lerp(_Low.rgb, _Mid.rgb, smoothstep(0, 0.24, up));
                c = lerp(c, _High.rgb, smoothstep(0.2, 0.8, up));
                float3 q = float3(37.3, 91.7, 5) + float3(d.xz / (up + 0.2) * 0.8 + _Time.y * 0.004, _Time.y * 0.003);
                float k = Thick(q);
                float over = smoothstep(0, 0.09, k) * smoothstep(0.04, 0.2, up);
                if (over > 0.001)
                {
                    float shade = max(0, Thick(q + float3(0.09, 0.05, 0))) + max(0, Thick(q + float3(0.2, 0.12, 0))) * 0.6;
                    c = lerp(c, lerp(_Belly.rgb, _Cloud.rgb, exp(-shade * 6)), over * 0.92);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
