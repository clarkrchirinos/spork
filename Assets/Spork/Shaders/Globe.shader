// A planet one can fly up to: a mesh a little bigger than it, on which each dot of the picture works out where it sees the ball. So its
// edge is round however near it is, and finer ground comes into view as one comes nearer. What it is like is told by its kind and its
// landform (see PlanetPlan.cs and Globe.cs).
Shader "Spork/Globe"
{
    Properties
    {
        // Home's drawing, as in the menu: red = land, blue = how near land is.
        [MainTexture] _BaseMap ("Home's land", 2D) = "black" {}
        _Home ("Is it home", Float) = 0
        _Form ("Landform", Float) = 0
        // 0 plain, 1 crystal, 2 salt, 3 storm, 4 hollow, 5 reef, 6 moss, 7 amber, 8 glow, 9 bloom, 10 marsh, 11 spring, 12 rust, 13 marble
        _Style ("Style", Float) = 0
        _A ("Low ground", Color) = (0.5, 0.4, 0.3, 1)
        _B ("Ground", Color) = (0.7, 0.6, 0.5, 1)
        _C ("High ground", Color) = (1, 1, 1, 1)
        _Sea ("Sea (alpha: how high)", Color) = (0.05, 0.3, 0.6, 0)
        _Air ("Air (alpha: how much)", Color) = (1, 0.5, 0.78, 1)
        _Glow ("Glowing cracks (alpha: how many)", Color) = (1, 0.4, 0.1, 0)
        _Cloud ("Clouds (alpha: how many)", Color) = (1, 1, 1, 0)
        _Caps ("Ice at its ends", Range(0, 1)) = 0
        _Lights ("Lights at night", Range(0, 1)) = 0
        _Big ("Radius", Float) = 1
        _Seed ("Seed", Vector) = (0, 0, 0, 0)
        _Light ("Toward its sun", Vector) = (0, 0, 1, 0)
        _Sunlight ("Its sun's color", Color) = (1, 0.96, 0.9, 1)
        _RingFrom ("Ring: which way is up (w: from, 0 none)", Vector) = (0, 1, 0, 0)
        _RingTo ("Ring: how far", Float) = 0
        _Felt ("How much of it the Smother covers", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Front
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Smother.hlsl"
            #include "Globe.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _A, _B, _C, _Sea, _Air, _Glow, _Cloud, _Sunlight;
                float4 _Seed, _Light, _RingFrom;
                float _Home, _Form, _Style, _Caps, _Lights, _Big, _RingTo, _Felt;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            V vert(float4 pos : POSITION) { V o; o.world = TransformObjectToWorld(pos.xyz); o.pos = TransformWorldToHClip(o.world); return o; }

            // Noise at so many sizes, as long as they are bigger than a dot of the picture (seen: how much of the ball one dot covers). Round 0.5.
            float Fine(float3 p, float seen, int most)
            {
                float s = 0.5, a = 0.5;
                [loop] for (int i = 0; i < most; i++)
                {
                    float k = saturate(1.6 - seen * 2.2);
                    if (k <= 0) break;
                    s += a * k * (SpaceNoise(p) - 0.5);
                    p = p.yzx * 2.03 + 11.7;
                    seen *= 2.03;
                    a *= 0.5;
                }
                return s;
            }
            float3 Spot(float3 id) { return 0.35 + 0.3 * float3(SpaceHash(id), SpaceHash(id + 7), SpaceHash(id + 13)); }
            // Round dents with a raised rim.
            float Dents(float3 p)
            {
                float3 i = floor(p), f = p - i;
                float d = distance(f, Spot(i)), r = 0.12 + 0.19 * SpaceHash(i + 3);
                return smoothstep(r * 1.45, r, d) - 1.7 * smoothstep(r, r * 0.6, d);
            }
            float Land(float3 q) { return SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, q.xy * 0.485 + 0.5, 0).r; }

            // How high the ground is, 0 to 1. deep: how many sizes of detail.
            float Height(float3 q, float seen, int deep)
            {
                float3 p = q + _Seed.xyz;
                if (_Home > 0.5)
                {
                    float edge = Land(q) + (Fine(p * 14, seen * 14, deep) - 0.5) * 0.24;
                    return 0.42 + (edge - 0.5) * 0.35 + step(0.5, edge) * (Fine(p * 7 + 2, seen * 7, deep) - 0.34) * 0.75;
                }
                int form = (int)(_Form + 0.5);
                if (_Style > 2.5 && _Style < 3.5) return Fine(p * float3(1.6, 5, 1.6) + SpaceNoise(p * 2.5) * 1.6, seen * 5, deep) * 0.5 + 0.25;
                float rough = Fine(p * 9, seen * 9, deep);
                float3 warp = float3(SpaceNoise(p * 1.7 + 3), SpaceNoise(p * 1.7 + 19), SpaceNoise(p * 1.7 + 37)) - 0.5;
                float h;
                if (form == 0) h = smoothstep(0.34, 0.66, Fine(p * 1.9 + warp * 1.4, seen * 2, 5)) * 0.62 + (rough - 0.5) * 0.7 + 0.18;
                else if (form == 1)
                {
                    float c = abs(SpaceNoise(p * 2.1 + warp * 2.2) - 0.5) * 2, e = abs(SpaceNoise(p * 5.3 + warp * 3 + 9) - 0.5) * 2;
                    h = 0.72 * smoothstep(0, 0.2, c) * (0.55 + 0.45 * smoothstep(0, 0.22, e)) + (rough - 0.5) * 0.4 + 0.1;
                }
                else if (form == 2) { float f = Fine(p * 2.2 + warp, seen * 2.2, 6) * 9; h = (floor(f) + smoothstep(0.62, 0.95, frac(f))) / 9 + (rough - 0.5) * 0.14; }
                else if (form == 3) h = Fine(p * 2, seen * 2, 5) * 0.6 + 0.16 + Dents(p * 2.3) * 0.17 + Dents(p * 5.1 + 4) * 0.09 + Dents(p * 12.7 + 9) * 0.045 + (rough - 0.5) * 0.24;
                else if (form == 4)
                {
                    // Walls of rock in long bows.
                    float3 c = p * 3.1 + warp, i = floor(c);
                    float d = distance(c - i, Spot(i)), r = 0.2 + 0.1 * SpaceHash(i + 3);
                    h = 0.34 + (rough - 0.5) * 0.55 + smoothstep(0.045, 0.012, abs(d - r)) * step(0.35, SpaceNoise(p * 4 + 21)) * 0.42;
                }
                else if (form == 5)
                {
                    float w = dot(p, normalize(float3(0.3, 1, 0.2))) * 46 + dot(warp, 1) * 17 + SpaceNoise(p * 6) * 5, k = saturate(1.6 - seen * 22);
                    h = 0.42 + 0.2 * (abs(sin(w)) * 2 - 1.27) * k + (Fine(p * 2.4, seen * 2.4, 5) - 0.5) * 0.8;
                }
                else if (form == 6)
                {
                    float3 c = p * 8.5, i = floor(c);
                    float d = distance(c - i, Spot(i));
                    h = 0.3 + (rough - 0.5) * 0.5 + pow(saturate(1 - d / (0.14 + 0.2 * SpaceHash(i + 3))), 1.6) * step(0.45, SpaceHash(i + 31)) * 0.7;
                }
                else if (form == 8)
                {
                    // Steps with many sides, each at its own height.
                    float3 c = p * 13 + warp * 2, i = floor(c);
                    float f = Fine(p * 2.1 + warp, seen * 2.1, 5);
                    h = 0.16 + floor((f + (SpaceHash(i) - 0.5) * 0.24) * 11) / 11 * 0.72 + (rough - 0.5) * 0.12;
                }
                else if (form == 9)
                {
                    // Hills with a hole on top.
                    h = 0.3 + (rough - 0.5) * 0.4;
                    for (int k = 0; k < 2; k++)
                    {
                        float3 c = p * (k == 0 ? 3.1 : 6.7) + k * 5, i = floor(c);
                        float r = 0.24 + 0.14 * SpaceHash(i + 3), d = distance(c - i, Spot(i)) / r;
                        h += (pow(saturate(1 - d), 0.8) * 0.75 - smoothstep(0.24, 0.12, d) * 0.62) * (k == 0 ? 1 : 0.5) * step(0.3, SpaceHash(i + 31));
                    }
                }
                else if (form == 10)
                {
                    // Ridges wound up like shells.
                    float3 c = p * 2.6 + warp * 0.5, i = floor(c), o = c - i - Spot(i);
                    float3 up = normalize(i + Spot(i) - _Seed.xyz * 2.6 + 0.001), x = normalize(cross(up, float3(0.3, 0.9, 0.2))), z = cross(up, x);
                    float r = length(o), a = atan2(dot(o, x), dot(o, z)) / 6.2832;
                    float w = abs(frac(r * 9 + a * (SpaceHash(i + 9) > 0.5 ? 1 : -1)) * 2 - 1);
                    h = 0.36 + (rough - 0.5) * 0.4 + (smoothstep(0.3, 0.8, w) * 0.45 - 0.1) * smoothstep(0.48, 0.36, r) * saturate(1.6 - seen * 24);
                }
                else if (form == 11)
                {
                    // Basins on basins, each with a rim.
                    float3 c = p * 9 + warp, i = floor(c - 0.5);
                    float a = 9, b = 9; float3 own = 0;
                    for (int k = 0; k < 8; k++) { float3 e = i + float3(k & 1, (k >> 1) & 1, k >> 2); float d = distance(c, e + 0.2 + 0.6 * float3(SpaceHash(e), SpaceHash(e + 7), SpaceHash(e + 13))); if (d < a) { b = a; a = d; own = e; } else b = min(b, d); }
                    h = 0.1 + floor(SpaceCloud(own * 0.24, 3) * 9) / 9 * 0.75 + smoothstep(0.16, 0.03, b - a) * 0.13 * saturate(1.6 - seen * 9) + (rough - 0.5) * 0.12;
                }
                else { float f = Fine(p * 2.4 + warp, seen * 2.4, 6); h = 0.16 + smoothstep(0.455, 0.485, f) * 0.34 + smoothstep(0.57, 0.595, f) * 0.26 + (rough - 0.5) * 0.24; }
                if (_Style > 3.5 && _Style < 4.5) { float3 c = p * 2.7 + 5, i = floor(c); float r = 0.1 + 0.22 * SpaceHash(i + 3); h -= 0.9 * smoothstep(r, r * 0.8, distance(c - i, Spot(i))); }
                return h;
            }

            // Flat faces, each with its own shade: which one, and how near its edge.
            float2 Faces(float3 p)
            {
                float3 c = floor(p - 0.5);
                float a = 9, b = 9, own = 0;
                for (int k = 0; k < 8; k++)
                {
                    float3 i = c + float3(k & 1, (k >> 1) & 1, k >> 2);
                    float d = distance(p, i + 0.2 + 0.6 * float3(SpaceHash(i), SpaceHash(i + 7), SpaceHash(i + 13)));
                    if (d < a) { b = a; a = d; own = SpaceHash(i + 51); } else b = min(b, d);
                }
                return float2(own, b - a);
            }
            float Clouds(float3 k, float seen, int deep) { return smoothstep(0.66 - 0.26 * _Cloud.a, 0.84 - 0.2 * _Cloud.a, Fine(k * float3(2.3, 4.2, 2.3) + SpaceNoise(k * 2.2) * 1.3, seen * 4, deep)); }

            half4 frag(V i, out float depth : SV_Depth) : SV_Target
            {
                float3 way, mid;
                GlobeSight(i.world, way, mid);
                float along = dot(mid, way);
                float3 off = way * along - mid;
                float r2 = dot(off, off) / (_Big * _Big);
                clip(1 - r2);
                float far = along - _Big * sqrt(1 - r2);
                clip(far);
                depth = GlobeDepth(way * far);
                float3 n = normalize(way * far - mid), L = normalize(_Light.xyz);
                float nv = saturate(-dot(n, way)), nl = dot(n, L);
                float seen = far * GlobeDot() / _Big / max(nv, 0.12);
                // To the ground itself, which turns.
                float3x3 turn = (float3x3)GetObjectToWorldMatrix();
                float size = length(float3(turn._m00, turn._m10, turn._m20));
                float3 q = mul(n, turn) / size, ql = mul(L, turn) / size, p = q + _Seed.xyz;
                int style = (int)(_Style + 0.5);

                float lean = max(0.004, seen * 2.5);
                float h = Height(q, seen, 8), h2 = Height(normalize(q + ql * lean), seen, 8);
                float bump = clamp((h - h2) * 0.052 / lean, -0.6, 0.75);
                half3 c = lerp(_A.rgb, _B.rgb, smoothstep(0.24, 0.52, h));
                c = lerp(c, _C.rgb, smoothstep(0.62, 0.84, h));
                float grain = Fine(p * 23, seen * 23, 6);
                // (From close by, its stones and dust.)
                c *= 0.72 + 0.56 * grain + 1.1 * (Fine(p * 61, seen * 61, 5) - 0.5) * saturate(1.3 - seen * 300);
                half3 glow = 0;
                float gloss = 0, sheen = 0;
                if (_Home > 0.5)
                {
                    // (The colours of the land are those of the menu's planet.)
                    float v = Fine(p * 5 + 3, seen * 5, 5);
                    c = lerp(_B.rgb * 0.62, _B.rgb * 1.25, smoothstep(0.25, 0.65, v)) * (0.8 + 0.4 * grain);
                    c = lerp(c, _C.rgb, smoothstep(0.475, 0.425, h) * 0.6);
                }
                if (style == 1)
                {
                    float2 f = Faces(p * 7), g = Faces(p * 19 + 3);
                    c *= 0.55 + 0.7 * f.x + 0.35 * (g.x - 0.5);
                    c += _C.rgb * 0.35 * smoothstep(0.05 + seen * 9, 0, f.y);
                    bump = bump * 0.4 + (f.x - 0.5) * 0.7 + (g.x - 0.5) * 0.3;
                    // (Each face catches the sun by itself.)
                    float3 lay = normalize(n + (float3(f.x, g.x, frac(f.x * 7.3)) - 0.5) * 0.5);
                    sheen = pow(saturate(dot(lay, normalize(L - way))), 60) * 2.5;
                }
                else if (style == 2)
                {
                    float2 f = Faces(p * 9 + SpaceNoise(p * 5));
                    float2 g = Faces(p * 41);
                    c = lerp(c * 0.6, c, smoothstep(0, 0.1 + seen * 9, f.y)) * lerp(1, 0.8 + 0.2 * smoothstep(0, 0.12 + seen * 41, g.y), saturate(1.5 - seen * 60));
                }
                else if (style == 3)
                {
                    float wob = (Fine(float3(p.x * 3 + _Time.y * 0.01, p.y * 9, p.z * 3), seen * 9, 7) - 0.5) * 0.17, y = q.y + wob;
                    float b = SpaceNoise(float3(3.1, y * 7 + _Seed.x, 0)) * 0.6 + SpaceNoise(float3(9.7, y * 19, _Seed.y)) * 0.4;
                    c = lerp(_A.rgb, _B.rgb, smoothstep(0.25, 0.7, b));
                    c = lerp(c, _C.rgb, smoothstep(0.6, 0.8, SpaceNoise(float3(1.3, y * 12, 4 + _Seed.z))) * 0.8);
                    float2 st = float2(atan2(q.x, q.z) - 0.6, (q.y + 0.3) * 1.9);
                    float sd = length(st * float2(1, 1.25)) + wob * 0.4;
                    c = lerp(c, lerp(_C.rgb, _B.rgb, 0.5 + 0.5 * sin(sd * 40 - atan2(st.y, st.x) * 2 - _Time.y * 0.2)), smoothstep(0.3, 0.2, sd) * 0.8);
                    c *= 0.82 + 0.36 * Fine(float3(p.x * 6, p.y * 26, p.z * 6) + wob * 9, seen * 26, 6);
                }
                else if (style == 4) c *= smoothstep(-0.2, 0.22, h) * 0.95 + 0.05;
                else if (style == 6) c *= 0.7 + 0.6 * SpaceBillow(p * 13);
                else if (style == 7)
                {
                    // Light goes a little way into it, and it has bubbles.
                    sheen = pow(saturate(dot(reflect(way, n), L)), 26) * 0.7;
                    c *= 1 + 0.5 * saturate(Dents(p * 9)) * saturate(1.5 - seen * 30);
                }
                else if (style == 8)
                {
                    // Woods that shine: brightest where it is night.
                    float wood = smoothstep(0.5, 0.68, Fine(p * 4 + 30, seen * 4, 7)), spots = smoothstep(0.62, 0.78, SpaceNoise(p * 90)) * saturate(1.6 - seen * 90) + 0.35;
                    glow += _Glow.rgb * wood * spots * (0.75 - 0.5 * saturate(nl * 2)) * 0.75 * (0.8 + 0.2 * sin(_Time.y * 0.6 + SpaceNoise(p * 5) * 20));
                }
                else if (style == 9)
                {
                    // Meadows, each of its own color.
                    float2 f = Faces(p * 5 + SpaceNoise(p * 9) * 0.7);
                    half3 petals = f.x < 0.3 ? _C.rgb : f.x < 0.55 ? _B.gbr * half3(1.05, 0.95, 1.2) : f.x < 0.75 ? half3(1, 0.78, 0.34) : _B.rgb;
                    c = lerp(c, petals * (0.75 + 0.5 * grain), 0.75 * smoothstep(0.3, 0.46, h));
                }
                else if (style == 10)
                {
                    float pool = smoothstep(0.6, 0.66, Fine(p * 17, seen * 17, 5));
                    c = lerp(c * (0.7 + 0.5 * SpaceBillow(p * 9)), _Sea.rgb * 1.3, pool * 0.85);
                    gloss = pool * 0.6;
                }
                else if (style == 11)
                {
                    // Rings of color round every hot lake.
                    float k = (h - _Sea.a) * 7 + (grain - 0.5) * 0.35;
                    half3 ring = k < 0.18 ? lerp(half3(0.1, 0.7, 0.72), half3(0.35, 0.72, 0.25), saturate(k * 6)) : k < 0.42 ? lerp(half3(0.35, 0.72, 0.25), half3(1, 0.78, 0.14), saturate((k - 0.18) * 5)) : lerp(half3(1, 0.78, 0.14), half3(0.82, 0.28, 0.08), saturate((k - 0.42) * 3.5));
                    c = lerp(ring * (0.75 + 0.5 * grain), c, smoothstep(0.7, 1.1, k));
                }
                else if (style == 12)
                {
                    // Plates with dark seams, some of them bare metal.
                    float3 g = p * 10 + (SpaceNoise(p * 3) - 0.5) * 0.4, i = floor(g), e = abs(g - i - 0.5);
                    float3 a = abs(q), w = a.x > a.y && a.x > a.z ? e.yzy : a.y > a.z ? e.xzx : e.xyx;
                    float own = SpaceHash(i), seam = smoothstep(0.5 - 0.03 - seen * 10, 0.5, max(w.x, w.y));
                    c *= 0.65 + 0.6 * own;
                    c = lerp(c, half3(0.3, 0.33, 0.34), smoothstep(0.72, 0.8, own * 0.7 + 0.35 * grain) * 0.6);
                    c *= 1 - 0.7 * seam;
                    bump *= 0.7;
                    sheen = step(0.74, own) * pow(saturate(dot(reflect(way, n), L)), 14) * 0.6;
                }
                else if (style == 13)
                {
                    // Veins of color through pale stone.
                    float3 w = p * 1.6 + (float3(Fine(p * 2.2, seen * 2.2, 6), Fine(p * 2.2 + 13, seen * 2.2, 6), Fine(p * 2.2 + 29, seen * 2.2, 6)) - 0.5) * 3.2;
                    float a = abs(SpaceNoise(w) - 0.5), b = abs(SpaceNoise(w * 2.7 + 9) - 0.5);
                    c = lerp(c, _A.rgb, smoothstep(0.1, 0, a) * 0.65);
                    c = lerp(c, _Glow.rgb * 1.2, smoothstep(0.03, 0, a) * 0.85 + smoothstep(0.025, 0, b) * 0.4);
                    sheen = pow(saturate(dot(reflect(way, n), L)), 34) * 0.9;
                }

                if (_Glow.a > 0.01 && style != 8)
                {
                    float k = SpaceCracks(p * 2.6 + (Fine(p * 6, seen * 6, 4) - 0.5) * 0.5), wide = 0.15 * _Glow.a;
                    float hot = smoothstep(wide, 0, k);
                    glow = _Glow.rgb * (hot * hot * (1.6 + 0.4 * sin(_Time.y * 0.7 + p.x * 9)) + smoothstep(wide * 2.6, 0, k) * 0.12);
                }
                // The sea, lighter where it is shallow.
                float level = _Home > 0.5 ? 0.42 : _Sea.a;
                if (level > 0.01)
                {
                    float sea = smoothstep(level + 0.006, level - 0.006, h), depth_ = saturate((level - h) * 5);
                    half3 water = _Home > 0.5 ? lerp(_A.rgb, half3(0.04, 0.4, 0.68), (1 - depth_) * 0.7) : lerp(lerp(_Sea.rgb, 1, 0.18) * 1.5, _Sea.rgb, depth_);
                    if (style == 5) water = lerp(water, lerp(_C.rgb, half3(0.2, 0.95, 0.85), 0.5), smoothstep(0.35, 0, abs(depth_ - 0.35)) * 0.6);
                    water *= 0.92 + 0.16 * Fine(p * 31, seen * 31, 5);
                    c = lerp(c, water, sea);
                    // (A thread of foam along the coast.)
                    c = lerp(c, half3(0.95, 0.98, 1), smoothstep(0.014, 0.002, abs(h - level + 0.008)) * 0.5 * saturate(1.4 - seen * 120));
                    gloss = sea;
                    bump *= 1 - sea * 0.93;
                    glow *= 1 - sea;
                }
                if (_Caps > 0.01)
                {
                    float ice = smoothstep(1.02 - _Caps * 0.5, 1.05 - _Caps * 0.5, abs(q.y) + (Fine(p * 6, seen * 6, 7) - 0.5) * 0.26 + (h - 0.4) * 0.12);
                    c = lerp(c, half3(0.9, 0.96, 1.02), ice);
                    gloss *= 1 - ice;
                    glow *= 1 - ice;
                }
                float over = 0;
                if (_Cloud.a > 0.01)
                {
                    // Clouds drift a little faster than the ground, with their shadows.
                    float s, k; sincos(_Time.y * 0.004, s, k);
                    float3 at = float3(q.x * k - q.z * s, q.y, q.x * s + q.z * k) + _Seed.xyz, to = float3(ql.x * k - ql.z * s, ql.y, ql.x * s + ql.z * k);
                    over = Clouds(at, seen, 8);
                    float shade = Clouds(at + to * 0.035, seen, 5);
                    c *= 1 - 0.42 * shade * (1 - over);
                    c = lerp(c, _Cloud.rgb, over * 0.9);
                    gloss *= 1 - over;
                    glow *= 1 - over * 0.85;
                    bump = lerp(bump, (over - shade) * 0.28, over);
                }
                float free = 1;
                if (_Felt > 0.001)
                {
                    // The Smother: gray felt that creeps over it, with ropes in it, and lamps that one sees best where it is night.
                    float v = (Fine(p * 2.3 + 9, seen * 2.3, 6) - 0.5) * 1.35 + 0.5 + (SpaceNoise(p * 13) - 0.5) * 0.12, on = smoothstep(0, 0.045, v - (1.02 - _Felt * 1.1));
                    float3 bend = float3(SpaceNoise(p * 5), SpaceNoise(p * 5 + 17), SpaceNoise(p * 5 + 31)) - 0.5;
                    float fold = SpaceBillow(p * 6.5 + bend), hair = Fine(p * float3(60, 21, 60) + bend * 6, seen * 60, 4), rope = smoothstep(0.075, 0, SpaceCracks(p * 2.7 + bend * 0.5)) * saturate(1.7 - seen * 12);
                    half3 felt = FeltTone(0.6 * saturate(fold * fold * 1.25)) * (0.4 + 1.1 * hair);
                    felt = lerp(felt, FeltTone(1) * (0.6 + 0.8 * hair), rope * 0.75);
                    c = lerp(c, felt, on);
                    bump = lerp(bump, (fold - 0.5) * 1.1 + rope * 0.3, on);
                    free = 1 - on;
                    gloss *= free; sheen *= free; glow *= free;
                    float3 q3 = p * 26, id = floor(q3);
                    float far3 = distance(q3 - id, Spot(id)), own = SpaceHash(id + 5), spot = smoothstep(0.2, 0.06, far3) * saturate(1.6 - seen * 26) + smoothstep(0.42, 0, far3) * 0.16;
                    glow += half3(1, 0.68, 0.34) * on * step(0.55, own) * spot * (0.65 + 0.35 * sin(_Time.y * 0.9 + own * 50)) * lerp(1.9, 0.5, saturate(nl * 3 + 0.4));
                }
                // (Pale ground keeps its drawing in full sun.)
                c /= 1 + 0.5 * max(c.r, max(c.g, c.b));
                float day = smoothstep(-0.1, 0.62, nl + bump * 0.6 * smoothstep(-0.1, 0.2, nl));
                float airy = saturate(_Air.a);
                half3 sun = lerp(lerp(half3(0.7, 0.66, 0.62), half3(1, 0.42, 0.22), airy), half3(1.12, 1.06, 0.98), smoothstep(0, 0.5, day)) * _Sunlight.rgb;
                float shaded = 1;
                if (_RingFrom.w > 0)
                {
                    // Its ring's shadow lies on it.
                    float up = dot(L, _RingFrom.xyz), t = -dot(n, _RingFrom.xyz) / (abs(up) < 0.02 ? 0.02 : up);
                    float d = length(n + L * t);
                    if (t > 0) shaded = 1 - 0.62 * smoothstep(_RingFrom.w, _RingFrom.w * 1.02, d) * smoothstep(_RingTo, _RingTo * 0.98, d) * (0.6 + 0.4 * SpaceNoise(float3(d * 40, 0, 0)));
                }
                half3 o = c * (sun * day * shaded * (1 + bump * 1.1) * 1.75 + lerp(half3(0.012, 0.012, 0.03), _Air.rgb * 0.02, airy)) + glow;
                float3 hv = normalize(L - way);
                float nh = saturate(dot(n, hv));
                o += gloss * half3(1, 0.9, 0.8) * (pow(nh, 160) * 2.4 + pow(nh, 18) * 0.3) * day;
                o += sheen * lerp(_C.rgb, 1, 0.5) * day;
                // People are at home there: small warm lights where it is night.
                if (_Lights > 0.01)
                {
                    float dark = smoothstep(0.02, -0.16, nl) * step(0.425, h) * (1 - over * 0.8) * _Lights * free;
                    if (dark > 0)
                    {
                        // Towns, thick in the middle and thin at the edge, of lights big and small.
                        float town = smoothstep(0.49, 0.62, Fine(p * 7 + 40, seen * 7, 4));
                        float3 a = q * 150 + 2.5 * float3(SpaceNoise(p * 23), SpaceNoise(p * 23 + 5), SpaceNoise(p * 23 + 9)), id = floor(a);
                        float big = 0.12 + 0.24 * SpaceHash(id + 21) * SpaceHash(id + 27), one = step(1 - town * 0.75, SpaceHash(id + 5));
                        float spot = smoothstep(big, big * 0.3, distance(a - id, Spot(id)));
                        o += half3(1.5, 0.8, 0.3) * dark * (lerp(town * 0.09, spot * one * 3.4, saturate(1.7 - seen * 150)) + town * 0.02);
                    }
                }
                // The air over it: thicker toward the edge, and thickest on the horizon when one is close above the ground.
                float rim = pow(1 - nv, 2.6), lit = smoothstep(-0.25, 0.5, nl);
                half3 haze = lerp(half3(1.1, 0.5, 0.3) * _Air.rgb + 0.05, _Air.rgb, smoothstep(-0.1, 0.35, nl));
                o = lerp(o, haze * lit * 1.5, rim * airy * 0.55);
                o += haze * airy * rim * lit * 0.75;
                return half4(o, 1);
            }
            ENDHLSL
        }
    }
}
