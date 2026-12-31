// Small things on the ground round the view, drawn as one mesh (see LandGrass): stones where it is bare, and plants with broad
// leaves in patches in the grass.
//   POSITION = a corner (stones about 1 across, plants 1 high); NORMAL; TEXCOORD0 = its place (0..1) and two random numbers;
//   TEXCOORD1 x = 0 stone, 1 plant, y = how far along the leaf
Shader "Spork/LandBits"
{
    Properties { _Box ("How wide the square is (m)", Float) = 48 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+9" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Land.hlsl"
            #include "FireLight.hlsl"
            #include "Smother.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Box;
            CBUFFER_END
            float4 _SporkView;
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; float4 at : TEXCOORD0; float2 part : TEXCOORD1; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; half3 n : TEXCOORD1; half4 color : TEXCOORD2; half3 lamps : TEXCOORD3; float fog : TEXCOORD4; };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                float2 mid = _SporkView.xy, p = mid + (frac(v.at.xy - mid / _Box + 0.5) - 0.5) * _Box;
                float edge = saturate((1 - length(p - mid) / (_Box * 0.5)) * 5), high = LandHeight(p);
                half4 g = LandColor(p);
                half worn = LandWorn(p), grassy = smoothstep(0.5, 0.95, g.a) * (1 - worn);
                float turn = v.at.w * 40;
                float2x2 r = float2x2(cos(turn), -sin(turn), sin(turn), cos(turn));
                bool plant = v.part.x > 0.5;
                float size, y = high;
                if (plant)
                {
                    size = edge * grassy * smoothstep(0.5, 0.62, SeaNoise(p * 0.13 + 31)) * lerp(0.4, 0.95, v.at.z) * _SporkView.z;
                    for (int i = 0; i < _SporkTreadCount; i++) { float4 s = _SporkTreads[i]; size *= smoothstep(s.z * 0.8, s.z * 1.3, length(p - s.xy) - 0.2); }
                    // (Not in the water.)
                    size *= step(0.6, high) * (1 - LandBurnt(p).x);
                }
                else
                {
                    // Many small ones and a few big ones, lying together.
                    float many = lerp(1.0, 0.1, grassy) * smoothstep(0.25, 0.85, SeaNoise(p * 0.55 + 8)) + 0.05;
                    size = v.at.z < many ? lerp(0.014, 0.05, frac(v.at.z * 57.3)) + 0.11 * pow(frac(v.at.w * 91.7), 9) : 0;
                    size *= edge;
                }
                if (size < 0.008) { o.pos = float4(0, 0, -10, 1); return o; }
                float3 off = v.pos.xyz * size, n = v.n;
                if (!plant) off.xz *= 0.8 + 0.5 * frac(v.at.w * 13);
                off.xz = mul(r, off.xz);
                n.xz = mul(r, n.xz);
                if (plant) off.xz += LandWind(p, v.at.w) * 0.35 * off.y;
                float3 w = float3(p.x, y, p.y) + off;
                // (It lies on the slope.)
                if (!plant) w.y = LandHeight(w.xz) + off.y - size * 0.18;
                o.world = w;
                o.pos = TransformWorldToHClip(w);
                o.n = n;
                half3 c;
                if (plant)
                {
                    // The colour of the grass there, deeper, with lighter middles and tips.
                    c = g.rgb * LandMood(p) * lerp(half3(0.62, 0.8, 0.86), half3(0.95, 0.72, 0.8), v.at.z);
                    c = lerp(c * 0.5, c * 1.5 + 0.03, v.part.y);
                }
                else
                {
                    half grey = dot(g.rgb, half3(0.3, 0.5, 0.2));
                    c = lerp(half3(0.3, 0.26, 0.26), half3(0.52, 0.47, 0.44), frac(v.at.w * 29)) * lerp(1, grey * 2.6, 0.55);
                    c = lerp(c * saturate(0.35 + grey * 3), g.rgb * lerp(0.7, 1.5, frac(v.at.w * 41)), 0.45) * lerp(0.6, 1.1, saturate(v.pos.y * 2));
                }
                c = FeltPlant(c, float3(p.x, 0, p.y), plant ? v.part.y : 0.6);
                o.color = half4(c, plant ? 1 : 0);
                o.lamps = FireLight(w, n);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n), v = GetWorldSpaceNormalizeViewDir(i.world);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half leaf = i.color.a;
                if (leaf > 0.5 && dot(n, v) < 0) n = -n;
                half3 c = i.color.rgb;
                half rough = 0.42;
                if (leaf < 0.5) { half2 k = RealMapWorld(REAL_STONE, i.world, n, 0.5, 0.8, n); c *= 0.6 + 0.8 * k.y; rough = k.x * 0.5 + 0.4; }
                Real s = RealSurface(c, n, i.world, i.pos.xy, rough);
                s.thin = leaf * 0.8;
                s.wrap = leaf * 0.2;
                s.lamps = i.lamps;
                half3 o = RealLight(s, sun, sun.shadowAttenuation * LandClouds(i.world.xz));
                return half4(RealAir(o, i.world, i.fog), 1);

            }
            ENDHLSL
        }
    }
}
