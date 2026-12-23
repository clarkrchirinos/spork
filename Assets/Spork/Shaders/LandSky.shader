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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Land.hlsl"
            #include "Space.hlsl"
            half4 _SporkSunColor;
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.pos = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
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
                // Clouds, lighter on the side toward the sun.
                float2 p = d.xz / (up + 0.2) * 0.75 + _SporkWind.xy * _Time.y * 0.006;
                float3 q2 = float3(p, _Time.y * 0.004);
                float bend = SpaceNoise(q2 * 1.7) * 0.6;
                float cl = SpaceCloud(q2 + bend, 5), to = SpaceCloud(q2 + bend + float3(sd.xz, 0) * 0.14, 5);
                float on = smoothstep(0.47, 0.72, cl) * smoothstep(0.015, 0.16, up);
                half3 dark = lerp(_SporkSkyMid.rgb, _SporkSkyLow.rgb, 0.6) * 0.9;
                half3 bright = lerp(half3(1.08, 1.06, 1.04) * lerp(half3(1, 1, 1), _SporkSunColor.rgb, 0.6), _SporkSkyLow.rgb * 1.5, night);
                half3 cc = lerp(dark, bright, saturate(0.55 + (cl - to) * 5)) + warm * pow(sun, 8) * 0.3;
                c = lerp(c, cc, on * lerp(0.88, 0.55, night));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
