// A planet: a flat card that works out a round, lit ball at every pixel (so its edge is always perfectly smooth), turning,
// with its own kind of ground, clouds and a glow of air round it.
Shader "Spork/SpaceBody"
{
    Properties
    {
        // Home's drawing: red = land, green = mountains, blue = how near land is.
        [MainTexture] _BaseMap ("Home's land", 2D) = "black" {}
        // 0 lava, 1 thick clouds, 2 home, 3 desert, 4 gas giant
        _Kind ("Kind", Float) = 2
        _A ("Colour", Color) = (0.5, 0.5, 0.5, 1)
        _B ("Second colour", Color) = (0.8, 0.8, 0.8, 1)
        _C ("Third colour", Color) = (1, 1, 1, 1)
        _Air ("Air (strength in alpha)", Color) = (1, 0.5, 0.78, 1)
        _Fill ("The ball's share of the card", Range(0.2, 1)) = 0.7
        _Light ("Toward the light (z toward the viewer)", Vector) = (-0.55, 0.55, 0.62, 0)
        _Spin ("Turned (radians)", Float) = 0
        _Lean ("Its axis leans (radians)", Float) = 0.3
        _Fade ("Fade", Range(0, 1)) = 1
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
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Space.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _A, _B, _C, _Air;
                float4 _Light;
                float _Kind, _Fill, _Spin, _Lean, _Fade;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            V vert(float4 pos : POSITION, float2 uv : TEXCOORD0) { V o; o.pos = TransformObjectToHClip(pos.xyz); o.p = (uv * 2 - 1) / _Fill; return o; }

            // From the ball as seen to the ball's own ground, which turns.
            float3 Ground(float3 n, float spin)
            {
                float s, c;
                sincos(_Lean, s, c);
                n.xy = float2(n.x * c - n.y * s, n.x * s + n.y * c);
                sincos(spin, s, c);
                return float3(n.x * c - n.z * s, n.y, n.x * s + n.z * c);
            }
            float3 Land(float3 q) { return SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, q.xy * 0.485 + 0.5, 0).rgb; }

            // Mountains: sharp ridges branching into smaller ones.
            float Peaks(float3 q)
            {
                float3 w = q * 17 + SpaceNoise(q * 7) * 0.6;
                float a = 1 - abs(SpaceNoise(w) * 2 - 1), b = 1 - abs(SpaceNoise(w.zxy * 2.1 + 7) * 2 - 1), c = 1 - abs(SpaceNoise(w.yzx * 4.3 + 3) * 2 - 1);
                return a * 0.5 + b * a * 0.35 + c * 0.15;
            }
            // How high the ground is (for its little shadows).
            float Height(float3 q)
            {
                if (_Kind < 0.5) return SpaceCloud(q * 3, 4) * 0.7 - smoothstep(0.16, 0, SpaceCracks(q * 2.6)) * 0.25;
                if (_Kind < 1.5) return SpaceCloud(q * float3(1.6, 5, 1.6) + SpaceNoise(q * 2.5) * 1.6, 4) * 0.35;
                if (_Kind < 2.5)
                {
                    float3 m = Land(q);
                    float land = smoothstep(0.42, 0.6, m.r);
                    return land * (0.14 + 0.34 * SpaceCloud(q * 7, 4) + m.g * (0.05 + 0.6 * Peaks(q)));
                }
                if (_Kind < 3.5)
                {
                    // Craters: round dents with a raised rim.
                    float3 c = q * 3.3, i = floor(c), f = c - i;
                    float d = distance(f, 0.35 + 0.3 * float3(SpaceHash(i), SpaceHash(i + 7), SpaceHash(i + 13))), r = 0.16 + 0.16 * SpaceHash(i + 3);
                    return SpaceCloud(q * 4, 4) * 0.6 + (smoothstep(r * 1.5, r, d) - 1.7 * smoothstep(r, r * 0.6, d)) * 0.16;
                }
                return 0;
            }

            half4 frag(V i) : SV_Target
            {
                float r = length(i.p), wide = max(fwidth(r), 1e-4);
                float ball = saturate((1 - r) / wide + 0.5);
                float3 L = normalize(_Light.xyz);
                half3 col = 0;
                // The air outside the ball, brightest toward the light.
                float2 dir = i.p / max(r, 1e-4);
                float face = saturate(dot(float3(dir, 0), L) * 0.75 + 0.45);
                float room = 1 / _Fill - 1, out_ = saturate((r - 1) / room);
                float fadeOut = saturate(1 - out_);
                half3 halo = _Air.rgb * _Air.a * (exp(-out_ * 7) * 0.75 + exp(-out_ * 2.6) * 0.28) * fadeOut * fadeOut * face;
                if (ball > 0)
                {
                    float2 p = i.p * min(1, 0.9995 / max(r, 1e-4));
                    float3 n = float3(p, sqrt(saturate(1 - dot(p, p))));
                    float3 q = Ground(n, _Spin), ql = normalize(Ground(normalize(n + L * 0.045), _Spin));
                    float h = Height(q);
                    float bump = clamp((h - Height(ql)) * 5, -0.55, 0.7);
                    half3 c; half3 glow = 0; float gloss = 0;
                    if (_Kind < 0.5)
                    {
                        float hot = smoothstep(0.13, 0.0, SpaceCracks(q * 2.6));
                        c = lerp(_A.rgb, _B.rgb, smoothstep(0.3, 0.7, SpaceCloud(q * 3, 4)));
                        glow = _C.rgb * (hot * hot * 1.8 + smoothstep(0.3, 0, SpaceCracks(q * 2.6)) * 0.12);
                    }
                    else if (_Kind < 1.5)
                    {
                        float s = SpaceCloud(q * float3(1.6, 5, 1.6) + SpaceNoise(q * 2.5) * 1.6 + _Time.y * 0.01, 5);
                        c = lerp(_A.rgb, _B.rgb, smoothstep(0.28, 0.62, s));
                        c = lerp(c, _C.rgb, smoothstep(0.55, 0.78, s));
                    }
                    else if (_Kind < 2.5)
                    {
                        float3 m = Land(q);
                        float edge = m.r + (SpaceCloud(q * 14, 3) - 0.44) * 0.22;
                        float land = smoothstep(0.47, 0.53, edge);
                        half3 sea = lerp(_A.rgb, half3(0.04, 0.4, 0.68), smoothstep(0.15, 0.75, m.b) * 0.6 + 0.12 * SpaceNoise(q * 5));
                        sea += 0.05 * smoothstep(0.44, 0.49, edge);
                        float v = SpaceCloud(q * 5 + 3, 4);
                        half3 ground = lerp(_B.rgb * 0.62, _B.rgb * 1.25, smoothstep(0.25, 0.65, v));
                        ground = lerp(ground, _C.rgb, smoothstep(0.6, 0.5, edge) * 0.35);
                        // Mountain ranges: darker, bluer rock, darkest in the valleys.
                        ground = lerp(ground, lerp(half3(0.07, 0.02, 0.14), half3(0.3, 0.1, 0.38), smoothstep(0.25, 0.85, Peaks(q))), smoothstep(0.12, 0.5, m.g + (SpaceNoise(q * 16) - 0.5) * 0.25) * 0.95);
                        c = lerp(sea, ground, land);
                        gloss = 1 - land;
                        bump *= land;
                        // Clouds drifting a little faster than the ground, with their shadows.
                        float3 k = Ground(n, _Spin * 1.35 + _Time.y * 0.006), ks = Ground(normalize(n + L * 0.05), _Spin * 1.35 + _Time.y * 0.006);
                        float3 warp = SpaceNoise(k * 2.2) * 1.3;
                        float cl = smoothstep(0.5, 0.72, SpaceCloud(k * float3(2.3, 4.2, 2.3) + warp, 5));
                        float cs = smoothstep(0.5, 0.72, SpaceCloud(ks * float3(2.3, 4.2, 2.3) + SpaceNoise(ks * 2.2) * 1.3, 4));
                        // Kept off the mountains, so they can be seen.
                        cl *= 1 - 0.9 * smoothstep(0.02, 0.4, m.g);
                        cs *= 1 - 0.9 * smoothstep(0.02, 0.4, m.g);
                        c *= 1 - 0.4 * cs * (1 - cl);
                        c = lerp(c, half3(1, 0.95, 0.98), cl * 0.88);
                        gloss *= 1 - cl;
                        bump = lerp(bump, (cl - cs) * 0.25, cl);
                    }
                    else if (_Kind < 3.5)
                    {
                        float v = SpaceCloud(q * float3(3, 6, 3), 4);
                        c = lerp(_A.rgb, _B.rgb, smoothstep(0.25, 0.7, v));
                        c = lerp(c, _C.rgb, smoothstep(0.83, 0.9, abs(q.y) + (SpaceNoise(q * 9) - 0.5) * 0.12));
                    }
                    else
                    {
                        float3 w = q; float t = _Time.y * 0.015;
                        float wob = (SpaceCloud(float3(w.x * 3 + t, w.y * 9, w.z * 3), 4) - 0.45) * 0.16;
                        float y = w.y + wob, b = SpaceNoise(float3(3.1, y * 7, 0)) * 0.6 + SpaceNoise(float3(9.7, y * 19, 0)) * 0.4;
                        c = lerp(_A.rgb, _B.rgb, smoothstep(0.25, 0.7, b));
                        c = lerp(c, _C.rgb, smoothstep(0.62, 0.8, SpaceNoise(float3(1.3, y * 12, 4))) * 0.8);
                        // One big round storm.
                        float2 st = float2(atan2(w.x, w.z) - 0.6, (w.y + 0.3) * 1.9);
                        float sd = length(st * float2(1, 1.25));
                        c = lerp(c, lerp(_C.rgb, _B.rgb, 0.5 + 0.5 * sin(sd * 40 - atan2(st.y, st.x) * 2 - _Time.y * 0.3)), smoothstep(0.3, 0.2, sd) * 0.8);
                    }
                    float nl = dot(n, L);
                    float day = smoothstep(-0.16, 0.45, nl + bump * 0.35 * smoothstep(-0.1, 0.2, nl));
                    half3 sun = lerp(half3(1, 0.55, 0.4), half3(1.12, 1.06, 0.98), smoothstep(0, 0.45, day));
                    col = c * (sun * day * (1 + bump * 0.6) * 1.15 + half3(0.05, 0.05, 0.1)) + glow;
                    float3 hv = normalize(L + float3(0, 0, 1));
                    col += gloss * half3(1, 0.9, 0.8) * (pow(saturate(dot(n, hv)), 90) * 0.75 + pow(saturate(dot(n, hv)), 14) * 0.1);
                    // The air over it, thicker toward the edge.
                    float rim = pow(1 - n.z, 2.6);
                    col += _Air.rgb * _Air.a * rim * smoothstep(-0.35, 0.5, nl) * 0.8;
                }
                return half4(lerp(halo, col, ball), max(ball, saturate(dot(halo, half3(0.3, 0.4, 0.3))) * 0.6)) * _Fade;
            }
            ENDHLSL
        }
    }
}
