// The sky over a place on a planet: its air (or none, then it is black and full of stars), its sun, its neighbors as they really stand there, its own
// ring from below, and its clouds. See SiteSky.cs.
Shader "Spork/SiteSky"
{
    Properties
    {
        _Air ("How much air", Range(0, 1)) = 1
        _Cloud ("Clouds (alpha: how many)", Color) = (1, 1, 1, 0.4)
        _Sun ("How big the sun is (cos), its glow", Vector) = (0.9993, 1, 0, 0)
        _RingUp ("The ring's own up (w: from, 0 none)", Vector) = (0, 1, 0, 0)
        _RingOne ("Ring (alpha: how far)", Color) = (1, 1, 1, 2)
        _RingTwo ("Ring", Color) = (1, 1, 1, 1)
        _Count ("Neighbors", Float) = 0
        _Late ("How late it is", Range(0, 1)) = 0
        [HDR] _Veils ("Veils of light (alpha: how much)", Color) = (0.2, 1, 0.7, 0)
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
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Land.hlsl"
            #include "Space.hlsl"
            half4 _SporkSunColor;
            half4 _Cloud, _RingTwo, _Veils;
            float4 _Sun, _RingUp, _RingOne;
            float _Air, _Count, _Late;
            // Neighbors: which way (xyz) and how big (w, radians); their colors, low (a: how much sea) and high (a: how much air).
            float4 _Near[6], _NearA[6], _NearB[6], _NearC[6];
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.pos = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir), sd = normalize(_SporkSunTo.xyz);
                float up = max(d.y, 0), sun = saturate(dot(d, sd)), thick = saturate(_Air * 1.15);
                half3 air = lerp(_SporkSkyLow.rgb, _SporkSkyMid.rgb, smoothstep(0, 0.22, up));
                air = lerp(air, _SporkSkyTop.rgb, smoothstep(0.12, 0.85, up));
                // (Thin air: dark overhead, a band of light over the ground.)
                float veil = saturate(thick * (1 + 0.6 * pow(1 - up, 4)));
                half3 c = half3(0.012, 0.012, 0.03);
                // The band of stars, and the stars.
                float band = dot(d, normalize(float3(-0.42, 0.5, 0.7))), in_ = exp(-band * band * 14);
                float haze = SpaceCloud(d * 3.2 + 5, 4), dark = SpaceCloud(d * 5 + 40, 4);
                c += half3(0.13, 0.08, 0.2) * smoothstep(0.35, 0.8, haze) * in_ * (1 - 0.8 * smoothstep(0.45, 0.6, dark));
                for (int k = 0; k < 3; k++)
                {
                    float3 p = d * (k == 0 ? 60 : k == 1 ? 120 : 230), id = floor(p);
                    float h = SpaceHash(id + k * 57);
                    float r = length(p - id - 0.5 - (float3(SpaceHash(id + 3), SpaceHash(id + 5), SpaceHash(id + 9)) - 0.5) * 0.5);
                    c += lerp(half3(0.6, 0.75, 1), half3(1, 0.8, 0.65), SpaceHash(id + 21)) * smoothstep(0.24, 0.03, r) * step(0.975 - in_ * 0.03, h) * (k == 0 ? 2.6 : k == 1 ? 1.5 : 0.7);
                }
                // (Late in the day the brightest stars come through the air.)
                float night = _Late * smoothstep(0.05, 0.5, up) * (1 - pow(sun, 3) * 0.8);
                half3 stars = c * night * 1.5;
                c *= (1 - veil) * (1 - veil);
                half3 sunlight = _SporkSunColor.rgb;
                half3 far = 0;
                float hide = 0;
                [loop] for (int j = 0; j < (int)_Count; j++)
                {
                    float3 to = _Near[j].xyz;
                    float big = _Near[j].w, x = dot(d, to);
                    if (x < cos(min(big * 1.25, 1.5))) continue;
                    // The place on its disc, and from that on its ball.
                    float3 off = (d / x - to) / tan(big);
                    float r2 = dot(off, off);
                    float edge = 1 - r2, wide = fwidth(r2) + 1e-4;
                    float rim = smoothstep(1.3, 1, r2) * step(1, r2) * _NearB[j].a;
                    half3 airy = _NearC[j].rgb * rim * rim * 0.35 * saturate(dot(normalize(off), sd) + 0.5);
                    far += airy;
                    if (edge < -wide) continue;
                    float3 n = normalize(off - to * sqrt(max(edge, 0)));
                    float day = smoothstep(-0.08, 0.35, dot(n, sd));
                    float3 q = n * 1.7 + _NearC[j].a * 17;
                    float h = SpaceCloud(q, 5), over = smoothstep(0.52, 0.68, SpaceCloud(q * 1.6 + float3(0, 5, 0), 4)) * _NearB[j].a;
                    half3 b = lerp(_NearA[j].rgb, _NearB[j].rgb, smoothstep(0.32, 0.6, h));
                    b = lerp(b, half3(0.06, 0.25, 0.5), step(h, _NearA[j].a * 0.85));
                    b = lerp(b, 1, over * 0.6);
                    b = lerp(b, _NearC[j].rgb, pow(saturate(1 + dot(n, d)), 2) * 0.5 * _NearB[j].a);
                    float on = smoothstep(-wide, wide, edge);
                    c = lerp(c, b * sunlight * day * 0.55, on);
                    hide = max(hide, on);
                }
                c += far * sunlight;
                if (_RingUp.w > 0)
                {
                    // The planet's ring, seen from where one stands on it.
                    float along = dot(d, _RingUp.xyz), t = -_RingUp.y / (abs(along) < 1e-4 ? 1e-4 : along);
                    float3 at = float3(0, 1, 0) + d * t;
                    float k = (length(at) - _RingUp.w) / (_RingOne.a - _RingUp.w);
                    if (t > 0 && k > 0 && k < 1)
                    {
                        float bands = 0.4 + 0.85 * SpaceNoise(float3(k * 13, 0.5, 0)) * (0.7 + 0.6 * SpaceNoise(float3(k * 48, 7.5, 0)));
                        float a = smoothstep(0, 0.05, k) * smoothstep(1, 0.94, k) * saturate(bands) * lerp(0.1, 1, saturate(abs(k - 0.58) * 26 - 0.4));
                        c = lerp(c, lerp(_RingOne.rgb, _RingTwo.rgb, SpaceNoise(float3(k * 8, 3.5, 0))) * sunlight * 0.75, a * 0.85);
                        hide = max(hide, a * 0.4);
                    }
                }
                // The sun.
                float disc = smoothstep(_Sun.x, lerp(_Sun.x, 1, 0.25), sun) * (1 - hide);
                c += sunlight * (disc * 14 + (pow(sun, 700) * 1.3 + pow(sun, 90) * 0.22) * (0.35 + _Air) * (1 - hide));
                // The air before all that. (By day big neighbors still shine through it.)
                c = c * (1 - veil * 0.72) + air * veil * (1 - 0.35 * hide) + sunlight * _Air * (pow(sun, 8) * 0.12 + pow(sun, 60) * 0.25);
                c += _SporkSkyLow.rgb * 0.4 * exp(-up * 22) * _Air;
                c += stars * (1 - hide);
                if (_Veils.a > 0.01 && d.y > 0.02)
                {
                    // Curtains of light, slowly waving: a few steps up through them.
                    half3 all = 0;
                    [loop] for (int s = 0; s < 14; s++)
                    {
                        float y = 1 + (s + SeaHash(i.pos.xy)) * 0.075;
                        float2 q = d.xz / (d.y + 0.12) * y;
                        float w = SeaNoise(q * 0.55 + float2(_Time.y * 0.012, 3)) * 5 + SeaNoise(q * 1.3 + 9) * 1.2;
                        float fold = pow(saturate(1 - abs(frac(w + q.x * 0.12) * 2 - 1)), 4), ray = 0.55 + 0.45 * SeaNoise(float2(w * 9 + q.y * 3, _Time.y * 0.25));
                        all += lerp(_Veils.rgb, _Veils.brg, s / 13.0) * fold * ray * (1 - s / 14.0) * (1 - s / 14.0);
                    }
                    c += all * _Veils.a * 0.32 * smoothstep(0.03, 0.3, d.y) * (1 - hide * 0.7) * (0.35 + 0.65 * _Late);
                }
                if (_Cloud.a > 0.02)
                {
                    float3 q = float3(37.3, 91.7, 5) + float3(d.xz / (up + 0.16) * 0.85 + _SporkWind.xy * _Time.y * 0.009, _Time.y * 0.004);
                    float many = 0.66 - 0.32 * _Cloud.a;
                    float k0 = SpaceCloud(q * 0.75, 3) * 0.75 + SpaceBillow(q * 2.2) * 0.25, k = smoothstep(many, many + 0.12, k0);
                    float2 way = sd.xz / (sd.y + 0.35);
                    float3 q1 = q + float3(way * 0.16, 0);
                    float shade = smoothstep(many - 0.06, many + 0.25, SpaceCloud(q1 * 0.75, 3) * 0.75 + SpaceBillow(q1 * 2.2) * 0.25);
                    half3 cc = _Cloud.rgb * lerp(lerp(_SporkSkyMid.rgb, _SporkSkyLow.rgb, 0.5) * 0.9 + 0.06, sunlight * 0.8 + 0.15, 1 - shade * 0.85);
                    cc += sunlight * pow(sun, 12) * 0.5 * (1 - k) * _Cloud.rgb;
                    c = lerp(c, cc, k * smoothstep(0.02, 0.2, up) * 0.94);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
