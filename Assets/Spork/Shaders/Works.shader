// Whole streets, vehicles and flags of the modern war stage: many pieces in one mesh (see Works.cs). In each corner: its colour
// (alpha 0: a window or a lamp, lit at night), what it is made of (TEXCOORD0 x, as in Craft.shader; 8 roof tiles, 9 laid stones,
// 10 leaves), how much it waves (y), and where on the surface it is, in metres (zw).
Shader "Spork/Works"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        // 0 nothing, 1 the Smother lies over it where it lies over the ground, 2 it is made of it, and sinks away with it, 3 it is made of it, 4 the same, and bent along points (SmotherBoss)
        _Felt ("The Smother", Float) = 0
        _FeltSize ("How big its folds are", Float) = 1
        // The great flower: a pale rim, or nobody would see it against a dark sky.
        _Rim ("Light along its edges", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Felt, _FeltSize, _Rim;
        CBUFFER_END
        #include "Smother.hlsl"
        // Arms and trunk of the giant of vines: built standing straight up (y counts the points), bent along 17 points in the world. w: how thick it is there.
        float4 _Bones[17], _Sides[17];
        float3 WorksBend(inout float3 p, float3 n)
        {
            float y = clamp(p.y, 0, 15.999);
            int i = (int)y;
            float k = y - i;
            float3 b = _Bones[i].xyz, c = _Bones[i + 1].xyz, a = i > 0 ? _Bones[i - 1].xyz : 2 * b - c, d = i < 15 ? _Bones[i + 2].xyz : 2 * c - b;
            float3 at = 0.5 * (2 * b + (c - a) * k + (2 * a - 5 * b + 4 * c - d) * k * k + (3 * b - a - 3 * c + d) * k * k * k);
            float3 up = 0.5 * ((c - a) + 2 * (2 * a - 5 * b + 4 * c - d) * k + 3 * (3 * b - a - 3 * c + d) * k * k);
            up /= max(length(up), 1e-4);
            float3 side = lerp(_Sides[i].xyz, _Sides[i + 1].xyz, k);
            side = normalize(side - up * dot(side, up) + 1e-5);
            float3 other = cross(side, up);
            float thick = lerp(_Bones[i].w, _Bones[i + 1].w, k);
            p = at + (side * p.x + other * p.z + up * (p.y - y)) * thick;
            return side * n.x + up * n.y + other * n.z;
        }
        float3 WorksNormal(float3 p, float3 n) { return _Felt > 3.5 ? WorksBend(p, n) : n; }
        // Cloth swings to and fro, as much as its scale is big.
        float3 WorksPlace(float3 p, float wave)
        {
            if (wave > 0) p.z += wave * (sin(_Time.y * 3.1 - p.x * 1.7) * 0.6 + sin(_Time.y * 4.7 - p.x * 2.9 + p.y) * 0.25);
            // (Its mounds sink into the ground where it draws back.)
            if (_Felt > 1.5 && _Felt < 2.5) p.y -= 9 * smoothstep(-1, 5, distance(p.xz, _SporkFelt.xy) - _SporkFelt.z);
            if (_Felt > 3.5) WorksBend(p, float3(0, 1, 0));
            return p;
        }
        ENDHLSL

        Pass
        {
            Name "Works"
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
            struct A { float4 pos : POSITION; float3 normal : NORMAL; half4 color : COLOR; float4 kind : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; half4 color : COLOR; float3 own : TEXCOORD2; float3 ownNormal : TEXCOORD3; float3 more : TEXCOORD4; float2 on : TEXCOORD5; };
            V vert(A a)
            {
                V o;
                float3 p = WorksPlace(a.pos.xyz, a.kind.y);
                o.world = TransformObjectToWorld(p);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(WorksNormal(a.pos.xyz, a.normal));
                o.color = a.color;
                o.own = a.pos.xyz;
                o.ownNormal = a.normal;
                o.on = a.kind.zw;
                o.more = float3(a.kind.xy, ComputeFogFactor(o.pos.z));
                return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            // Tiles with round ends, each row lying over the one below it. x = how high it stands there, y = its own shade.
            half2 RoofTiles(float2 on)
            {
                float2 q = on / float2(0.44, 0.36);
                float row = floor(q.y), y = q.y - row, x = frac(q.x + 0.5 * fmod(abs(row), 2));
                // (Below its round end the next one down is seen.)
                if (y < 0.34 * pow(abs(x * 2 - 1), 2.4)) { row -= 1; y += 1; }
                float2 id = float2(floor(q.x + 0.5 * fmod(abs(row), 2)), row);
                x = frac(q.x + 0.5 * fmod(abs(row), 2)) * 2 - 1;
                return half2(saturate(1.15 - y) * (1 - 0.35 * x * x), Hash(id));
            }
            // Stones laid in rows, with earth in the gaps.
            half2 LaidStones(float2 on)
            {
                float2 q = on / float2(0.62, 0.5);
                float row = floor(q.y);
                q.x += 0.5 * fmod(abs(row), 2) + (Hash(float2(row, 3)) - 0.5) * 0.3;
                float2 id = floor(q), e = abs(frac(q) - 0.5) * 2, r = max(e - 0.72, 0) / 0.28;
                return half2(1 - smoothstep(0.45, 1, length(r)), Hash(id));
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.normal), w = i.world, m = normalize(i.ownNormal);
                float far = distance(w, _WorldSpaceCameraPos), near = saturate(1.3 - far / 90);
                half3 c = i.color.rgb * _BaseColor.rgb;
                int kind = (int)(i.more.x + 0.5);
                // Wood 1, reeds 2, cloth 3, stone 4, iron 7, anything else painted.
                half rough = kind == 7 ? 0.36 : kind == 4 ? 0.78 : kind == 3 || kind == 2 ? 0.88 : kind == 1 ? 0.64 : 0.5, metal = kind == 7 ? 0.9 : 0;
                int map = kind == 1 ? REAL_WOOD : kind == 2 ? REAL_STRAW : kind == 3 ? REAL_CLOTH : kind == 4 ? REAL_STONE : kind == 7 ? REAL_METAL : REAL_STONE;
                if (far < 130)
                {
                    float3x3 turned = (float3x3)GetObjectToWorldMatrix();
                    half2 k = RealMap(map, i.own, m, kind == 2 ? 1.6 : 2.1, (kind == 0 ? 0.3 : 0.75) * near, turned / max(length(turned._m00_m10_m20), 1e-4), n);
                    c *= lerp(1, 0.72 + 0.56 * k.y, near * (kind == 0 ? 0.4 : 1));
                    rough = saturate(rough + (k.x - 0.5) * 0.35 * near);
                }
                // Not two walls or roofs are quite the same shade, and all are dirtier near the ground.
                c *= 0.88 + 0.24 * SpaceNoise(w * 0.35 + 7) + (SpaceNoise(w * 2.7) - 0.5) * 0.14 * near;
                if (_SporkLand.w > 0.5 && i.more.y <= 0)
                {
                    float above = w.y - LandHeight(w.xz);
                    if (above > -1.2) c *= lerp(half3(0.62, 0.52, 0.47), 1, smoothstep(-0.05, 0.9, above));
                }
                // What is laid piece by piece: its pieces are seen as long as they are bigger than a dot of the picture.
                if (kind == 8 || kind == 9)
                {
                    float2 d = fwidth(i.on);
                    float fine = saturate(1.35 - max(d.x, d.y) * 5);
                    half2 k = kind == 8 ? RoofTiles(i.on) : LaidStones(i.on);
                    c *= kind == 8 ? lerp(0.86, lerp(0.42, 1, smoothstep(0.08, 0.5, k.x)) * (0.8 + 0.38 * k.y), fine)
                        : lerp(0.86, lerp(0.42, 1, k.x) * (0.76 + 0.44 * k.y), fine);
                    c = lerp(c, c * half3(1.1, 0.98, 0.86), (frac(k.y * 7.3) - 0.3) * fine);
                    // (The height leans the light, as it changes from dot to dot.)
                    float3 dx = ddx(w), dy = ddy(w), r1 = cross(dy, n), r2 = cross(n, dx);
                    float det = dot(dx, r1);
                    float3 g = sign(det) * (ddx(k.x) * r1 + ddy(k.x) * r2) * (kind == 8 ? 0.07 : 0.05) * fine * saturate(1.4 - far / 45);
                    n = normalize(max(abs(det), 1e-7) * n - g);
                    rough = kind == 8 ? 0.56 : 0.74;
                }
                if (kind == 10)
                {
                    float leafy = saturate(1.5 - far / 50);
                    if (leafy > 0) c *= lerp(0.9, LeafShapes(i.own * 5.5, m) * 1.15, leafy);
                    rough = 0.7;
                }
                half3 shines = 0;
                half felt = _Felt > 1.5 ? (i.color.a > 0.7 ? 1 : 0) : _Felt > 0.5 ? FeltAt(w) : 0;
                if (_Felt > 1.5 && i.color.a <= 0.7)
                {
                    // Its bulbs: pale as the moon. (Far away they are dark, or the land would be full of specks; those of its roots and its knot one sees from everywhere.)
                    half seen = _Felt > 2.5 ? 1 : saturate(1.35 - far / 48);
                    c *= seen;
                    // (Brightest in their middle, so that they are round.)
                    half mid = saturate(dot(normalize(i.normal), GetWorldSpaceNormalizeViewDir(w)));
                    c *= 0.4;
                    shines = seen * i.color.rgb * lerp(half3(0.13, 0.13, 0.16), half3(0.82, 0.76, 0.66), mid * mid) * (1 + 0.2 * sin(_Time.y * 1.3 + SpaceNoise(floor(i.own / _FeltSize)) * 30));
                }
                if (felt > 0.004)
                {
                    float3 fn = normalize(i.normal);
                    half3 f = Felt((_Felt > 1.5 ? i.own : w) / _FeltSize, saturate(1.2 - far / 45 / _FeltSize), fn);
                    c = lerp(c, f, felt);
                    n = normalize(lerp(n, fn, felt));
                    rough = lerp(rough, 0.92, felt);
                    metal *= 1 - felt;
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(w));
                Real s = RealSurface(kind == 7 ? saturate(c * 1.25 + 0.06) : c, n, w, i.pos.xy, rough);
                s.metal = metal;
                s.wrap = kind == 3 ? 0.25 : kind == 10 ? 0.35 : 0;
                s.lamps = FireLight(w, n);
                half3 o = RealLight(s, sun, sun.shadowAttenuation * sun.distanceAttenuation * LandClouds(w.xz)) + shines;
                // (Lamps shine as it gets dark; windows go on one after the other, and in some houses they are asleep.)
                float dusk = _SporkSunTo.w, late = i.color.a * 2;
                if (_Rim > 0 && felt > 0.5)
                {
                    half edge = 1 - saturate(dot(normalize(i.normal), GetWorldSpaceNormalizeViewDir(w)));
                    o += _Rim * felt * half3(0.34, 0.2, 0.26) * (0.09 + edge * edge * edge) * (0.65 + 0.35 * i.normal.y);
                }
                half glow = i.color.a > 0.7 || _Felt > 0.5 ? 0 : late < 0.01 ? dusk : late > 0.88 ? 0 : smoothstep(late * 0.8, late * 0.8 + 0.12, dusk);
                o += glow * i.color.rgb * half3(1.35, 0.52, 0.1) * 2.6;
                return half4(RealAir(o, w, i.more.z), 1);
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
            float4 vert(float4 pos : POSITION, float3 nrm : NORMAL, float2 kind : TEXCOORD0) : SV_POSITION
            {
                float4 p = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(WorksPlace(pos.xyz, kind.y)), TransformObjectToWorldNormal(WorksNormal(pos.xyz, nrm)), _LightDirection));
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
            float4 vert(float4 pos : POSITION, float2 kind : TEXCOORD0) : SV_POSITION { return TransformObjectToHClip(WorksPlace(pos.xyz, kind.y)); }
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
            V vert(float4 pos : POSITION, float3 nrm : NORMAL, float2 kind : TEXCOORD0) { V o; o.pos = TransformObjectToHClip(WorksPlace(pos.xyz, kind.y)); o.n = TransformObjectToWorldNormal(WorksNormal(pos.xyz, nrm)); return o; }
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
