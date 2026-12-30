// Between the stars: a tube of stretched light round the ship, from one sun's color to the other's (see Leap.cs).
Shader "Spork/SpaceLeap"
{
    Properties
    {
        [HDR] _From ("The star behind", Color) = (1, 0.7, 0.3, 1)
        [HDR] _To ("The star ahead", Color) = (0.4, 0.7, 1, 1)
        _Much ("How much of it", Range(0, 1)) = 1
        _Far ("How far along", Range(0, 1)) = 0
        _Run ("How far one has come", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-40" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Space.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _From, _To;
                float _Much, _Far, _Run;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 at : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.pos = TransformObjectToHClip(p.xyz); o.at = p.xyz; return o; }
            half3 Lines(float a, float z, float many, float speed, float len)
            {
                float x = a * many, i = floor(x), h = SpaceHash(float3(i, many, 3)), h2 = SpaceHash(float3(i, many, 9));
                float f = frac(z * lerp(0.7, 1.6, h2) + _Run * speed * (0.7 + 0.6 * h) + h * 7);
                float body = smoothstep(0, len, f) * smoothstep(1, 0.92, f), thin = saturate(1 - abs(frac(x) - 0.5) * lerp(2.4, 6, h2));
                return lerp(lerp(_From.rgb, _To.rgb, saturate(_Far * 1.4 - 0.2 + (h - 0.5) * 0.5)), 1, h2 * h2 * 0.6) * body * body * thin * thin * step(0.25, h);
            }
            half4 frag(V i) : SV_Target
            {
                float a = atan2(i.at.y, i.at.x) / 6.2831853 + 0.5, z = i.at.z;
                float2 c = normalize(i.at.xy);
                // Clouds of color drawn out along the way.
                float n = SpaceCloud(float3(c * 2.1, z * 0.7 + _Run * 0.9), 4), m = SpaceCloud(float3(c * 4.3 + 9, z * 1.1 + _Run * 1.5), 4);
                half3 body = lerp(_From.rgb, _To.rgb, saturate(_Far + (n - 0.5) * 1.3));
                half3 o = body * (0.05 + 0.9 * smoothstep(0.42, 0.8, n) * smoothstep(0.2, 0.75, m)) + body.brg * smoothstep(0.55, 0.8, m) * 0.22;
                o += Lines(a, z, 70, 1.3, 0.7) * 1.1 + Lines(a, z + 3, 170, 2.1, 0.85) * 0.8 + Lines(a, z + 7, 31, 0.8, 0.5) * 0.5;
                // The light at its end.
                float end = saturate((z + 0.1) / 1.1);
                o += lerp(_To.rgb, 1, 0.55) * (pow(end, 7) * 2.6 + pow(end, 2.5) * 0.35);
                float fill = smoothstep(0.35, 0.95, _Much + (n - 0.5) * 0.25);
                return half4(o * _Much * lerp(0.75, 1, fill), fill);
            }
            ENDHLSL
        }
    }
}
