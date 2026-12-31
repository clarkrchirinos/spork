// Sand, rocks and the cave in the fish stage. Sand: the picture (laid twice at different sizes so it doesn't look tiled),
// ripples made by the waves, darker and paler stretches, and bare rock where it gets steep. Rocks: the picture from three
// sides, ledges and cracks, crusts of colour, and weed growing on top. All of it under the rippling sunlight.
Shader "Spork/SeaGround"
{
    Properties
    {
        [MainTexture] _BaseMap ("Picture", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Weed ("Weed on top", Range(0, 1)) = 0
        _WeedColor ("Weed", Color) = (0.32, 0.55, 0.3, 1)
        _WeedColor2 ("Weed, other", Color) = (0.62, 0.32, 0.5, 1)
        _Sand ("Sand (ripples, sparkle)", Range(0, 1)) = 0
        _Blend ("How much the second picture shows", Range(0, 1)) = 0.5
        [HDR] _Ember ("Glow in the cracks", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _WeedColor, _WeedColor2, _Ember;
            half _Weed, _Sand, _Blend;
        CBUFFER_END
        ENDHLSL
        Pass
        {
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
            #include "Sea.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; float3 own : TEXCOORD4; float3 face : TEXCOORD5; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(v.n);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.pos.z);
                // The place on the rock itself, in metres (so the picture stays on a rock that is moved or turned), and a bit
                // different for each rock.
                float4x4 m = GetObjectToWorldMatrix();
                float3 size = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                o.own = v.pos.xyz * size + frac(float3(m._m03, m._m13, m._m23) * 0.137) * 9;
                o.face = v.n / size;
                return o;
            }

            half3 Picture(float3 p, float3 n)
            {
                float3 k = pow(abs(n), 5);
                k /= k.x + k.y + k.z;
                p /= 3;
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.zy).rgb * k.x + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xz).rgb * k.y + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xy).rgb * k.z;
            }

            // How far the rock stands out: ledges, lumps, and pits.
            float Crag(float3 p)
            {
                float a = SeaNoise3(p * 0.9), b = SeaNoise3(p * 2.7 + 5);
                float ledge = abs(frac(p.y * 0.85 + a * 1.3 + p.x * 0.12) - 0.5) * 2;
                return ledge * ledge * 0.42 + b * 0.34 + SeaNoise3(p * 8 + 9) * 0.16;
            }

            // Thin dark cracks: 0..1.
            float Crack(float3 p)
            {
                float a = abs(SeaNoise3(p * 0.75 + 3) - SeaNoise3(p * 0.75 + 41));
                return 1 - smoothstep(0.006, 0.035, a);
            }

            // Bare rock in the walls of the bay.
            half3 Cliff(float3 world, inout float3 n, float near)
            {
                float3 p = world * 0.6;
                float h = Crag(p), up = h - Crag(p + float3(0, 0.05, 0)), side = h - Crag(p + float3(0.05, 0, 0.05));
                float joint = SeaNoise3(world * float3(0.58, 0.11, 0.58) + SeaNoise3(p * 0.29));
                float split = 1 - smoothstep(0.0, 0.08, abs(joint - 0.52));
                h *= lerp(0.42, 1.17, smoothstep(0.24, 0.78, joint)) * (1 - split * 0.32);
                n = normalize(n + float3(side, up, side) * 2.4 * max(near, 0.35));
                return half3(0.285, 0.26, 0.285) * (0.42 + 0.92 * h) * lerp(half3(0.8, 0.84, 0.96), half3(1.25, 1.08, 0.9), SeaNoise(float2(world.y * 0.9 + SeaNoise3(world * 0.25) * 3, 1)));
            }

            half3 Rock(float3 own, float3 face, float3 world, inout float3 n, half3 tint, half weedy, float far, out half glow)
            {
                half3 c = Picture(own, face) * tint;
                float near = saturate(1.5 - far * 0.028), h = Crag(own);
                if (near > 0)
                {
                    const float e = 0.05;
                    float3 slope = float3(Crag(own + float3(e, 0, 0)), Crag(own + float3(0, e, 0)), Crag(own + float3(0, 0, e))) - h;
                    // (The bumps are worked out on the rock itself and turned the way it stands.)
                    float4x4 m = GetObjectToWorldMatrix();
                    float3 size = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                    slope = mul((float3x3)m, slope / (e * size)) * 0.24 * near;
                    n = normalize(n - (slope - n * dot(slope, n)));
                }
                c *= 0.6 + 0.75 * h;
                // Layers of paler and darker stone.
                float layer = SeaNoise(float2(own.y * 2.1 + SeaNoise3(own * 0.6) * 2, 3));
                c *= lerp(half3(0.78, 0.82, 0.94), half3(1.2, 1.1, 0.94), layer);
                // Crusts of colour, as on every rock in the sea.
                float crust = SeaNoise3(own * 1.15 + 17) * 0.7 + SeaNoise3(own * 4.6) * 0.3;
                half lum = dot(c, half3(0.3, 0.6, 0.1));
                c = lerp(c, half3(1.45, 0.72, 0.98) * (lum * 1.1 + 0.05), smoothstep(0.6, 0.67, crust) * 0.6 * weedy);
                c = lerp(c, half3(1.75, 0.92, 0.3) * (lum * 1.1 + 0.04), smoothstep(0.37, 0.31, crust) * 0.5 * weedy);
                float crack = Crack(own);
                c *= 1 - 0.55 * crack * saturate(1.6 - far * 0.03);
                glow = crack;
                if (weedy > 0)
                {
                    float patchy = SeaNoise3(own * 1.3 + 7) * 0.65 + SeaNoise3(own * 5) * 0.35;
                    float grow = smoothstep(0.52, 0.7, n.y * 0.75 + (patchy - 0.5) * 1.15 + 0.12) * weedy;
                    float tuft = SeaNoise3(own * 21) * 0.6 + SeaNoise3(own * 47) * 0.4;
                    half3 weed = lerp(_WeedColor.rgb, _WeedColor2.rgb, smoothstep(0.44, 0.6, SeaCloud(world.xz * 0.055 + 11))) * (0.4 + 0.95 * tuft);
                    weed = lerp(weed, weed * half3(1.5, 1.25, 0.6), smoothstep(0.5, 0.8, SeaNoise3(own * 0.8 + 30)) * 0.6);
                    // (Its edge is thick, so it throws a little shade.)
                    c *= 1 - 0.35 * saturate(grow * (1 - grow) * 4);
                    c = lerp(c, weed, grow * 0.9);
                    n = normalize(n + (float3(tuft, 0, SeaNoise3(own * 21 + 60)) - float3(0.5, 0, 0.5)) * grow * 0.7 * near);
                }
                return c;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.n);
                float far = distance(i.world, _WorldSpaceCameraPos);
                half3 c;
                half shine = 0, glow = 0;
                if (_Sand > 0)
                {
                    float2 q = i.world.xz;
                    half steep = smoothstep(0.84, 0.66, n.y + (SeaNoise(q * 0.5) - 0.5) * 0.16);
                    half3 c1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                    float2 turned = float2(i.uv.x * 0.83 - i.uv.y * 0.56, i.uv.x * 0.56 + i.uv.y * 0.83) * 0.37;
                    half3 c2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, turned).rgb;
                    c = lerp(c1, c2, _Blend * smoothstep(0.3, 0.7, SeaNoise(q * 0.23))) * _BaseColor.rgb;
                    // Pale crests and cooler, darker hollows.
                    float wide = SeaCloud(q * 0.055 + 11);
                    c *= lerp(half3(0.7, 0.77, 0.84), half3(1.1, 1.04, 0.96), smoothstep(0.28, 0.72, wide));
                    // A thin film of green in some places, and dark crumbs of shell where the ripples leave them.
                    float film = smoothstep(0.56, 0.74, SeaCloud(q * 0.11 + 70)) * step(i.world.y, _SporkSea.y - 0.6);
                    c = lerp(c, c * half3(0.62, 0.76, 0.52), film * 0.7);
                    // Ripples: long, low ones, and small sharp ones in between, wherever the water has been busy.
                    float2 w = q + (float2(SeaNoise(q * 0.33), SeaNoise(q * 0.33 + 9)) - 0.5) * 3.4;
                    float broad = dot(w, float2(0.33, 0.94)) * 3.1, busy = smoothstep(0.34, 0.6, SeaCloud(q * 0.09 + 5));
                    float tight = dot(w, float2(-0.16, 0.98)) * 15.5 + SeaNoise(q * 1.1) * 2.4;
                    float near = saturate(1.35 - far * 0.026), close = saturate(1.35 - far * 0.075) * busy;
                    // The current sorts warm, clean crests from cool troughs and banks of coarse shell grit.
                    float bank = smoothstep(0.36, 0.68, SeaCloud(q * 0.39 + 17) + 0.12 * sin(broad));
                    float trough = smoothstep(0.18, 0.96, -sin(broad)) * near;
                    c *= lerp(half3(0.66, 0.78, 0.83), half3(1.08, 1.035, 0.93), bank);
                    c *= lerp(1, half3(0.66, 0.78, 0.89), trough * (1 - bank * 0.5));
                    if (far < 24)
                    {
                        float2 grid = q * 7.6 + float2(SeaNoise(q * 2), SeaNoise(q * 2 + 19)) * 0.52;
                        float2 tile = floor(grid);
                        float2 local = frac(grid) - 0.26 - 0.48 * float2(SeaHash(tile), SeaHash(tile + 5));
                        float seed = SeaHash(tile + 71);
                        float2 axis = float2(cos(seed * 23), sin(seed * 23));
                        float2 chip = float2(dot(local, axis), dot(local, float2(-axis.y, axis.x)) * 1.68);
                        float mask = (1 - smoothstep(0.045, 0.165, length(chip))) * smoothstep(0.52, 0.72, seed + trough * 0.3 - bank * 0.28);
                        mask *= (1 - smoothstep(5, 16, far)) * (1 - steep) * lerp(0.24, 0.76, SeaNoise(q * 1.25));
                        c = lerp(c, lerp(half3(0.12, 0.1, 0.09), half3(0.92, 0.75, 0.59), step(0.85, seed)), mask);
                        n = normalize(n + float3(local.x, 0, local.y) * mask * 4);
                    }
                    float2 along = float2(0.33, 0.94) * (cos(broad) + 0.35 * cos(broad * 2)) * 0.15 * near + float2(-0.16, 0.98) * (cos(tight) + 0.4 * cos(tight * 2 + 0.6)) * 0.24 * close;
                    n = normalize(n - float3(along.x, 0, along.y) * _Sand * (1 - steep));
                    c *= 1 - 0.13 * close * saturate(-sin(tight)) - 0.07 * near * saturate(-sin(broad));
                    float crumbs = SeaNoise(q * 19) * 0.6 + SeaNoise(q * 43) * 0.4;
                    c *= 1 - 0.2 * smoothstep(0.58, 0.92, crumbs + 0.12 * close * saturate(-sin(tight))) * saturate(1.3 - far * 0.09);
                    c *= 0.94 + 0.12 * SeaNoise(q * 95) * saturate(1.2 - far * 0.2) ;
                    // Here and there a grain flashes.
                    float2 grain = frac(q * 70) - 0.5;
                    shine = step(0.994, SeaHash(floor(q * 70))) * smoothstep(0.3, 0.1, length(grain)) * saturate(1 - far * 0.16) * 0.5;
                    // Wet sand along the water's edge is darker.
                    c *= lerp(1, 0.78, smoothstep(0.35, 0.1, abs(i.world.y - _SporkSea.y)) * step(_SporkSea.y, i.world.y + 0.02));
                    if (steep > 0)
                    {
                        // Where it gets steep the sand can't stay: bare rock.
                        float3 rn = normalize(i.n);
                        half3 stone = Cliff(i.world, rn, near);
                        stone = lerp(stone, half3(0.24, 0.36, 0.2), smoothstep(0.45, 0.65, SeaNoise3(i.world * 0.7) * 0.6 + rn.y * 0.35) * 0.7 * step(i.world.y, _SporkSea.y));
                        c = lerp(c, stone, steep);
                        n = normalize(lerp(n, rn, steep));
                    }
                }
                else
                {
                    if (_Weed > 0 || _Ember.a > 0) c = Rock(i.own, normalize(i.face), i.world, n, _BaseColor.rgb, _Weed, far, glow);
                    else
                    {
                        // The turf on the shore: lighter and darker stretches, and bare rock where it is too steep to grow.
                        c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                        c *= 0.82 + 0.36 * SeaCloud(i.world.xz * 0.6 + i.world.y * 0.2);
                        c *= lerp(half3(0.72, 0.66, 0.86), half3(1.3, 1.16, 1.08), smoothstep(0.3, 0.7, SeaCloud(i.world.xz * 0.07 + 23)));
                        half steep = smoothstep(0.8, 0.66, n.y + (SeaNoise3(i.world * 0.35) - 0.5) * 0.22);
                        if (steep > 0) { float3 rn = n; half3 stone = Cliff(i.world, rn, 1) * half3(1.5, 1.3, 1.45); c = lerp(c, stone, steep); n = normalize(lerp(n, rn, steep)); }
                    }
                }
                Light sun = SurfaceSun(i.world);
                sun.color *= SeaDaylight(i.world);
                float nl = dot(n, sun.direction);
                half wrap = saturate((nl + 0.15) / 1.15);
                half shade = lerp(1, sun.shadowAttenuation, saturate(nl * 4 + 0.5));
                half deep = _SporkSea.x > 0 ? SeaDeepness(i.world.y) : 1;
                half rough = 0.8;
                float3 facing = normalize(i.n);
                if (far < 60)
                {
                    // Sand, or the pits and crusts of stone.
                    bool sandy = _Sand > 0 && facing.y > 0.74;
                    half on = saturate(1.3 - far / 46);
                    half2 k = RealMapWorld(sandy ? REAL_SAND : REAL_STONE, i.world, facing, sandy ? 2.2 : 2.6, on * (sandy ? 0.4 : 0.8), n);
                    c *= lerp(1, sandy ? 0.78 + 0.44 * k.y : 0.62 + 0.76 * k.y, on);
                    half damp = 1 - smoothstep(0.02, 0.43, abs(i.world.y - _SporkSea.y));
                    rough = sandy ? lerp(0.55 + 0.34 * k.x, 0.16, damp) : saturate(k.x * 0.8 + 0.2);
                }
                Real s = RealSurface(c, n, i.world, i.pos.xy, rough);
                s.wrap = 0.1;
                sun.color *= deep;
                half3 lit = RealLight(s, sun, shade);
                sun.color /= max(deep, 0.01);

                lit += SeaSun(i.world, n, sun.color) * c * (0.3 + 0.7 * shade) * 1.9;
                lit += shine * shade * sun.color;
                if (_Ember.a > 0)
                {
                    // Still glowing deep in its cracks.
                    float beat = 0.7 + 0.3 * sin(_Time.y * 1.7 + SeaNoise3(i.own * 0.8) * 9);
                    lit = lerp(lit, _Ember.rgb * beat * 1.6, smoothstep(0.35, 0.9, glow));
                    lit += _Ember.rgb * 0.16 * beat * (1 - smoothstep(0.0, 0.22, abs(SeaNoise3(i.own * 0.75 + 3) - SeaNoise3(i.own * 0.75 + 41))));
                }
                return half4(RealAir(lit, i.world, i.fog), 1);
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
    }
}
