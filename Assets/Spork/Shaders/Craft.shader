// What the tribes make things of. _Kind says what this piece is: 0 painted, 1 wood, 2 reeds, 3 cloth and hides, 4 stone, 5 amber,
// 6 crystal, 7 iron and gold.
// TEXCOORD3 = which way the wood grows (none: down the slope). Pieces are darker near the ground, where they get dirty.
Shader "Spork/Craft"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Kind ("What it is made of", Float) = 0
        _Fine ("How much finer its grain is", Float) = 1
        _Soot ("Black with soot", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Kind, _Fine, _Soot;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Craft"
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
            #include "Land.hlsl"
            #include "FireLight.hlsl"
            #include "Space.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 grain : TEXCOORD3; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 own : TEXCOORD2;     // the place on the piece itself, and fog
                float3 ownNormal : TEXCOORD3;
                float3 grain : TEXCOORD4;
                float3 seen : TEXCOORD5;    // the place seen from the eye (finer than the place in the world, far from its middle)
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.seen = o.world - _WorldSpaceCameraPos;
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.own = float4(v.positionOS.xyz, ComputeFogFactor(o.positionCS.z));
                o.ownNormal = v.normalOS;
                o.grain = v.grain;
                return o;
            }

            // Stretched along one way, thin across it.
            float Strands(float3 p, float3 way, float thin, float along) { float a = dot(p, way); return SpaceNoise((p - way * a) * thin + way * a * along); }

            // Leans the light as if the surface had these ups and downs.
            float3 Relief(float3 n, float3 w, float h, float deep)
            {
                float3 dx = ddx(w), dy = ddy(w), r1 = cross(dy, n), r2 = cross(n, dx);
                float det = dot(dx, r1);
                float3 g = sign(det) * (ddx(h) * r1 + ddy(h) * r2);
                return normalize(max(abs(det), 1e-9) * n - g * deep);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal), w = i.world, p = i.own.xyz * max(_Fine, 1), v = GetWorldSpaceNormalizeViewDir(w);
                half3 c = _BaseColor.rgb;
                float far = distance(w, _WorldSpaceCameraPos), near = saturate(1.25 - far / 48), fine = saturate(1.2 - far / 22);
                float3 up = normalize(TransformWorldToObjectDir(float3(0, 1, 0), false));
                float3 m = normalize(i.ownNormal), slope = up - m * dot(up, m);
                slope = length(slope) > 0.05 ? normalize(slope) : float3(1, 0, 0);
                float3 grain = dot(i.grain, i.grain) > 0.1 ? normalize(i.grain) : slope;
                half wrap = 0, rough_ = 0.62, metal = 0, deep = 0.7;
                int map = -1;
                float turn = 1;
                float h = 0;
                int kind = (int)(_Kind + 0.5);
                if (kind == 1)
                {
                    float rough = Strands(p, grain, 24, 1.5), broad = Strands(p, grain, 7, 0.7), thin = Strands(p + 5, grain, 70, 2.5);
                    c *= lerp(1, 0.86 + broad * 0.52 + rough * 0.5, 0.35 + 0.65 * near) * (1 + (thin - 0.5) * 0.3 * fine);
                    c *= 1 - 0.45 * smoothstep(0.32, 0.16, rough) * near;
                    c *= lerp(half3(0.94, 0.98, 1.08), half3(1.08, 1.02, 0.92), broad);
                    h = rough * 0.022 * near;
                    map = REAL_WOOD; turn = 0.8; rough_ = 0.6;
                }
                else if (kind == 2)
                {
                    float straw = Strands(p, slope, 30, 1.4), bunch = Strands(p, slope, 8, 0.5), thin = Strands(p + 9, slope, 85, 2);
                    c *= lerp(1, 0.68 + straw * 0.62 + bunch * 0.44, 0.3 + 0.7 * near) * (1 + (thin - 0.5) * 0.35 * fine);
                    c *= lerp(half3(0.92, 0.96, 1.02), half3(1.1, 1.03, 0.9), bunch);
                    h = straw * 0.035 * near;
                    wrap = 0.12; map = REAL_STRAW; turn = 0.9; rough_ = 0.78; deep = 0.5;
                }
                else if (kind == 3)
                {
                    // Sewn hides and rough cloth: soft stains, threads both ways, and creases.
                    float stain = SpaceNoise(p * 1.7 + 3) * 0.6 + SpaceNoise(p * 4.3) * 0.4;
                    float3 across = normalize(cross(up + 1e-3, m));
                    float threads = Strands(p, across, 62, 6) + Strands(p, slope, 62, 6);
                    float crease = Strands(p, slope, 5.5, 0.8);
                    c *= 0.96 + stain * 0.36;
                    c *= 1 + (threads - 1) * 0.3 * fine;
                    c *= lerp(half3(1.05, 0.97, 0.88), 1, saturate(stain * 1.6));
                    h = (crease * 0.05 + threads * 0.003 * fine) * near;
                    wrap = 0.25; map = REAL_CLOTH; turn = 0.55; rough_ = 0.9; deep = 0.6;
                }
                else if (kind == 4)
                {
                    float lumps = SpaceCloud(p * 2.6, 3), speck = SpaceNoise(p * 27), crack = SpaceCracks(p * 1.9 + 4);
                    c *= 0.86 + lumps * 0.66 + (speck - 0.5) * 0.3 * near;
                    c *= 1 - 0.4 * smoothstep(0.06, 0.015, crack) * near;
                    // Lighter where the sky reaches.
                    c *= lerp(0.86, 1.14, saturate(n.y * 0.6 + 0.4));
                    h = (lumps * 0.07 + speck * 0.006 * fine) * near;
                    map = REAL_STONE; turn = 1.5; rough_ = 0.72; deep = 0.9;
                }
                else if (kind == 5)
                {
                    c *= 0.75 + 0.5 * SpaceNoise(p * 14);
                    rough_ = 0.12;
                }
                else if (kind == 6)
                {
                    // Clear crystal, with veins inside.
                    c *= 0.7 + 0.6 * SpaceNoise(p * 6 + v * 0.6);
                    rough_ = 0.06;
                }
                else if (kind == 7)
                {
                    // Beaten metal: dents from the hammer, fine scratches, darker in the hollows, bare where it is rubbed.
                    float dents = SpaceNoise(p * 5.5) * 0.65 + SpaceNoise(p * 12 + 4) * 0.35, rub = SpaceCloud(p * 2.1 + 7, 3);
                    float scratch = Strands(p, grain, 95, 3);
                    c *= 0.7 + 0.35 * dents + 0.3 * smoothstep(0.45, 0.75, rub);
                    c *= 1 + (scratch - 0.5) * 0.34 * fine;
                    h = dents * 0.035 * near;
                    map = REAL_METAL; turn = 0.7; deep = 0.45;
                    half patina = smoothstep(0.53, 0.82, 1 - rub + (0.5 - dents) * 0.65);
                    rough_ = lerp(0.21, 0.58, patina) + 0.14 * smoothstep(0.61, 0.84, scratch) * fine;
                    metal = lerp(0.95, 0.46, patina);
                    c *= lerp(1, half3(0.66, 0.61, 0.52), patina);
                }
                else
                {
                    // Small bright things, that catch the light from all around.
                    c *= 0.9 + 0.2 * SpaceNoise(p * 9) + (SpaceNoise(p * 34) - 0.5) * 0.12 * fine;
                    wrap = 0.2; rough_ = 0.42;
                }
                if (h > 0) n = Relief(n, i.seen, h / max(_Fine, 1), 0.8);
                if (map >= 0)
                {
                    float3x3 turned = (float3x3)GetObjectToWorldMatrix();
                    half2 k = RealMap(map, p, m, turn, deep, turned / max(length(turned._m00_m10_m20), 1e-4), n);
                    rough_ = saturate(rough_ + (k.x - 0.5) * 0.4);
                    c *= 0.72 + 0.56 * k.y;
                }


                if (_Soot > 0)
                {
                    half thick = _Soot * lerp(0.975, 1, smoothstep(0.25, 0.6, SpaceNoise(p * 3.7 + 11)));
                    c = lerp(c, half3(0.022, 0.02, 0.024) * (0.6 + 0.9 * SpaceNoise(p * 23)), thick);
                    rough_ = lerp(rough_, 0.95, _Soot); metal *= 1 - _Soot;
                }

                // Dust and damp near the ground.
                float above = w.y - LandHeight(w.xz);
                if (_SporkLand.w > 0.5 && above > -1.2 && above < 0.95)
                {
                    half dust = 1 - smoothstep(-0.05, 0.6, above + (SpaceNoise(w * 3.1) - 0.5) * 0.35);
                    c *= lerp(1, half3(0.58, 0.47, 0.42), dust);
                    rough_ = lerp(rough_, 0.87, dust * 0.73);
                    metal *= 1 - dust * 0.75;
                }

                Light sun = SurfaceSun(w);
                Real s = RealSurface(kind == 7 ? saturate(c * 1.25 + 0.06) : c, n, w, i.positionCS.xy, rough_);
                s.metal = metal;
                s.wrap = wrap;
                s.lamps = FireLight(w, n);
                half3 o = RealLight(s, sun, sun.shadowAttenuation * sun.distanceAttenuation * LandClouds(w.xz));
                // Amber glows from inside: more where you look straight into it.
                if (kind == 5 && _Soot < 0.5) o += c * half3(1, 0.72, 0.4) * (0.35 + 0.6 * pow(saturate(dot(n, v)), 2));
                if (kind == 6 && _Soot < 0.5) o += c * (0.22 + 0.5 * pow(saturate(dot(n, v)), 2));
                return half4(RealAir(o, w, i.own.w), 1);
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
