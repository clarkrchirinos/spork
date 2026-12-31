// The network of the Smother on the map of the stars: fuzzy strands from star to star, a tuft round every star with a world it holds, and its
// heart. TEXCOORD0: along and across a strand, or the place in a tuft. TEXCOORD1 x: 0 a strand, 1 a tuft, 2 the heart; y: 1 it hangs on the heart, 0 it withers.
Shader "Spork/MapStrand"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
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
            #include "Smother.hlsl"
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float2 sort : TEXCOORD1; half4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 sort : TEXCOORD1; half4 color : COLOR; };
            V vert(A v) { V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = v.uv; o.sort = v.sort; o.color = v.color; return o; }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y, live = i.sort.y;
                half3 dark = half3(0.004, 0.004, 0.008), rope = half3(0.085, 0.085, 0.11), lamp = half3(0.72, 0.75, 0.88);
                if (i.sort.x < 0.5)
                {
                    // Threads wound round one another, with a slow beat running along them, away from the heart.
                    float x = i.uv.x, y = i.uv.y;
                    float wide = 0.5 + 0.22 * SpaceNoise(float3(x * 0.8, 0, t * 0.15)), hair = SpaceNoise(float3(x * 2.3, y * 5 + sin(x * 1.3 + t * 0.3), 3));
                    float body = smoothstep(wide + 0.3 * hair, wide - 0.25, abs(y));
                    float twist = 0;
                    for (int k = 0; k < 3; k++) twist = max(twist, smoothstep(0.24, 0.02, abs(y - 0.42 * sin(x * 1.15 + k * 2.09 + t * 0.12))));
                    half3 c = lerp(dark, rope, twist * 0.85 + 0.15 * hair) * lerp(0.4, 1, live);
                    float run = frac(x * 0.055 - t * 0.16), beat = smoothstep(0.86, 1, run) * live;
                    c = lerp(c, lamp, beat * twist);
                    c = lerp(c, half3(0.5, 0.5, 0.6) * lerp(0.4, 1, live), smoothstep(0.55, 0.15, body) * 0.8);
                    float a = body * (0.55 + 0.45 * twist) * lerp(0.5, 0.92, live) * i.color.a;
                    return half4(c * a, a);
                }
                float2 q = i.uv * 2 - 1;
                float r = length(q), heart = step(1.5, i.sort.x), pulse = pow(0.5 + 0.5 * sin(t * 2.4), 6) * heart;
                float n = SpaceNoise(float3(normalize(q + 1e-4) * 2.6, t * 0.12)) * 0.6 + SpaceNoise(float3(normalize(q + 1e-4) * 9, 4)) * 0.4;
                float edge = 0.5 + 0.38 * n + pulse * 0.1, body = smoothstep(edge, edge - 0.3, r) * smoothstep(0.16, 0.34, r + heart);
                half3 c = lerp(dark, rope, saturate(SpaceBillow(float3(q * 3.4, 2)) * 1.1)) * lerp(0.4, 1, live);
                c = lerp(c, lamp, heart * smoothstep(0.3 + pulse * 0.14, 0.05, r));
                c = lerp(c, half3(0.5, 0.5, 0.6) * lerp(0.4, 1, live), smoothstep(0.6, 0.2, body) * 0.8);
                float a = body * lerp(0.5, 0.9, live) * i.color.a;
                return half4(c * a, a);
            }
            ENDHLSL
        }
    }
}
