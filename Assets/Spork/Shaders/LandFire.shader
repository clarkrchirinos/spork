// A fire: a few cards that turn to the camera (see Firelight.Flames). POSITION = where a card stands; TEXCOORD0 xy = its corner
// (-1..1 across, 0..1 up), z = what it shows (0 flames, 1 the glow round them, 2 sparks), w = its own number; TEXCOORD1 = half its width, its height.
Shader "Spork/LandFire"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+11" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            #include "Sea.hlsl"
            struct Varyings { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; };
            Varyings vert(float4 p : POSITION, float4 uv : TEXCOORD0, float2 size : TEXCOORD1)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(p.xyz);
                float wide = length(TransformObjectToWorldDir(float3(1, 0, 0), false)), tall = length(TransformObjectToWorldDir(float3(0, 1, 0), false));
                float3 to = normalize(_WorldSpaceCameraPos - at), side = cross(float3(0, 1, 0), to);
                side = normalize(side + float3(1e-4, 0, 0));
                // Seen from above the flames lean back a little, so they never look flat.
                float3 up = normalize(lerp(float3(0, 1, 0), cross(to, side), 0.5));
                at += side * uv.x * size.x * wide + up * uv.y * size.y * tall;
                // (In front of its own logs and coals.)
                at += to * 0.3 * wide;
                o.pos = TransformWorldToHClip(at);
                // Fires don't all burn alike.
                float3 root = TransformObjectToWorld(float3(0, 0, 0));
                o.uv = float4(uv.xyz, uv.w + frac(dot(floor(root.xz), float2(0.137, 0.311))) * 20);
                return o;
            }
            half3 Heat(float k)
            {
                half3 c = lerp(half3(0.95, 0.1, 0.03), half3(1.7, 0.36, 0.04), smoothstep(0.02, 0.22, k));
                c = lerp(c, half3(2.1, 0.95, 0.12), smoothstep(0.26, 0.46, k));
                return lerp(c, half3(2.5, 2.0, 0.85), smoothstep(0.56, 0.8, k));
            }
            half4 frag(Varyings i) : SV_Target
            {
                float x = i.uv.x, y = i.uv.y, seed = i.uv.w, t = _Time.y;
                if (i.uv.z > 1.5)
                {
                    // Sparks, whirling up and going out.
                    float2 p = float2((x + sin(y * 7 + t * 1.3 + seed) * 0.16 * y) * 5, y * 7 - t * 1.7), id = floor(p), g = p - id - 0.5;
                    float h = SeaHash(id + seed);
                    g -= (float2(SeaHash(id + 7), SeaHash(id + 19)) - 0.5) * 0.6;
                    float on = step(0.76, h) * smoothstep(0.12, 0.02, length(g)) * smoothstep(1, 0.35, y) * smoothstep(0.1, 0.25, y) * smoothstep(1, 0.6, abs(x));
                    return half4(half3(2.8, 1.25, 0.25) * on * (0.6 + 0.4 * sin(t * 23 + h * 90)), 0);
                }
                if (i.uv.z > 0.5)
                {
                    float r = length(float2(x, y * 2 - 1)), beat = 0.85 + 0.3 * (SeaNoise(float2(t * 3.1, seed)) - 0.5);
                    float glow = pow(saturate(1 - r), 2.2) * 0.42 * beat;
                    return half4(half3(1, 0.36, 0.08) * glow, 0);
                }
                // The whole flame sways, its tip most.
                x += (SeaNoise(float2(y * 1.7 - t * 1.5, seed)) - 0.5) * 1.1 * y * y + (SeaNoise(float2(y * 4 - t * 3.4, seed + 9)) - 0.5) * 0.42 * y;
                float n = SeaCloud(float2(x * 1.9 + seed * 3, y * 1.9 - t * 1.9)), fine = SeaCloud(float2(x * 4.2 - seed, y * 3.4 - t * 3.3));
                // Round at the foot, pointed at the top; tongues tear off it higher up.
                float wide = 0.78 * pow(saturate(1 - y), 0.8) * smoothstep(-0.16, 0.2, y);
                float body = 1 - abs(x) / max(wide, 0.02);
                float f = body + (n - 0.5) * (0.35 + 2.3 * y) + (fine - 0.5) * (0.25 + 0.8 * y) - y * 0.22;
                f *= smoothstep(1, 0.86, y) * smoothstep(1, 0.88, abs(i.uv.x)) * smoothstep(0, 0.05, y);
                float a = smoothstep(0.06, 0.14, f);
                float heat = saturate(f * 1.05 - y * 0.42 + 0.06);
                return half4(Heat(heat) * a, a * lerp(0.72, 0.96, heat));
            }
            ENDHLSL
        }
    }
}
