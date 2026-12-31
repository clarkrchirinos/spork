// The sky over the land at any time of day: haze by the horizon, deeper overhead, drifting clouds lit from the sun's side, the
// sun, and at night the moon and the stars. DayCycle says what colours it has now.
Shader "Spork/LandSky"
{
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
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Land.hlsl"
            #include "Space.hlsl"
            half4 _SporkSunColor;
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.pos = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
            // How thick the clouds are at a place overhead.
            float Thick(float3 q)
            {
                float where = SpaceCloud(q * 0.62 + 4, 3);
                return where * 1.2 - 0.555 + (SpaceBillow(q * 1.9) - 0.5) * 0.24 + (SpaceBillow(q * 6.5 + 9) - 0.5) * 0.09;
            }
            // Heaped clouds with bright edges and greyer bellies; and towers of them far off over the sea.
            half3 FineClouds(half3 c, float3 d, float3 sd, float sun, float night, half3 warm)
            {
                half3 white = lerp(lerp(half3(1.4, 1.4, 1.42), _SporkSunColor.rgb * 0.85, 0.4), _SporkSkyLow.rgb * 1.7, night);
                half3 grey = lerp(_SporkSkyMid.rgb, _SporkSkyLow.rgb, 0.52) * lerp(half3(0.48, 0.55, 0.66), 0.8, night);
                float up = max(d.y, 0);
                // Far off.
                float2 flat_ = normalize(d.xz + 1e-5);
                float drift = _Time.y * 0.0012;
                float tall = smoothstep(0.36, 0.62, SpaceCloud(float3(flat_ * 1.9 + float2(23.4, 61.8) + drift, 3), 3)) * 0.24;
                float3 far = float3(flat_ * 13 + float2(51, 17), d.y * 21);
                float bulge = SpaceBillow(far * 0.55) * 0.65 + SpaceBillow(far * 1.5 + 5) * 0.35;
                float edge = tall * (0.35 + 0.9 * bulge) - up;
                float on = smoothstep(0, 0.012, edge) * smoothstep(0.0, 0.035, up) * smoothstep(0.02, 0.06, tall);
                if (on > 0.001)
                {
                    float to = SpaceBillow(far * 0.55 + float3(sd.xz * 0.35, sd.y * 0.5)) * 0.65 + SpaceBillow(far * 1.5 + 5 + float3(sd.xz * 0.35, sd.y * 0.5)) * 0.35;
                    half lit = saturate(0.6 + (bulge - to) * 1.5 + 0.3 * smoothstep(0.05, 0, edge));
                    half3 cc = lerp(grey, white, lit) + warm * pow(sun, 6) * 0.25;
                    c = lerp(c, lerp(cc, _SporkSkyLow.rgb, 0.62 - 0.35 * saturate(up / 0.16)), on * lerp(0.95, 0.6, night));
                }
                // Overhead.
                // (Far from the middle of the noise, where it mirrors itself.)
                float3 q = float3(37.3, 91.7, 5) + float3(d.xz / (up + 0.16) * 0.85 + _SporkWind.xy * _Time.y * 0.007, _Time.y * 0.004);
                float k = Thick(q), high = smoothstep(0.05, 0.2, up);
                float over = smoothstep(0.0, 0.075, k) * high;
                if (over > 0.001)
                {
                    float2 way = sd.xz / (sd.y + 0.35);
                    float shadow = max(0, Thick(q + float3(way * 0.11, 0))) + max(0, Thick(q + float3(way * 0.26, 0))) * 0.7;
                    // Slant optical depth across the illuminated face, and soft multiple scattering underneath.
                    float rim = saturate((k - Thick(q + float3(way * 0.055, 0.045))) * 6);
                    half lit = exp(-shadow * 6.7) * (1 - 0.4 * smoothstep(0.05, 0.3, k)) + rim * 0.24;
                    half3 cc = lerp(grey, white, saturate(lit * 1.15));
                    // The sun through the thin edges.
                    cc += warm * (pow(sun, 10) * 0.6 + pow(sun, 60)) * smoothstep(0.16, 0.0, k) * 0.7;
                    c = lerp(c, cc, over * lerp(0.96, 0.6, night));
                }
                // Thin streaks, very high.
                float streak = SpaceCloud(float3(q.x * 0.35 + q.y * 0.1, q.y * 1.5, 9) + SpaceNoise(q * 0.8) * 0.4, 4);
                return lerp(c, white, smoothstep(0.5, 0.8, streak) * 0.28 * high * (1 - over) * (1 - night));
            }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir), sd = normalize(_SporkSunTo.xyz);
                float up = max(d.y, 0), night = _SporkSunTo.w, sun = saturate(dot(d, sd));
                half3 c = lerp(_SporkSkyLow.rgb, _SporkSkyMid.rgb, smoothstep(0, 0.22, up));
                c = lerp(c, _SporkSkyTop.rgb, smoothstep(0.12, 0.85, up));
                if (night > 0.01)
                {
                    // Stars: one in some of the squares of a fine grid, each twinkling in its own time.
                    float3 q = d * 90, id = floor(q);
                    float h = SpaceHash(id + 3), r = length(q - id - 0.5 - (float3(SpaceHash(id + 11), SpaceHash(id + 23), SpaceHash(id + 37)) - 0.5) * 0.6);
                    c += half3(0.9, 0.95, 1.1) * step(0.965, h) * smoothstep(0.24, 0.02, r) * (0.65 + 0.35 * sin(_Time.y * (1 + h * 3) + h * 400)) * night * smoothstep(0.02, 0.25, up) * 1.4;
                    float moon = smoothstep(0.99905, 0.9993, sun);
                    float spots = SpaceNoise(d * 46) * 0.6 + SpaceNoise(d * 110) * 0.4;
                    c = lerp(c, half3(1, 0.98, 0.9) * (0.75 + 0.5 * spots), moon * night);
                    c += half3(0.5, 0.6, 0.9) * (pow(sun, 40) * 0.16 + pow(sun, 500) * 0.3) * night;
                }
                half3 warm = _SporkSunColor.rgb * (1 - night);
                c += warm * (pow(sun, 8) * 0.12 + pow(sun, 90) * 0.3) + warm * smoothstep(0.9991, 0.9995, sun) * 2.5;
                // The opposite side of the sky stays cool. A lower sun leaves a band of amber in the haze.
                half sunset = (1 - smoothstep(0.12, 0.47, sd.y)) * (1 - night);
                c *= lerp(half3(0.8, 0.9, 1.03), 1, saturate(night + sun * sun));
                c += half3(0.78, 0.26, 0.085) * sunset * exp(-up * 5) * (0.35 + sun * sun);
                return half4(FineClouds(c, d, sd, sun, night, warm), 1);
            }
            ENDHLSL
        }
    }
}
