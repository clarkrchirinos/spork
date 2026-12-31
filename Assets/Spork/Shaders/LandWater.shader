// The sea and the lake seen from the land: clear and light at the edge, darker further out, with waves, glints of sun, foam
// washing up the sand, and rings round whoever wades in it. How deep it is comes from the island's picture.
Shader "Spork/LandWater"
{
    Properties
    {
        [MainColor] _BaseColor ("Deep", Color) = (0.07, 0.36, 0.56, 1)
        _Shallow ("Shallow", Color) = (0.3, 0.78, 0.8, 1)
        _TrueFog ("Haze by how far each spot is, not by the corners of the sheet", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "RealWater.hlsl"
            #include "Land.hlsl"
            #include "FireLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Shallow;
                float _TrueFog;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float fog : TEXCOORD1; };
            Varyings vert(float4 p : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            float Wave(float2 p, float t)
            {
                return SeaNoise(p * 0.32 + t * float2(0.3, 0.18)) * 0.6 + SeaNoise(p * 0.9 - t * float2(0.26, 0.4)) * 0.28 + SeaNoise(p * 2.4 + t * float2(0.5, -0.6)) * 0.12;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.world.xz;
                float3 toEye = _WorldSpaceCameraPos - i.world;
                float far = length(toEye);
                float3 v = toEye / far;
                float depth = i.world.y - LandHeight(p);
                if (LandNone(p)) depth = 30;
                float w = Wave(p, t), soft = saturate(1.3 - far / 130);
                float2 slope = float2(w - Wave(p + float2(0.2, 0), t), w - Wave(p + float2(0, 0.2), t)) * 2.6 * soft;
                float rings = 0;
                for (int k = 0; k < min(_SporkTreadCount, 10); k++)
                {
                    float2 d = p - _SporkTreads[k].xy;
                    float r = length(d) / _SporkTreads[k].z;
                    if (_SporkTreads[k].w > 0.5 || r > 3.2) continue;
                    float ring = sin(r * 9 - t * 5) * saturate(1 - r / 3.2) * saturate(r * 2 - 0.6);
                    rings += max(0, ring);
                    slope += d / max(length(d), 0.05) * ring * 0.3;
                }
                float3 n = normalize(float3(slope.x, 1, slope.y));
                Light sun = GetMainLight();
                half3 day = (RealAround(float3(0, 1, 0)) + sun.color * saturate(sun.direction.y) * 0.8) * 0.62;
                half cloud = LandClouds(p);
                // Small ripples, so the mirror is never flat; none far out, where they would only flicker.
                float3 small = normalize(n + float3(SeaNoise(p * 6.1 + t * 0.9) - SeaNoise(p * 6.1 - t * 0.7 + 9), 0, SeaNoise(p * 5.3 - t * 0.8 + 21) - SeaNoise(p * 5.3 + t * 0.6 + 33)) * 0.09 * saturate(1.2 - far / 40));
                float eye = i.pos.w;
                float2 seen;
                half3 below = WaterBelow(i.pos.xy, slope, eye, seen);
                // Water takes the red out of what lies below it first, and adds its own colour.
                float way = max(depth, 0) * (1 + 1.2 * (1 - saturate(v.y)));
                half3 own = lerp(_Shallow.rgb, _BaseColor.rgb, smoothstep(0.05, 3.2, depth + (w - 0.5) * 0.7)) * (0.86 + 0.3 * w) * day * lerp(0.75, 1, cloud);
                // (Between many islands no sea bed is drawn where it is deep: there it gets dark before that.)
                if (_SporkIsleSheet.x > 0.5) below *= 1 - smoothstep(1.6, 3.6, depth);
                below *= 1 + SeaWeb(p * 0.4, t) * 0.5 * soft * saturate(depth * 2) * saturate(sun.color.g);
                half3 c = below * exp(-way * half3(1.5, 0.42, 0.34)) + own * (1 - exp(-way * half3(1.0, 0.75, 0.7)));
                // The mirror: weak looking down, whole at a slant.
                half share = 0.02 + 0.98 * pow(1 - saturate(dot(v, small)), 5);
                share *= 1 - 0.35 * saturate(far / 120);
                float3 r = reflect(-v, small);
                r.y = abs(r.y);
                c = lerp(c, WaterMirror(i.world, r, i.pos.xy, 0.08), share * saturate(depth * 5));
                // The sun's path on it.
                c += min(RealGleam(0.02, 0.13 + 0.12 * saturate(far / 150), small, v, sun.direction) * sun.color * cloud, 5) * saturate(depth * 6);
                // FireLight already contains the colors of the nearby lamps, even without a campfire.
                c += FireLight(i.world, n) * (0.07 + 0.16 * share);
                half a = smoothstep(-0.03, 0.02, depth);

                // Foam: lines of it wash in and out along the edge.
                float lace = SeaNoise(p * 1.9 + t * 0.2) * 0.6 + SeaNoise(p * 5 - t * 0.15) * 0.4;
                float wash = depth + (lace - 0.5) * 0.16, reach = 0.085 + 0.045 * sin(t * 0.8 + SeaNoise(p * 0.06) * 6);
                float foam = smoothstep(reach, reach * 0.4, wash) * smoothstep(-0.2, -0.04, depth) * (0.35 + 0.65 * smoothstep(0.36, 0.56, SeaNoise(p * 3.1 - t * 0.1) * 0.6 + lace * 0.4));
                foam = max(foam, smoothstep(0.07, 0, abs(wash - reach - 0.24)) * 0.55 * smoothstep(0.35, 0.6, lace));
                foam = max(foam, saturate(rings) * 0.45 * smoothstep(0.02, 0.15, depth));
                c = lerp(c, half3(0.9, 0.93, 0.93) * day * lerp(0.75, 1, cloud) * 1.45, saturate(foam) * (0.58 + 0.35 * SeaNoise(p * 13 + lace * 3)));
                a = max(a, saturate(foam) * 0.9);
                float fog = _TrueFog > 0.5 ? ComputeFogFactor(TransformWorldToHClip(i.world).z) : i.fog;
                return half4(RealAir(c, i.world, fog), a);
            }
            ENDHLSL
        }
    }
}
