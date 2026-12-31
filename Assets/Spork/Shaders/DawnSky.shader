// The sky the asteroid falls through: pink, with lit clouds, a low sun and purple mountains far off (looking along +z).
Shader "Spork/DawnSky"
{
    Properties
    {
        _Low ("By the horizon", Color) = (1, 0.72, 0.72, 1)
        _Mid ("Higher", Color) = (0.86, 0.4, 0.68, 1)
        _High ("Overhead", Color) = (0.3, 0.15, 0.5, 1)
        _Land ("Mountains", Color) = (0.4, 0.17, 0.5, 1)
        _Sun ("Toward the sun", Vector) = (0.34, 0.1, 1, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Space.hlsl"
            half4 _Low, _Mid, _High, _Land;
            float4 _Sun;
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.pos = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
            // How high the mountains stand at a place along the horizon.
            float Ridge(float x, float layer)
            {
                // Broad, rounded tops, with just a little unevenness.
                float h = SpaceNoise(float3(x * 6, layer * 7.3, 0)) * 0.62 + SpaceNoise(float3(x * 13, layer * 7.3, 3.1)) * 0.27
                    + SpaceNoise(float3(x * 29, layer * 7.3, 6.2)) * 0.08 + SpaceNoise(float3(x * 70, layer * 7.3, 9.3)) * 0.02;
                h = 0.15 + h * 0.95;
                // Lower in the middle, where the sea opens out.
                float room = smoothstep(0.05, 0.5, abs(x + 0.1 - layer * 0.12));
                return h * h * (0.035 + 0.1 * room) * (1.1 - layer * 0.25) - 0.02 * (1 - room);
            }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir), sd = normalize(_Sun.xyz);
                float up = max(d.y, 0), sun = saturate(dot(d, sd));
                half3 c = lerp(_Low.rgb, _Mid.rgb, smoothstep(0, 0.3, up));
                c = lerp(c, _High.rgb, smoothstep(0.2, 0.85, up));
                c += half3(1, 0.55, 0.3) * (pow(sun, 10) * 0.4 + pow(sun, 90) * 0.5);
                c += half3(1, 0.85, 0.6) * smoothstep(0.9991, 0.9996, sun) * 3;
                // Clouds, lit from the sun's side.
                float2 p = d.xz / (up + 0.16) * 0.95;
                p.y *= 1.6;
                float3 q = float3(p + _Time.y * 0.012, 0.4);
                float cl = SpaceCloud(q + SpaceNoise(q * 1.7) * 0.7, 5), to = SpaceCloud(q + float3(sd.x, sd.z, 0) * 0.16 + SpaceNoise(q * 1.7) * 0.7, 5);
                float on = smoothstep(0.42, 0.7, cl) * smoothstep(0.015, 0.12, up);
                half3 cc = lerp(half3(0.62, 0.32, 0.6), half3(1.15, 0.86, 0.84), saturate(0.55 + (cl - to) * 5)) + half3(1, 0.5, 0.25) * pow(sun, 8) * 0.5;
                c = lerp(c, cc, on * 0.85);
                if (d.z > 0.05)
                {
                    float x = d.x / d.z, y = d.y / d.z, px = max(fwidth(y), 1e-4);
                    for (int k = 0; k < 2; k++)
                    {
                        float layer = 1 - k, h = Ridge(x, layer);
                        float in_ = saturate((h - y) / px + 0.5);
                        // Slopes: light on the side toward the sun, folds running down.
                        float fold = SpaceCloud(float3(x * 55 + (h - y) * 70, y * 34, layer * 5), 3);
                        float lit = saturate((Ridge(x - 0.006, layer) - h) * 45 + 0.35 + (fold - 0.45) * 1.7);
                        half3 land = lerp(_Land.rgb * 0.5, _Land.rgb * 1.35 + half3(0.2, 0.06, 0.05), lit);
                        land = lerp(land, _Low.rgb * 0.92, layer * 0.5 + 0.38 * smoothstep(0.045, 0, y));
                        c = lerp(c, land, in_);
                    }
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
