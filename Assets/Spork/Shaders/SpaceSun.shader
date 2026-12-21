// The sun: a boiling ball of light with slow streamers and flames round it.
Shader "Spork/SpaceSun"
{
    Properties
    {
        _Hot ("Hottest", Color) = (1, 0.93, 0.62, 1)
        _Warm ("Warm", Color) = (1, 0.55, 0.12, 1)
        _Edge ("Edge", Color) = (0.95, 0.2, 0.04, 1)
        _Fill ("The ball's share of the card", Range(0.05, 1)) = 0.24
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Space.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Hot, _Warm, _Edge;
                float _Fill;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            V vert(float4 pos : POSITION, float2 uv : TEXCOORD0) { V o; o.pos = TransformObjectToHClip(pos.xyz); o.p = (uv * 2 - 1) / _Fill; return o; }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.p), t = _Time.y * 0.06;
                float ball = saturate((1 - r) / max(fwidth(r), 1e-4) + 0.5);
                float room = 1 / _Fill - 1, o = saturate((r - 1) / room);
                float2 d = i.p / max(r, 1e-4);
                // Streamers: uneven round the edge, and slowly changing.
                float ray = SpaceCloud(float3(d * 2.6, t * 0.9), 4);
                float fine = SpaceNoise(float3(d * 9, t * 2 - o * 3));
                float reach = lerp(3.2, 9, saturate(1.35 - ray * 2));
                half3 c = _Warm.rgb * exp(-o * reach) * (0.62 + 0.35 * fine) + _Edge.rgb * exp(-o * 3.2) * 0.24;
                // Little flames licking off the edge.
                float lick = SpaceCloud(float3(d * 7, t * 3) , 3) * 0.17 - 0.035;
                c += _Warm.rgb * smoothstep(lick, 0, r - 1) * step(1, r) * 1.1;
                c *= pow(1 - o, 1.4);
                if (ball > 0)
                {
                    float2 p = i.p * min(1, 0.9995 / max(r, 1e-4));
                    float3 n = float3(p, sqrt(saturate(1 - dot(p, p)))), q = n;
                    float s, k; sincos(t * 0.5, s, k);
                    q.xz = float2(q.x * k - q.z * s, q.x * s + q.z * k);
                    float3 w = float3(SpaceNoise(q * 3 + t), SpaceNoise(q * 3 + 7 - t), SpaceNoise(q * 3 + 13));
                    float boil = SpaceCloud(q * 4.5 + w * 2.2 + t * 0.7, 5);
                    float spots = smoothstep(0.32, 0.2, SpaceCloud(q * 2.2 + 31 + w * 0.6, 3));
                    half3 sun = lerp(_Edge.rgb, _Warm.rgb, smoothstep(0.18, 0.44, boil));
                    sun = lerp(sun, _Hot.rgb, smoothstep(0.4, 0.68, boil + n.z * 0.12));
                    sun *= 1 - spots * 0.5;
                    // Whiter in the middle, redder at the edge.
                    sun = sun * lerp(0.95, 1.55, n.z) + _Hot.rgb * 0.25 * n.z;
                    c = lerp(c, sun, ball);
                }
                return half4(c, max(ball, saturate(dot(c, half3(0.3, 0.3, 0.2))) * 0.5));
            }
            ENDHLSL
        }
    }
}
