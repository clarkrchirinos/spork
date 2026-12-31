// A small planet on the star map's card: only a round picture of it, in its own colors.
Shader "Spork/MapGlobe"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _A ("Low", Color) = (0.3, 0.3, 0.3, 1)
        _B ("Middle", Color) = (0.5, 0.5, 0.5, 1)
        _C ("High", Color) = (1, 1, 1, 1)
        _Sea ("Sea (alpha: how high)", Color) = (0, 0.2, 0.5, 0)
        _Air ("Air (alpha: how much)", Color) = (0.5, 0.7, 1, 0.5)
        _Cloud ("Clouds (alpha: how many)", Color) = (1, 1, 1, 0)
        _Glow ("Glow (alpha: how much)", Color) = (0, 0, 0, 0)
        _Seed ("Seed", Vector) = (0, 0, 0, 0)
        _Ring ("Ring from, to", Vector) = (0, 0, 0, 0)
        _Dark ("Nobody has seen it yet", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Space.hlsl"
            half4 _A, _B, _C, _Sea, _Air, _Cloud, _Glow;
            float4 _Seed, _Ring;
            float _Dark;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            V vert(float4 p : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR) { V o; o.pos = TransformObjectToHClip(p.xyz); o.uv = uv * 2 - 1; o.color = color; return o; }
            half4 frag(V i) : SV_Target
            {
                float2 p = i.uv / (_Ring.y > 0 ? 0.5 : 0.8);
                float r = length(p), e = fwidth(r);
                float3 L = normalize(float3(-0.55, 0.6, 0.6));
                float on = smoothstep(1 + e, 1 - e, r);
                float3 n = float3(p, sqrt(saturate(1 - r * r)));
                float s, k; sincos(_Time.y * 0.12, s, k);
                float3 q = float3(n.x * k - n.z * s, n.y, n.x * s + n.z * k) * 1.35 + _Seed.xyz;
                float h = SpaceCloud(q * 1.6 + SpaceNoise(q * 2) * 0.7, 6);
                half3 c = lerp(_A.rgb, _B.rgb, smoothstep(0.25, 0.48, h));
                c = lerp(c, _C.rgb, smoothstep(0.5, 0.68, h));
                float crack = SpaceCracks(q * 2.2);
                c = lerp(c, _Sea.rgb, _Sea.a > 0.02 ? smoothstep(0.02, -0.02, h - _Sea.a * 0.95) : 0);
                c = lerp(c, _Cloud.rgb, smoothstep(0.62, 0.74, SpaceCloud(q * float3(1.7, 3, 1.7) + 31, 4)) * saturate(_Cloud.a * 2));
                float day = smoothstep(-0.1, 0.7, dot(n, L));
                c = c * (day * 1.15 + 0.03) + _Glow.rgb * _Glow.a * smoothstep(0.1, 0, crack) * 0.5;
                c = lerp(c, _Air.rgb, pow(1 - n.z, 3) * _Air.a * 0.8 * day);
                c = lerp(c, half3(0.09, 0.11, 0.2) * (0.5 + day), _Dark);
                float a = on;
                half3 air = _Air.rgb * _Air.a * (1 - _Dark) * smoothstep(1.24, 1, r) * (1 - on) * saturate(0.5 + dot(normalize(p + 1e-4), L.xy)) * 0.6;
                c = c * on + air;
                if (_Ring.y > 0 && _Dark < 0.5)
                {
                    float2 w = float2(p.x + p.y * 0.25, (p.y - p.x * 0.25) * 3.6);
                    float d = length(w), ring = smoothstep(_Ring.x, _Ring.x + 0.05, d) * smoothstep(_Ring.y, _Ring.y - 0.05, d) * (0.5 + 0.5 * SpaceNoise(float3(d * 14, 1, 1))) * (w.y > 0 ? 1 - on : 1);
                    c = lerp(c, lerp(_C.rgb, 1, 0.4) * 0.85, ring * 0.85);
                    a = max(a, ring * 0.85);
                }
                return half4(c, a) * i.color.a;
            }
            ENDHLSL
        }
    }
}
