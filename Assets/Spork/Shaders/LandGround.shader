// The land: the ground, and the joined trees, rocks and far tufts of grass. Their colour comes from each corner of the mesh.
//   _Smoothness 0: the ground. TEXCOORD0 x = how much grass, y = how much bare rock (the rest is sand).
//   _Smoothness above 0: trees, rocks and tufts. TEXCOORD0 x = moves in the wind, y = leaves.
Shader "Spork/LandGround"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        // 0 = matt (the ground). Above 0 = the joined trees, rocks and grass.
        _Smoothness ("Shine", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Land.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Smoothness;
        CBUFFER_END

        // Trees lean a little in the wind, more the higher up; tufts bend.
        float3 LandPlace(float3 pos, float2 kind)
        {
            float3 w = TransformObjectToWorld(pos);
            if (_Smoothness > 0 && kind.x > 0.01)
            {
                float up = max(0, w.y - LandHeight(w.xz));
                float bend = kind.x > 0.75 ? min(0.35, up * up * 0.7) : min(0.16, up * up * 0.0016);
                w.xz += BranchWind(w.xz, up) * bend;
            }
            return w;
        }
        ENDHLSL

        Pass
        {
            Name "LandGround"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "FireLight.hlsl"
            #include "Space.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 kind : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float fog : TEXCOORD2;
                float2 kind : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = LandPlace(v.positionOS.xyz, v.kind);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color * _BaseColor;
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.kind = v.kind;
                return o;
            }

            float3 LandLean(float3 n, float2 slope) { return normalize(n - float3(slope.x, 0, slope.y)); }

            // How high the sea stands (the lake keeps its own height: there it is only dry sand).
            float WaterLine(float2 p) { return 0; }

            // Clumps and blades of grass, ripples in the sand, layers in the rock; it leans the light a little too.
            half3 Ground(half3 c, float3 w, float2 kind, inout float3 n, out half rough)
            {
                float far = distance(w, _WorldSpaceCameraPos);
                float near = saturate(1.15 - far / 55), mid = saturate(1.2 - far / 150);
                float2 p = w.xz;
                half grass = saturate(kind.x), rock = saturate(kind.y), sand = saturate(1 - grass - rock);
                float broad = SeaCloud(p * 0.055), clump = SeaCloud(p * 0.42 + 9);
                half3 g = c * LandMood(p) * (1 + (broad - 0.5) * 0.55 + (clump - 0.5) * 0.6 * mid);
                g *= lerp(half3(0.95, 0.95, 1.06), half3(1.07, 1.02, 0.93), saturate(broad * 1.6 - 0.3));
                // Broad meadows remain textured even when seen beyond the last individual blade.
                float swath = SeaNoise(p * 0.17 + broad * 3.8);
                float fleck = SeaNoise(p * 1.24 + swath * 3.5);
                g *= lerp(half3(0.68, 0.73, 0.93), half3(1.14, 1.07, 0.96),
                    smoothstep(0.28, 0.75, swath * 0.68 + clump * 0.32));
                g *= 1 + (fleck - 0.5) * 0.44 * saturate(1.3 - far * 0.006);
                if (near > 0 && grass > 0.01)
                {
                    // Short strokes, combed one way here and another way there.
                    float2 bend = p + (float2(SeaNoise(p * 0.9), SeaNoise(p * 0.9 + 31)) - 0.5) * 0.3;
                    float a = SeaNoise(float2(dot(bend, float2(0.8, 0.6)) * 2.4, dot(bend, float2(-0.6, 0.8)) * 15));
                    float b = SeaNoise(float2(dot(bend, float2(0.35, -0.94)) * 2.8, dot(bend, float2(0.94, 0.35)) * 17) + 40);
                    float blade = lerp(a, b, smoothstep(0.35, 0.65, SeaNoise(p * 0.8 + 70)));
                    g *= 1 + (blade - 0.5) * 0.26 * near;
                }
                half3 s = c;
                if (sand > 0.01)
                {
                    float wave = sin(dot(p, float2(0.8, 0.6)) * 5.2 + SeaNoise(p * 0.5) * 7);
                    s *= 1 + (broad - 0.5) * 0.22 + wave * 0.035 * near + (SeaNoise(p * 21) - 0.5) * 0.16 * near;
                    n = normalize(n + float3(0.8, 0, 0.6) * cos(dot(p, float2(0.8, 0.6)) * 5.2 + SeaNoise(p * 0.5) * 7) * 0.07 * near * sand);
                }
                half3 r = c;
                if (rock > 0.01)
                {
                    float layer = SeaNoise(float2(w.y * 1.7 + SeaNoise(p * 0.3) * 1.6, dot(p, float2(0.07, 0.05))));
                    float grain = SpaceNoise(w * 2.3) * 0.6 + SpaceNoise(w * 6.1) * 0.4;
                    r *= 0.72 + layer * 0.42 + (grain - 0.4) * 0.45;
                }
                half3 all = g * grass + s * sand + r * rock;
                half worn = LandWorn(p) * (1 - sand * 0.85);
                rough = 0.92;
                float3 flat_ = n;

                if (worn > 0.01)
                {
                    // Trodden earth: patches, small stones, and grass still coming through at its edge.
                    float patch = SeaCloud(p * 0.8 + 50), crumbs = SeaNoise(p * 17);
                    half3 earth = lerp(half3(0.2, 0.105, 0.06), half3(0.4, 0.245, 0.145), saturate(patch * 1.5 - 0.25));
                    earth *= 1 + (crumbs - 0.5) * 0.34 * near + (SeaNoise(p * 6) - 0.5) * 0.24 * mid;
                    float2 q = p * 3.3, id = floor(q), at = q - id - 0.3 - 0.4 * float2(SeaHash(id), SeaHash(id + 40));
                    float pebble = SeaHash(id + 9) > 0.93 ? smoothstep(1, 0.7, length(at * float2(1, 1.5)) / (0.07 + 0.12 * SeaHash(id + 31))) * mid : 0;
                    earth = lerp(earth, half3(0.27, 0.2, 0.17) * (0.6 + 0.8 * SeaHash(id + 80)), pebble);
                    n = normalize(n + float3(at.x, 0, at.y) * pebble * 3 + (float3(crumbs, 1, SeaNoise(p * 17 + 60)) - float3(0.5, 1, 0.5)) * 0.3 * near * worn);
                    all = lerp(all, lerp(earth, c, 0.08), worn);
                }
                half burnt = LandBurnt(p).x;
                if (burnt > 0.01)
                {
                    // Black, with patches of grey ash.
                    half3 soot = lerp(half3(0.02, 0.016, 0.018), half3(0.17, 0.155, 0.16), 0.7 * smoothstep(0.5, 0.85, SeaNoise(p * 2.7))) * (0.65 + 0.7 * SeaNoise(p * 13));
                    all = lerp(all, soot, burnt * 0.95);
                    worn = max(worn, burnt);
                }
                float close = saturate(1.15 - far / 24);
                if (close > 0)
                {
                    // Grains, crumbs and small hollows. Under the grass it is dark.
                    float very = saturate(1.1 - far / 7), e = 0.018;
                    float here = LandGrain(p, very);
                    float2 slope = float2(LandGrain(p + float2(e, 0), very), LandGrain(p + float2(0, e), very)) - here;
                    half bare = saturate(max(worn, sand * 0.55 + rock));
                    n = LandLean(n, slope * close * lerp(0.6, 2.6, bare));
                    all *= 1 + (here - 0.5) * close * lerp(0.35, 0.85, bare);
                    all *= lerp(1, 0.7, close * grass * (1 - worn));
                }
                // The surface maps: sand, stone, or earth, whichever there is most of.
                if (far < 90)
                {
                    int map = rock > 0.5 ? REAL_STONE : sand > 0.5 && worn < 0.5 ? REAL_SAND : REAL_EARTH;
                    half on = saturate(1.3 - far / 70) * (map == REAL_EARTH ? max(worn, 0.35) : 1);
                    half2 k = RealMapWorld(map, w, flat_, map == REAL_STONE ? 3.4 : map == REAL_SAND ? 2.6 : 2.2, on * (map == REAL_SAND ? 0.55 : 0.85), n);
                    all *= lerp(1, 0.62 + 0.76 * k.y, on);
                    rough = saturate(lerp(rough, map == REAL_SAND ? 0.86 : k.x + 0.2, on));
                }
                // Wet along the water: darker, and it shines.
                half wet = saturate(1 - (w.y - WaterLine(p)) / 0.28) * max(sand, worn) * step(0.5, _SporkLand.w);
                wet *= saturate(1.1 + (clump - 0.5) * 0.62);
                all *= lerp(1, half3(0.42, 0.52, 0.63), wet);
                rough = lerp(rough, 0.16, wet);
                n = normalize(lerp(n, flat_, wet * 0.75));
                return all;

            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS), w = i.positionWS;
                half3 c = i.color.rgb;
                bool scenery = _Smoothness > 0;
                half leaves = scenery ? saturate(i.kind.y) : 0;
                float3 v = GetWorldSpaceNormalizeViewDir(w);
                half rough = leaves > 0.5 ? 0.6 : 0.85;
                float3 facing = n;
                if (!scenery) c = Ground(c, w, i.kind, n, rough);
                else if (leaves > 0.5)
                {
                    // Bunches of leaves: lumps of light and dark, lighter on top.
                    float a = SpaceNoise(w * 1.9), b = SpaceNoise(w * 5.3 + 7);
                    float3 lean = float3(SpaceNoise(w * 4.1 + 13), SpaceNoise(w * 4.1 + 29), SpaceNoise(w * 4.1 + 47)) - 0.42;
                    n = normalize(n + lean * 0.9);
                    c *= (0.47 + a * 0.66 + b * 0.59) * lerp(half3(0.43, 0.48, 0.7),
                        half3(1.18, 1.13, 1.02), saturate(n.y * 0.68 + 0.48));
                    // Under the leaves that stand out from it (see LandLeaves): dark, with the shapes of more leaves.
                    float far = distance(w, _WorldSpaceCameraPos), under = saturate((_SporkLeafReach - far) / 26);
                    c *= lerp(1, LeafShapes(w * 3.6, n), under * smoothstep(60, 25, far));
                }
                else if (i.kind.x < 0.75)
                {
                    float grain = SpaceNoise(w * float3(3.1, i.kind.x > 0.01 ? 0.7 : 3.1, 3.1)) * 0.6 + SpaceNoise(w * float3(9, i.kind.x > 0.01 ? 1.6 : 9, 9)) * 0.4;
                    c *= 0.74 + grain * 0.6;
                    if (i.kind.x > 0.01)
                    {
                        // Bark: long plates with deep grooves between them, mossy toward the ground.
                        float2 round = w.xz * 15 + 31 + SpaceNoise(w * 2.3) * 1.6; float up = w.y * 1.9;
                        float g0 = SpaceNoise(float3(round, up)), g1 = SpaceNoise(float3(round + float2(0.45, 0), up)), g2 = SpaceNoise(float3(round + float2(0, 0.45), up));
                        float groove = smoothstep(0.46, 0.3, g0);
                        c *= (1 - 0.42 * groove) * (0.74 + 0.32 * SpaceNoise(w * float3(27, 7, 22) + 9) + 0.34 * SpaceNoise(w * float3(70, 9, 55) + 4));
                        n = normalize(n - float3(g1 - g0, 0, g2 - g0) * 1.5);
                        float feet = saturate(1 - (w.y - LandHeight(w.xz)) / 0.9);
                        c = lerp(c, LandColor(w.xz).rgb * 0.55, 0.55 * feet * smoothstep(0.35, 0.65, SpaceNoise(w * 3.3)));
                    }
                    if (i.kind.x < 0.01)
                    {
                        // Rocks: worn round at the edges by the light, cracks, darker feet, and a little of the ground's colour on top.
                        float lumps = SpaceCloud(w * 0.9, 3), crack = SpaceCracks(w * 0.55 + 4);
                        n = normalize(n + (float3(SpaceNoise(w * 1.7), SpaceNoise(w * 1.7 + 20), SpaceNoise(w * 1.7 + 40)) - 0.5) * 0.55);
                        c *= (0.78 + lumps * 0.5) * (1 - 0.45 * smoothstep(0.05, 0.012, crack)) * lerp(0.6, 1.08, smoothstep(0, 1.3, w.y - LandHeight(w.xz)));
                        // Close by: grains and pits, layers, and light on the worn edges.
                        float close = saturate(1.2 - distance(w, _WorldSpaceCameraPos) / 30);
                        float3 q = w * 9 + 31; float a = SpaceNoise(q), b = SpaceNoise(w * 27 + 3);
                        n = normalize(n + (float3(SpaceNoise(q + float3(0.4, 0, 0)), SpaceNoise(q + float3(0, 0.4, 0)), SpaceNoise(q + float3(0, 0, 0.4))) - a) * -0.7 * close);
                        c *= (1 + (a - 0.5) * 0.16 * close + (b - 0.5) * 0.3 * close + (SpaceNoise(w * 61) - 0.5) * 0.28 * close * close) * (0.88 + 0.24 * SeaNoise(float2(w.y * 5 + lumps * 3, 4)));
                        c = lerp(c, LandColor(w.xz).rgb * 0.9, 0.45 * smoothstep(0.62, 0.9, n.y + (lumps - 0.5) * 0.5));
                    }
                }
                if (scenery && leaves < 0.5 && i.kind.x < 0.75 && distance(w, _WorldSpaceCameraPos) < 70)
                {
                    // Bark and boulders.
                    half2 k = RealMapWorld(i.kind.x > 0.01 ? REAL_WOOD : REAL_STONE, w, facing, i.kind.x > 0.01 ? 1.3 : 2.1, 0.85, n);
                    c *= 0.66 + 0.68 * k.y;
                    rough = saturate(k.x * 0.7 + 0.36);
                }
                half2 fire = LandBurnt(w.xz);

                // (A fire at its foot blackens a tree.)
                if (scenery) c = lerp(c, half3(0.04, 0.03, 0.028), fire.x * 0.88 * saturate(1.6 - (w.y - LandHeight(w.xz)) / 7));
                Light sun = SurfaceSun(w);
                Real s = RealSurface(c, n, w, i.positionCS.xy, rough);
                s.thin = leaves * 0.55;
                s.wrap = leaves * 0.35;
                s.coat = lerp(1, 0.35, leaves);
                s.lamps = FireLight(w, n);
                half3 o = RealLight(s, sun, sun.shadowAttenuation * sun.distanceAttenuation * LandClouds(w.xz));

                // Embers in the ash.
                if (!scenery && fire.y > 0.01) o += half3(2.3, 0.42, 0.05) * fire.y * smoothstep(0.6, 0.95, SeaNoise(w.xz * 7) * 0.62 + SeaNoise(w.xz * 19) * 0.5) * (0.7 + 0.3 * sin(_Time.y * 3 + SeaNoise(w.xz * 2) * 20));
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
            float4 vert(float4 pos : POSITION, float3 nrm : NORMAL, float2 kind : TEXCOORD0) : SV_POSITION
            {
                float4 p = TransformWorldToHClip(ApplyShadowBias(LandPlace(pos.xyz, kind), TransformObjectToWorldNormal(nrm), _LightDirection));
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
            float4 vert(float4 pos : POSITION, float2 kind : TEXCOORD0) : SV_POSITION { return TransformWorldToHClip(LandPlace(pos.xyz, kind)); }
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
            V vert(float4 pos : POSITION, float3 nrm : NORMAL, float2 kind : TEXCOORD0) { V o; o.pos = TransformWorldToHClip(LandPlace(pos.xyz, kind)); o.n = TransformObjectToWorldNormal(nrm); return o; }
            half4 frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
}
