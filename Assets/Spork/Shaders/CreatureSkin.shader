// The land creatures' skin and parts. One material draws a whole creature: each corner of a mesh says whether it is skin
// (coloured by the creature's own colours and pattern) or painted (teeth, eyes, horns: its own colour).
//   COLOR      rgb = paint colour (or shading, for skin), a = 1 for skin, 0 for painted
//   TEXCOORD0  x = -1 back .. +1 belly, y = how much pattern, z = how much second colour, w = shine
//   TEXCOORD1  xyz = where the point is on the resting creature (the pattern sticks to it), w = 0 head .. 1 tail
Shader "Spork/CreatureSkin"
{
    Properties
    {
        [MainColor] _BaseColor ("Body", Color) = (0.45, 0.86, 0.74, 1)
        _AccentColor ("Second colour", Color) = (0.2, 0.45, 0.5, 1)
        _BellyColor ("Belly", Color) = (0.9, 0.95, 0.85, 1)
        _Pattern ("Pattern", Float) = 0
        _Shine ("Shine", Range(0, 1)) = 0.3
        _Glow ("Lit up (editor)", Range(0, 1)) = 0
        _Scales ("Fish scales", Range(0, 1)) = 0
        _Unlit ("No shading (backdrops)", Range(0, 1)) = 0
        _Soot ("Black with soot", Range(0, 1)) = 0
        _Felt ("Covered by the Smother", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _AccentColor, _BellyColor;
            half _Pattern, _Shine, _Glow, _Unlit, _Scales, _Soot, _Felt;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Creature"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "FireLight.hlsl"
            #include "Sea.hlsl"
            #include "Smother.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float4 skin : TEXCOORD0; float4 rest : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float4 skin : TEXCOORD2;
                float4 rest : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.skin = v.skin;
                o.rest = v.rest;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float3 Hash3(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float Noise(float3 p)
            {
                float3 i = floor(p), f = p - i;
                f = f * f * (3 - 2 * f);
                float4 a = float4(Hash3(i).x, Hash3(i + float3(1, 0, 0)).x, Hash3(i + float3(0, 1, 0)).x, Hash3(i + float3(1, 1, 0)).x);
                float4 b = float4(Hash3(i + float3(0, 0, 1)).x, Hash3(i + float3(1, 0, 1)).x, Hash3(i + float3(0, 1, 1)).x, Hash3(i + float3(1, 1, 1)).x);
                float4 z = lerp(a, b, f.z);
                float2 y = lerp(z.xy, z.zw, f.y);
                return lerp(y.x, y.y, f.x);
            }

            // The distance to the nearest and second nearest scattered point.
            float2 Cells(float3 p, out float size)
            {
                float3 i = floor(p), f = p - i;
                float2 d = 8;
                size = 0;
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                        {
                            float3 g = float3(x, y, z), h = Hash3(i + g + 17);
                            float3 r = g + 0.15 + h * 0.7 - f;
                            float m = dot(r, r);
                            if (m < d.x) { d.y = d.x; d.x = m; size = h.x; }
                            else if (m < d.y) d.y = m;
                        }
                return sqrt(d);
            }

            // How much of the second colour there is at a point of the skin.
            float PatternAt(float3 p, float back, float along)
            {
                int kind = (int)round(_Pattern);
                float belly = smoothstep(0.75, 0.1, -back);
                if (kind == 2)
                {
                    float size;
                    float2 c = Cells(p * 4.6, size);
                    float r = lerp(0.2, 0.42, size);
                    return smoothstep(r + 0.04, r - 0.04, c.x) * belly;
                }
                if (kind == 3)
                {
                    float w = sin(p.z * 17 + (Noise(p * 3.5) - 0.5) * 5.0);
                    return smoothstep(0.1, 0.38, w - (1 - belly) * 1.2 + back * 0.25);
                }
                if (kind == 4)
                {
                    float size;
                    float2 c = Cells(p * 2.9 + 5, size);
                    return smoothstep(0.05, 0.13, c.y - c.x) * smoothstep(0.55, -0.1, -back);
                }
                if (kind == 5) return smoothstep(0.12, 0.42, back + (Noise(p * 6) - 0.5) * 0.45);
                if (kind == 6) return smoothstep(-0.15, 0.15, sin(along * 34)) * smoothstep(0.35, 0.62, along);
                return 0;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);

                float back = -i.skin.x;
                half3 body = _BaseColor.rgb * (0.94 + 0.12 * Noise(i.rest.xyz * 9));
                body = lerp(body, _BellyColor.rgb, smoothstep(0.15, 0.85, i.skin.x));
                body = lerp(body, _AccentColor.rgb, saturate(PatternAt(i.rest.xyz, back, i.rest.w) * i.skin.y) * 0.92);
                body = lerp(body, _AccentColor.rgb, saturate(i.skin.z));
                half scaleShine = 0;
                if (_Scales > 0)
                {
                    // Rows of overlapping scales on the sides, fading out on the head and belly, and a gill behind the cheek.
                    float w = i.skin.y * i.color.a * _Scales;
                    float round_ = atan2(i.rest.x, i.rest.y);
                    float2 q = float2(i.rest.z * 11, round_ * 6.5);
                    float row = floor(q.x);
                    float2 f = float2(frac(q.x), frac(q.y + 0.5 * fmod(abs(row), 2)) - 0.5);
                    float arc = f.x - f.y * f.y * 1.5;
                    float on = w * smoothstep(0.24, 0.4, i.rest.w) * smoothstep(0.98, 0.8, i.rest.w) * smoothstep(0.75, 0.2, i.skin.x);
                    float far = saturate(1.6 - fwidth(q.x) * 2.4 - fwidth(q.y) * 0.8);
                    float line_ = smoothstep(0.0, 0.1, arc) * smoothstep(0.42, 0.1, arc);
                    body *= 1 - line_ * 0.2 * on * far;
                    scaleShine = on * far * smoothstep(0.35, 0.95, frac(arc)) * 0.5;
                    float gill = i.rest.w - 0.235 - cos(round_ * 2 + 3.14159) * 0.018;
                    float gillOn = w * smoothstep(0.45, 0.75, abs(round_)) * smoothstep(2.5, 2.15, abs(round_));
                    body *= 1 - 0.34 * gillOn * smoothstep(0.013, 0.004, abs(gill));
                    body *= 1 + 0.12 * gillOn * smoothstep(0.0, -0.05, gill) * smoothstep(-0.1, -0.03, gill);
                }
                half3 c = lerp(i.color.rgb, body * i.color.rgb, i.color.a);
                if (_Unlit > 0.5) return half4(MixFog(c, i.fog), 1);

                half shine = lerp(i.skin.w, _Shine, i.color.a);
                if (_Soot > 0)
                {
                    // Thick everywhere, with here and there a smudge where some colour comes through.
                    half thick = _Soot * lerp(0.965, 1, smoothstep(0.25, 0.5, Noise(i.rest.xyz * 7 + 3)));
                    c = lerp(c, half3(0.022, 0.02, 0.024) * (0.7 + 0.8 * Noise(i.rest.xyz * 31)), thick);
                    shine *= 1 - 0.7 * _Soot;
                }
                Light sun = SurfaceSun(i.positionWS);
                // Skin: fine cushions and pores, wet or dry. Eyes, teeth and claws stay smooth.
                half rough = lerp(0.62, 0.2, saturate(shine));
                float3 fine = n;
                half3 lamps = 0;
                if (_Felt > 0)
                {
                    // Felt from head to foot, and pale lamps where its eyes were.
                    half eye = i.color.a < 0.5 && i.skin.w > 0.9 ? 1 : 0;
                    half3 f = Felt(i.rest.xyz * 2.4 + 5, 1, fine);
                    c = lerp(f * (0.75 + 0.5 * i.color.a), half3(0.5, 0.38, 0.24), eye);
                    lamps = eye * half3(1, 0.68, 0.32) * 1.1;
                    rough = lerp(0.92, 0.4, eye);
                }
                else if (i.color.a > 0.05)
                {
                    float3x3 turned = (float3x3)GetObjectToWorldMatrix();
                    float3 rm = normalize(mul(n, turned));
                    half2 k = RealMap(REAL_SKIN, i.rest.xyz, rm, 0.48, 0.26 * i.color.a, turned / max(length(turned._m00_m10_m20), 1e-4), fine);
                    rough = clamp(rough + (k.x - 0.5) * 0.24 - 0.045, 0.16, 0.87);
                    c *= lerp(1, 0.88 + 0.22 * k.y, i.color.a);
                }
                Real s = RealSurface(c * lerp(1, 0.8, i.color.a), fine, i.positionWS, i.positionCS.xy, rough);
                s.wrap = 0.28 * i.color.a;
                s.lamps = FireLight(i.positionWS, n) + sun.color * half3(0.13, 0.11, 0.07) * saturate(0.35 - n.y * 0.65);
                float nl = dot(n, sun.direction);
                half wrap = saturate((nl + 0.3) / 1.3);
                half shade = lerp(1, sun.shadowAttenuation, saturate(nl * 4 + 0.6));
                half3 around = RealAround(n);
                float3 h = normalize(sun.direction + v);
                half3 lit = RealLight(s, sun, shade);
                // Backlit skin transmits a little warmth along thin silhouettes, never through eyes or claws.
                float rim = pow(1 - saturate(dot(n, v)), 2);
                half transmit = rim * saturate(-nl + 0.15) * i.color.a * sun.shadowAttenuation;
                lit += sqrt(max(c, 0)) * sun.color * half3(0.24, 0.095, 0.065) * transmit;

                lit += SeaSun(i.positionWS, n, sun.color) * c * (0.4 + 0.6 * sun.shadowAttenuation);
                // Scales flash silver as the fish turns.
                lit += scaleShine * sun.color * (0.25 * wrap + 0.6 * pow(saturate(dot(n, h)), 10));
                // A soft bright edge against the sky.
                half edge = pow(1 - saturate(dot(n, v)), 3.5);
                lit += c * 0.12 * around * edge * saturate(n.y * 0.6 + 0.6);
                lit = lerp(lit, half3(1, 0.95, 0.7), _Glow * (0.16 + 0.5 * edge));
                return half4(RealAir(lit + lamps, i.positionWS, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(float4 pos : POSITION, float3 nrm : NORMAL) : SV_POSITION
            {
                float4 p = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(pos.xyz), TransformObjectToWorldNormal(nrm), _LightDirection));
                #if UNITY_REVERSED_Z
                    p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return p;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 pos : SV_POSITION; float3 n : TEXCOORD0; };
            V vert(float4 pos : POSITION, float3 nrm : NORMAL) { V o; o.pos = TransformObjectToHClip(pos.xyz); o.n = TransformObjectToWorldNormal(nrm); return o; }
            half4 frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
        // How it moves, for the smoothing over time and the blur.
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ColorMask RG
            HLSLPROGRAM
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }
}
