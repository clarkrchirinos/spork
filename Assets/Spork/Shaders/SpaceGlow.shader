// All that is made of light on a planet's ground: beams, balls of light, bubbles, rings and tall lights, all in one mesh (see Glow.cs).
//   COLOR = its light; TEXCOORD0 x, y = where on its card, z = what it is, w = its own number
//   0 a beam or ring's edge (x across -1..1, y along), 1 a ball of light, 2 a bubble, 3 a tall light (y up 0..1), 4 a star, 5 a soft patch on the ground
Shader "Spork/SpaceGlow"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+14" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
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
            struct V { float4 pos : SV_POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; };
            V vert(float4 p : POSITION, float4 color : COLOR, float4 uv : TEXCOORD0) { V o; o.pos = TransformObjectToHClip(p.xyz); o.color = color; o.uv = uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float2 p = i.uv.xy;
                float kind = i.uv.z, t = _Time.y, r = length(p);
                half3 c = i.color.rgb;
                half a = i.color.a;
                if (kind < 0.5)
                {
                    float x = abs(p.x), run = SpaceNoise(float3(p.y * 1.6 - t * 9, i.uv.w * 7, x * 1.5));
                    float soft = pow(saturate(1 - x), 2.2), core = smoothstep(0.34, 0.06, x);
                    half strong = saturate(max(c.r, max(c.g, c.b)));
                    half3 o = c * soft * (0.6 + 0.7 * run) + lerp(c, strong, 0.4) * core * 0.9;
                    return half4(o * a, saturate(soft * 0.55 + core * 0.4) * a * strong);
                }
                if (kind < 1.5)
                {
                    float soft = pow(saturate(1 - r), 2.4), core = smoothstep(0.34, 0.12, r);
                    return half4((c * soft * 1.2 + lerp(c, 1, 0.7) * core * 1.3) * a, saturate(soft * 0.3 + core * 0.7) * a);
                }
                if (kind < 2.5)
                {
                    float edge = saturate((1 - r) / max(fwidth(r), 1e-4)), rim = pow(saturate(r), 5);
                    float turn = SpaceNoise(float3(p * 1.7, t * 0.5 + i.uv.w * 9)) * 6 + r * 5 + t * 0.6;
                    half3 many = 0.5 + 0.5 * cos(turn + float3(0, 2.1, 4.2));
                    float2 h = p - float2(-0.36, 0.42);
                    float shine = smoothstep(0.2, 0.05, length(h * float2(1, 1.5))) + 0.5 * smoothstep(0.1, 0.03, length(p - float2(0.42, -0.45)));
                    half3 o = lerp(c, many, 0.55) * (0.1 + 0.95 * rim) + shine * 0.95;
                    return half4(o * a * edge, (0.1 + 0.42 * rim + 0.5 * shine) * a * edge);
                }
                if (kind < 3.5)
                {
                    float x = abs(p.x), rays = SpaceNoise(float3(p.x * 3.2 + i.uv.w * 5, p.y * 2.2 - t * 0.5, t * 0.25));
                    float body = pow(saturate(1 - x * x), 2.5), up = pow(saturate(1 - p.y), 1.3), core = smoothstep(0.34, 0, x) * up;
                    half strong = saturate(max(c.r, max(c.g, c.b)));
                    half3 o = c * body * up * (0.5 + 0.9 * rays) + lerp(c, strong, 0.4) * core * 0.6;
                    // (It covers what is behind it a little, so that it shows before a bright sky, too.)
                    return half4(o * a, saturate(body * up * 0.55 + core * 0.3) * a * strong);
                }
                if (kind < 4.5)
                {
                    float2 q = abs(p);
                    float cross_ = saturate(1 - (pow(q.x, 0.5) + pow(q.y, 0.5))) , soft = pow(saturate(1 - r), 3);
                    half3 o = c * (soft * 0.8 + cross_ * 2) + pow(cross_, 1.5) * 2.5;
                    return half4(o * a, saturate(soft * 0.2 + cross_) * a);
                }
                if (kind > 6.5)
                {
                    // A strip on the ground: two bright edges, and arrows that run along it.
                    float x = abs(p.x), edge = smoothstep(0.76, 0.9, x) * smoothstep(1, 0.94, x), run = frac(p.y * 0.45 + x * 0.5 - t * 1.6);
                    half strong = saturate(max(c.r, max(c.g, c.b))), in_ = 0.22 + 0.3 * smoothstep(0.55, 1, run) * smoothstep(1, 0.7, x);
                    return half4(c * (edge * 1.3 + in_) * a, (edge * 0.7 + in_ * 0.7) * a * strong);
                }
                if (kind > 5.5) { float soft = saturate(1 - r); return half4(c * soft * soft * (1.5 - 0.5 * soft) * a, 0); }
                float ring = smoothstep(0.76, 0.9, r) * smoothstep(1, 0.93, r), in_ = smoothstep(1, 0.1, r);
                half much = saturate(max(c.r, max(c.g, c.b)));
                return half4(c * (ring * 1.3 + in_ * 0.35) * a, (ring * 0.75 + in_ * 0.3) * a * much);
            }
            ENDHLSL
        }
    }
}
