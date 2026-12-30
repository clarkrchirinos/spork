// A place on a planet: its ground, and the rocks, crystals and growths that stand on it (see Site.cs and Growths.cs). The colors come from each
// corner of the mesh; what the ground is like from near is told by the planet's kind.
//   _Things 0: the ground. TEXCOORD0 x = how much grass, y = how much bare rock, z = how trodden (round the houses of those who live there).
//   _Things 1: what stands on it. TEXCOORD0 x = how far the wind moves it, y = 0 stone, 1 glass, 2 plant, 3 shines, z = its own number, w = how high over its foot.
Shader "Spork/SiteGround"
{
    Properties
    {
        _Things ("Things", Float) = 0
        // 0 sea, 1 desert, 2 ice, 3 ash, 4 moss, 5 crystal, 6 salt, 7 storm, 8 hollow, 9 reef, 10 amber, 11 rock, 12 glow, 13 bloom, 14 marsh, 15 spring, 16 rust, 17 marble
        _Kind ("Kind", Float) = 0
        _A ("Low ground", Color) = (0.5, 0.4, 0.3, 1)
        _B ("Ground", Color) = (0.7, 0.6, 0.5, 1)
        _C ("High ground", Color) = (1, 1, 1, 1)
        [HDR] _Glow ("Glowing cracks (alpha: how many)", Color) = (1, 0.4, 0.1, 0)
        _Water ("Is there water at height 0", Float) = 0
        _Seed ("Seed", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Land.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _A, _B, _C;
            float4 _Glow, _Seed;
            float _Things, _Kind, _Water;
        CBUFFER_END
        // The first green of a waking world (rgb), and how much of the ground it covers (w).
        float4 _SporkGreen;
        // The scanner's ring: where it began (xyz) and how far it has come (w; 0: none).
        float4 _SporkScan;
        // How much farther a better scanner reaches (0 or 1: as at first).
        float _SporkScanFar;
        half3 SiteScan(half3 o, float3 w)
        {
            if (_SporkScan.w < 0.01) return o;
            float d = _SporkScan.w - distance(w, _SporkScan.xyz);
            float edge = smoothstep(-0.4, 0, d) * smoothstep(0.7 + _SporkScan.w * 0.07, 0.1, d), after = step(0, d) * smoothstep(22, 0, d);
            float2 g = abs(frac(w.xz * 0.5) - 0.5);
            float net = smoothstep(0.46, 0.5, max(g.x, g.y));
            float fade = 1 - smoothstep(65, 95, _SporkScan.w / max(1, _SporkScanFar));
            // (It covers the ground a little, so that one sees it on bright ground, too.)
            half much = saturate(edge * 0.85 + after * (0.22 + net * 0.45)) * fade;
            return lerp(o, half3(0.08, 0.62, 0.95), much) + half3(0.25, 0.85, 1) * (edge * 1.1 + after * net * 0.3) * fade;
        }
        float3 SitePlace(float3 pos, float4 kind)
        {
            float3 w = TransformObjectToWorld(pos);
            if (_Things > 0.5 && kind.x > 0.001) w.xz += LandWind(w.xz, kind.z) * min(kind.x, 0.45);
            return w;
        }
        ENDHLSL

        Pass
        {
            Name "SiteGround"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma editor_sync_compilation
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "FireLight.hlsl"
            #include "Smother.hlsl"
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; half4 color : COLOR; float4 kind : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; half4 color : COLOR; float fog : TEXCOORD2; float4 kind : TEXCOORD3; };
            V vert(Attributes v)
            {
                V o;
                o.world = SitePlace(v.pos.xyz, v.kind);
                o.pos = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(v.n);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.pos.z);
                o.kind = v.kind;
                return o;
            }

            // Cells of the ground: which one (x), how near its edge (y), and where its middle is (zw).
            float4 Cells(float2 p)
            {
                float2 i = floor(p), f = p - i, to = 0;
                float a = 9, b = 9, own = 0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 c = float2(x, y), h = c + 0.15 + 0.7 * float2(SeaHash(i + c), SeaHash(i + c + 47)) - f;
                        float d = length(h);
                        if (d < a) { b = a; a = d; own = SeaHash(i + c + 91); to = h; } else b = min(b, d);
                    }
                return float4(own, b - a, to);
            }

            half3 Ground(half3 c, float3 w, float2 is, inout float3 n, out half rough, out half3 glow)
            {
                float far = distance(w, _WorldSpaceCameraPos), near = saturate(1.15 - far / 55), mid = saturate(1.2 - far / 150);
                float2 p = w.xz + _Seed.xz;
                half grass = saturate(is.x), rock = saturate(is.y);
                int kind = (int)(_Kind + 0.5);
                float3 flat_ = n;
                float broad = SeaCloud(p * 0.05), clump = SeaCloud(p * 0.37 + 9);
                glow = 0;
                rough = 0.9;
                c *= 1 + (broad - 0.5) * 0.45 + (clump - 0.5) * 0.35 * mid;
                // Bare rock everywhere: layers and grain.
                half3 r = c;
                if (rock > 0.01)
                {
                    float layer = SeaNoise(float2(w.y * 1.5 + SeaNoise(p * 0.3) * 1.6, dot(p, float2(0.06, 0.05)))), fine = SeaNoise(float2(w.y * 5.1 + SeaNoise(p * 0.7), dot(p, float2(0.1, 0.07)) + 9));
                    r *= 0.62 + layer * 0.5 + fine * 0.22 + (SpaceNoise(w * 2.3) - 0.5) * 0.3;
                }
                int map = REAL_EARTH;
                half on = 0.8;
                if (kind == 0 || kind == 1 || kind == 9)
                {
                    // Sand, in ripples.
                    float turn = SeaNoise(p * 0.02) * 2, wide = kind == 1 ? 3.4 : 5.2;
                    float2 way = float2(cos(turn), sin(turn));
                    float at = dot(p, way) * wide + SeaNoise(p * 0.5) * 7;
                    c *= 1 + sin(at) * 0.045 * near + (SeaNoise(p * 21) - 0.5) * 0.16 * near;
                    n = normalize(n + float3(way.x, 0, way.y) * cos(at) * (kind == 1 ? 0.13 : 0.06) * near * (1 - grass));
                    map = REAL_SAND;
                    on = 0.55;
                    if (kind == 9)
                    {
                        // Old coral: small cups, each with a darker mouth.
                        float4 q = Cells(p * 1.9);
                        half cup = (1 - grass) * mid;
                        c *= lerp(1, 0.72 + 0.4 * smoothstep(0.1, 0.3, length(q.zw)) + 0.18 * (q.x - 0.5), cup);
                        c = lerp(c, _C.rgb, 0.35 * step(0.72, q.x) * cup);
                        n = normalize(n - float3(q.z, 0, q.w) * 0.5 * cup * smoothstep(0.02, 0.2, q.y));
                    }
                }
                else if (kind == 2)
                {
                    // Ice under a thin skin of snow, with deep blue cracks.
                    float bare = smoothstep(0.42, 0.6, SeaCloud(p * 0.09 + 4));
                    float k = SpaceCracks(float3(p * 0.11, 3) + SeaNoise(p * 0.4) * 0.15), k2 = SpaceCracks(float3(p * 0.45, 9));
                    c = lerp(c * 1.12, lerp(_A.rgb, _B.rgb, 0.45) * (0.8 + 0.4 * clump), bare * 0.75 * (1 - rock));
                    c = lerp(c, _A.rgb * 0.6, smoothstep(0.07, 0.01, k) * 0.8);
                    c += half3(0.3, 0.4, 0.45) * smoothstep(0.05, 0.0, k2) * bare * 0.4 * mid;
                    glow = _Glow.rgb * smoothstep(0.05, 0, k) * _Glow.a * 0.5;
                    rough = lerp(0.62, 0.12, bare * (1 - rock));
                    on = 0.75 * (1 - bare * 0.8);
                    // (Snow glitters.)
                    glow += pow(SeaHash(floor(p * 60)), 90) * 1.6 * near * (1 - bare);
                    map = REAL_SAND;
                }
                else if (kind == 3)
                {
                    float4 q = Cells(p * 0.55 + SeaNoise(p * 0.8) * 0.5);
                    c *= 0.62 + 0.5 * q.x;
                    n = normalize(n + float3(q.z, 0, q.w) * 0.35 * mid);
                    // Fire in the cracks, wider in some places than in others.
                    float wide = smoothstep(0.42, 0.72, SeaCloud(p * 0.028 + 7)) * _Glow.a;
                    float hot = smoothstep(0.16 * wide + 0.004, 0, q.y) * step(0.02, wide);
                    glow = _Glow.rgb * hot * (1.5 + 0.7 * sin(_Time.y * 0.8 + broad * 30)) * saturate(wide * 2) + _Glow.rgb * smoothstep(0.55, 0, q.y) * wide * 0.09;
                    map = REAL_STONE;
                }
                else if (kind == 5)
                {
                    // Flat faces, each catching the light by itself.
                    float4 q = Cells(p * 0.42), s = Cells(p * 1.5 + 9);
                    c *= 0.6 + 0.6 * q.x + 0.35 * (s.x - 0.5) * mid;
                    n = normalize(n + (float3(q.x, 0.5, frac(q.x * 7.3)) - 0.5) * 0.75 + (float3(s.x, 0.5, frac(s.x * 5.7)) - 0.5) * 0.55 * mid);
                    c += _C.rgb * smoothstep(0.05, 0, q.y) * 0.4;
                    rough = 0.16 + 0.35 * s.x;
                    on = 0.12;
                    map = REAL_STONE;
                }
                else if (kind == 6)
                {
                    // Plates of salt with raised edges.
                    float4 q = Cells(p * 0.36 + (SeaNoise(p * 0.7) - 0.5) * 0.4), s = Cells(p * 2.2);
                    float edge = smoothstep(0.09, 0.02, q.y);
                    c *= 0.9 + 0.18 * q.x;
                    c = lerp(c, _A.rgb, smoothstep(0.24, 0.1, q.y) * 0.5 * (1 - edge));
                    c = lerp(c, 1.05, edge * 0.75);
                    c *= 1 - 0.14 * smoothstep(0.06, 0, s.y) * near;
                    n = normalize(n + float3(q.z, 0, q.w) * smoothstep(0.2, 0.05, q.y) * 0.45 * mid);
                    rough = 0.55;
                    on = 0.45;
                    map = REAL_SAND;
                }
                else if (kind == 8 || kind == 11)
                {
                    // Dust with many small dents, and stones lying in it.
                    float4 q = Cells(p * 0.8), s = Cells(p * 3.1 + 5);
                    float dent = smoothstep(0.32, 0.1, length(q.zw)) * step(0.45, q.x) * mid, small = smoothstep(0.3, 0.1, length(s.zw)) * step(0.5, s.x) * near;
                    c *= 1 - 0.2 * dent - 0.13 * small;
                    n = normalize(n - float3(q.z, 0, q.w) * dent * 2.2 - float3(s.z, 0, s.w) * small * 1.6);
                    if (kind == 8) c = lerp(c, _A.rgb * 0.5, 0.5 * smoothstep(0.55, 0.8, SeaCloud(p * 0.11 + 30)));
                }
                else if (kind == 10)
                {
                    // Hard, clear resin: one sees a little way into it, and there are bubbles.
                    float3 v = GetWorldSpaceNormalizeViewDir(w);
                    float2 in_ = p - v.xz / max(v.y, 0.3) * 0.5;
                    float4 q = Cells(in_ * 1.4), d = Cells(p * 0.22);
                    c *= 0.75 + 0.5 * SeaCloud(in_ * 0.4 + 3);
                    c += _C.rgb * (smoothstep(0.03, 0.0, abs(length(q.zw) - 0.16 * q.x)) * 0.5 + smoothstep(0.05, 0, q.y) * 0.12) * mid;
                    glow = _Glow.rgb * _Glow.a * 0.22 * smoothstep(0.5, 0.8, SeaCloud(in_ * 0.13 + 8));
                    n = normalize(n + (float3(clump, 0.5, broad) - 0.5) * 0.2 + float3(d.z, 0, d.w) * 0.12);
                    rough = 0.14;
                    on = 0.1;
                }
                else if (kind == 4) { c *= 0.72 + 0.6 * SpaceBillow(float3(p.x, 0, p.y) * 0.8); n = normalize(n + (float3(clump, 0.5, SeaCloud(p * 0.37 + 60)) - 0.5) * 0.5 * mid); }
                else if (kind == 12)
                {
                    // Threads that shine run through the dark ground, with knots where they meet; a slow pulse goes along them.
                    float4 q = Cells(p * 0.3 + SeaNoise(p * 0.5) * 0.6), s = Cells(p * 1.7);
                    float where = smoothstep(0.35, 0.7, SeaCloud(p * 0.035 + 7));
                    float thread = smoothstep(0.05, 0.0, q.y) * 0.7, dots = smoothstep(0.14 * s.x + 0.02, 0, length(s.zw)) * step(0.62, s.x) * mid;
                    glow = _Glow.rgb * (thread + dots * 1.5) * (0.55 + 0.45 * sin(_Time.y * 0.9 + broad * 26 + q.x * 6)) * where * 0.95;
                    c *= 0.75 + 0.5 * SpaceBillow(float3(p.x, 0, p.y) * 0.7);
                    n = normalize(n + (float3(clump, 0.5, SeaCloud(p * 0.37 + 60)) - 0.5) * 0.4 * mid);
                }
                else if (kind == 13)
                {
                    // Fallen petals.
                    float4 q = Cells(p * 5.5), s = Cells(p * 11 + 7);
                    float leaf = smoothstep(0.34, 0.2, length(q.zw * float2(1, 1.8))) * step(0.3, q.x) * near, small = smoothstep(0.3, 0.16, length(s.zw)) * step(0.55, s.x) * near;
                    c *= 0.86 + 0.2 * clump;
                    c = lerp(c, lerp(_C.rgb, _B.rgb, frac(q.x * 5)) * 1.1, leaf * 0.65);
                    c = lerp(c, half3(1, 0.88, 0.5), small * 0.4);
                    on = 0.3;
                }
                else if (kind == 14)
                {
                    // Mud, wet and shining in its hollows.
                    float hollow = smoothstep(0.56, 0.4, SeaCloud(p * 0.16 + 3)) * (1 - rock);
                    c *= lerp(1, 0.6, hollow);
                    // (Small green leaves float in them.)
                    float4 q = Cells(p * 1.9);
                    float leaf = smoothstep(0.36, 0.3, length(q.zw)) * step(0.45, q.x) * hollow * mid;
                    c = lerp(c, lerp(_B.rgb, half3(0.2, 0.42, 0.1), 0.5) * (0.7 + 0.6 * frac(q.x * 7)), leaf * 0.85);
                    rough = lerp(0.9, 0.42, hollow * (1 - leaf));
                    n = normalize(lerp(n + (float3(clump, 0.5, SeaCloud(p * 0.37 + 60)) - 0.5) * 0.3 * mid, flat_, hollow * 0.8));
                    on = 0.7 * (1 - hollow * 0.8);
                    map = REAL_SAND;
                }
                else if (kind == 15)
                {
                    // Scales that the hot water left, small rims one behind the other.
                    float at = w.y * 5.5 + SeaCloud(p * 0.7) * 3.4, rim = abs(frac(at) * 2 - 1);
                    c *= 0.84 + 0.26 * smoothstep(0.2, 0.9, rim) * mid + 0.1 * (1 - mid);
                    c = lerp(c, 1, smoothstep(0.86, 1, rim) * 0.22 * mid);
                    rough = 0.4;
                    on = 0.3;
                    map = REAL_SAND;
                }
                else if (kind == 16)
                {
                    // Old plates, riveted; the rust eats them from the edges.
                    float2 g = p * float2(0.22, 0.36) + (SeaNoise(p * 0.06) - 0.5) * 0.6;
                    g.x += floor(g.y) * 0.5;
                    float2 i = floor(g), e = (0.5 - abs(g - i - 0.5)) / float2(0.22, 0.36);
                    float own = SeaHash(i), edge = min(e.x, e.y), flake = SeaCloud(p * 1.1 + own * 9);
                    float bare = smoothstep(0.5, 0.62, flake + (own - 0.5) * 0.7 + saturate(edge * 0.5) * 0.12) * (1 - rock);
                    c *= 0.72 + 0.5 * own;
                    c = lerp(c, half3(0.12, 0.17, 0.18) * (0.7 + 0.5 * clump), bare * 0.75);
                    c = lerp(c, half3(0.1, 0.3, 0.26), smoothstep(0.62, 0.78, SeaCloud(p * 0.21 + 50)) * 0.45);
                    c *= 1 - 0.75 * smoothstep(0.07, 0.02, edge) * (0.4 + 0.6 * mid);
                    float rivet = smoothstep(0.2, 0.12, length(float2(edge - 0.32, (frac((e.x < e.y ? w.z : w.x) * 1.1) - 0.5) / 1.1))) * near;
                    c *= 1 + rivet * 0.35;
                    n = normalize(n + float3(flake - 0.5, 0, clump - 0.5) * 0.35 * mid);
                    rough = lerp(0.85, 0.3, bare);
                    map = REAL_STONE;
                    on = 0.6 * (1 - bare * 0.6);
                }
                else if (kind == 17)
                {
                    // Polished stone with veins.
                    float2 v = p * 0.05 + (float2(SeaCloud(p * 0.045), SeaCloud(p * 0.045 + 31)) - 0.5) * 3.4;
                    float a = abs(SeaNoise(v * 2) - 0.5), b = abs(SeaNoise(v * 5.3 + 9) - 0.5), fine = abs(SeaNoise(v * 13 + 3) - 0.5);
                    half3 vein = _Glow.rgb;
                    c = lerp(c, _A.rgb, smoothstep(0.16, 0, a) * 0.6);
                    c = lerp(c, vein, smoothstep(0.045, 0, a) * 0.85 + smoothstep(0.03, 0, b) * 0.45 + smoothstep(0.03, 0, fine) * 0.25 * mid);
                    // (Threads of gold in some of them.)
                    c = lerp(c, half3(1, 0.74, 0.3), smoothstep(0.008, 0.002, a) * mid);
                    r = lerp(r, c, 0.6);
                    rough = 0.16 + 0.2 * clump;
                    on = 0.08;
                    map = REAL_STONE;
                }
                c = lerp(c, r, rock);
                glow *= 1 - rock * 0.8;
                rough = lerp(rough, kind == 2 || kind == 5 || kind == 10 || kind == 17 ? 0.35 : 0.85, rock);
                if (rock > 0.5) { map = REAL_STONE; on = max(on, kind == 17 ? 0.2 : 0.7); }
                float close = saturate(1.15 - far / 24);
                if (close > 0)
                {
                    // Grains and crumbs.
                    float very = saturate(1.1 - far / 7), e = 0.018, soft = kind == 5 || kind == 10 || kind == 17 ? 0.15 : 1;
                    float here = LandGrain(p, very);
                    float2 slope = float2(LandGrain(p + float2(e, 0), very), LandGrain(p + float2(0, e), very)) - here;
                    n = normalize(n - float3(slope.x, 0, slope.y) * close * 1.9 * soft);
                    c *= 1 + (here - 0.5) * close * 0.75 * soft;
                    c *= lerp(1, 0.72, close * grass);
                }
                if (far < 90 && on > 0.02)
                {
                    half much = saturate(1.3 - far / 70) * on;
                    half2 k = RealMapWorld(map, w, flat_, map == REAL_STONE ? 3.4 : 2.4, much, n);
                    c *= lerp(1, 0.62 + 0.76 * k.y, much);
                    rough = saturate(lerp(rough, k.x + 0.2, much * 0.6));
                }
                half wet = saturate(1 - w.y / 0.28) * _Water;
                c *= lerp(1, 0.55, wet);
                rough = lerp(rough, 0.16, wet);
                n = normalize(lerp(n, flat_, wet * 0.75));
                return c;
            }

            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n), w = i.world;
                half3 c = i.color.rgb, glow = 0;
                half rough = 0.85, thin = 0, wrap = 0;
                float far = distance(w, _WorldSpaceCameraPos), mid = saturate(1.3 - far / 90);
                if (_Things < 0.5)
                {
                    c = Ground(c, w, i.kind.xy, n, rough, glow);
                    if (_SporkGreen.w > 0.01)
                    {
                        // It comes up in patches that grow into one another.
                        float2 q = w.xz + _Seed.zx;
                        float bed = SeaCloud(q * 0.045) * 0.62 + SeaCloud(q * 0.33 + 7) * 0.38, up = smoothstep(0.0, 0.16, _SporkGreen.w * 1.15 - 0.12 - bed) * (1 - saturate(i.kind.y) * 0.8);
                        c = lerp(c, _SporkGreen.rgb * (0.7 + 0.6 * SeaNoise(q * 3.1)), up * 0.85);
                        rough = lerp(rough, 0.9, up);
                        glow *= 1 - up;
                    }
                    // (No fire where people walk, and all of it a little duller.)
                    glow *= 1 - i.kind.z * 0.93;
                    c = lerp(c, i.color.rgb * (0.86 + 0.28 * SeaNoise(w.xz * 1.7)), i.kind.z * 0.6);
                    rough = lerp(rough, 0.9, i.kind.z);
                }
                else
                {
                    float3 facing = n, v = GetWorldSpaceNormalizeViewDir(w);
                    // (Leaves are seen from both sides.)
                    if (i.kind.y > 1.5 && dot(n, v) < 0) n = -n;
                    float high = i.kind.w;
                    if (i.kind.y > 2.5) { glow = c * (1.1 + 0.35 * sin(_Time.y * 1.3 + i.kind.z * 40)); c *= 0.3; rough = 0.4; }
                    else if (i.kind.y > 1.5)
                    {
                        float a = SpaceNoise(w * 3.1), b = SpaceNoise(w * 9.7 + 5);
                        c *= 0.68 + 0.34 * a + 0.3 * b * mid;
                        n = normalize(n + (float3(b, SpaceNoise(w * 9.7 + 25), a) - 0.5) * 0.4 * mid);
                        rough = 0.5;
                        thin = wrap = 0.45;
                    }
                    else if (i.kind.y > 0.5)
                    {
                        // Light goes into it: brighter where one looks along its edge, with flaws inside.
                        float rim = pow(1 - saturate(dot(n, v)), 2.5);
                        float flaw = SpaceNoise((w - v * 0.35) * 2.2 + i.kind.z * 9), web = SpaceCracks((w - v * 0.2) * 1.4 + i.kind.z * 5);
                        c *= 0.66 + 0.6 * flaw;
                        c = lerp(c, 1, smoothstep(0.045, 0, web) * 0.22 * mid);
                        glow = c * (0.1 + 0.4 * rim) * max(_SporkSkyMid.rgb, 0.25);
                        rough = 0.14;
                    }
                    else
                    {
                        float lumps = SpaceCloud(w * 0.9, 3), crack = SpaceCracks(w * 0.55 + 4);
                        n = normalize(n + (float3(SpaceNoise(w * 1.7), SpaceNoise(w * 1.7 + 20), SpaceNoise(w * 1.7 + 40)) - 0.5) * 0.5);
                        c *= (0.74 + lumps * 0.55) * (1 - 0.42 * smoothstep(0.05, 0.012, crack)) * (0.84 + 0.3 * SeaNoise(float2(w.y * 1.9 + lumps * 3, 4)));
                        // The ground's dust lies on top of it.
                        c = lerp(c, _B.rgb * 0.9, 0.4 * smoothstep(0.62, 0.92, n.y + (lumps - 0.5) * 0.5));
                    }
                    c *= lerp(0.62, 1, smoothstep(0, min(1.2, 0.3 + high), high));
                    if (i.kind.y < 0.5 && far < 70)
                    {
                        half2 k = RealMapWorld(REAL_STONE, w, facing, 2.3, 0.85, n);
                        c *= 0.66 + 0.68 * k.y;
                        rough = saturate(k.x * 0.7 + 0.36);
                    }
                }
                float felt = FeltAt(w);
                if (felt > 0.004)
                {
                    // The Smother lies over all of it.
                    float3 fn = normalize(i.n);
                    if (dot(fn, GetWorldSpaceNormalizeViewDir(w)) < 0) fn = -fn;
                    half3 lamp, f = Felt(w, saturate(1.2 - far / 45), fn, lamp);
                    // (Darker right at its edge, where it is thick.)
                    f *= lerp(0.55, 1, smoothstep(0.5, 1, felt));
                    c = lerp(c, f, felt);
                    n = normalize(lerp(n, fn, felt));
                    glow = lerp(glow, lamp * _SporkFelt.w, felt);
                    rough = lerp(rough, 0.92, felt);
                    thin *= 1 - felt;
                    wrap = lerp(wrap, 0.3, felt);
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(w));
                Real s = RealSurface(c, n, w, i.pos.xy, rough);
                s.thin = thin;
                s.wrap = wrap;
                s.lamps = FireLight(w, n);
                half3 o = RealLight(s, sun, sun.shadowAttenuation * sun.distanceAttenuation) + glow;
                o = SiteScan(o, w);
                return half4(RealAir(o, w, i.fog), 1);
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
            float4 vert(float4 pos : POSITION, float3 nrm : NORMAL, float4 kind : TEXCOORD0) : SV_POSITION
            {
                float4 p = TransformWorldToHClip(ApplyShadowBias(SitePlace(pos.xyz, kind), TransformObjectToWorldNormal(nrm), _LightDirection));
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
            float4 vert(float4 pos : POSITION, float4 kind : TEXCOORD0) : SV_POSITION { return TransformWorldToHClip(SitePlace(pos.xyz, kind)); }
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
            V vert(float4 pos : POSITION, float3 nrm : NORMAL, float4 kind : TEXCOORD0) { V o; o.pos = TransformWorldToHClip(SitePlace(pos.xyz, kind)); o.n = TransformObjectToWorldNormal(nrm); return o; }
            half4 frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
}
