// Thick grass round the view, drawn as one mesh. Every blade has its own place in a square that comes round again as the
// view moves (like SeaDust), and stands on the island by itself: its height and colour come from the island's pictures.
//   POSITION x = left or right (-1..1), y = how far up the blade (0..1); TEXCOORD0 = its place (0..1) and two random numbers
Shader "Spork/LandGrass"
{
    Properties
    {
        _Box ("How wide the square is (m)", Float) = 60
        _Tall ("Shortest and tallest (m)", Vector) = (0.16, 0.46, 0, 0)
        _Near ("A second, lower and thicker layer round your feet", Float) = 0
        _Wide ("Half a blade's width (m)", Float) = 0.017
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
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
            #include "Smother.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tall;
                float _Box, _Wide, _Near;
            CBUFFER_END
            float4 _SporkFeet;  // the middle of the layer round your feet
            float4 _SporkView;  // the middle of the square (x, z), and how high the grass is now (0..1)

            struct Attributes { float4 pos : POSITION; float4 at : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; half3 color : TEXCOORD1; half up : TEXCOORD2; float fog : TEXCOORD3; half3 lamps : TEXCOORD4; half3 n : TEXCOORD5; half felt : TEXCOORD6; };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                float2 mid = _Near > 0.5 ? _SporkFeet.xy : _SporkView.xy;
                float2 p = mid + (frac(v.at.xy - mid / _Box + 0.5) - 0.5) * _Box;
                half4 g = LandColor(p);
                float t = v.pos.y;
                float edge = saturate((1 - length(p - mid) / (_Box * 0.5)) * 3.5);
                // Longer in some places and shorter in others.
                float tuft = SeaNoise(p * 0.72 + 7);
                float patch = 0.60 + 0.64 * smoothstep(0.18, 0.8, SeaNoise(p * 0.16 + 4)) + 0.22 * tuft;
                float tall = lerp(_Tall.x, _Tall.y, v.at.z * v.at.z) * patch * edge * smoothstep(0.45, 0.95, g.a) * _SporkView.z;
                if (_SporkWornOn > 0.5) tall *= 1 - LandWorn(p);
                tall *= 1 - LandBurnt(p).x;
                float2 press = 0;
                float crush = 0;
                for (int i = 0; i < _SporkTreadCount; i++)
                {
                    float4 s = _SporkTreads[i];
                    float2 d = p - s.xy;
                    float r = length(d);
                    if (s.w > 0.5) tall *= smoothstep(s.z * 0.75, s.z * 1.15, r + (v.at.w - 0.5) * s.z * 0.3);
                    else
                    {
                        float k = saturate(1.25 - r / s.z);
                        press += d / max(r, 0.05) * k;
                        crush = max(crush, k);
                    }
                }
                if (tall < 0.03) { o.pos = float4(0, 0, -10, 1); return o; }
                float turn = v.at.w * 6.283 + tuft * 2.35;
                float3 world = float3(p.x, LandHeight(p) - 0.04, p.y);
                float far = distance(world, _WorldSpaceCameraPos);
                // Far blades are drawn wider, or they would flicker.
                float2 side = float2(cos(turn), sin(turn)) * _Wide * (0.73 + v.at.z * 0.52 + tuft * 0.25) * max(1, far / 11);
                float2 bend = LandWind(p, v.at.w) * 0.8 + normalize(float2(-side.y, side.x)) * (0.08 + 0.49 * v.at.z) + press * 1.5;
                world.xz += side * v.pos.x * (1 - t * 0.8) + bend * tall * t * t;
                world.y += tall * t * (1 - 0.65 * crush) * (1 - 0.18 * saturate(dot(bend, bend)));
                o.world = world;
                // (A blade is a little hollow, and mostly looks up, or a meadow would sparkle.)
                float2 out_ = normalize(float2(-side.y, side.x));
                o.n = normalize(float3(out_.x * 0.2 + cos(turn) * v.pos.x * 0.16, 1, out_.y * 0.2 + sin(turn) * v.pos.x * 0.16));
                o.pos = TransformWorldToHClip(world);
                o.up = t;
                o.lamps = FireLight(world, float3(0, 1, 0));
                o.color = g.rgb * LandMood(p) * lerp(0.6, 1.42, t) * (0.86 + 0.3 * v.at.w);
                o.color = lerp(o.color, o.color * half3(1.4, 1.16, 0.86) + 0.03, t * t);
                // Darker between the blades, and here and there a dry or a young one.
                o.color *= lerp(0.68, 1.18, t) * lerp(half3(0.88, 0.96, 1.08), half3(1.22, 1.08, 0.82), frac(v.at.w * 17.3) * frac(v.at.w * 5.1));
                o.color *= lerp(half3(0.64, 0.76, 0.95), half3(1.18, 1.09, 0.91), smoothstep(0.48, 1.19, patch));
                o.felt = FeltAt(float3(p.x, 0, p.y));
                o.color = FeltPlant(o.color, float3(p.x, 0, p.y), t);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                Light sun = SurfaceSun(i.world);
                Real s = RealSurface(i.color, normalize(i.n), i.world, i.pos.xy, 0.55);
                s.thin = i.up * 1.1;
                s.wrap = 0.35;
                s.coat = 0.75 * i.up * (1 - 0.75 * i.felt);
                // Deep between the blades it is dark.
                s.dark = lerp(0.55, 1, i.up);
                s.lamps = i.lamps;
                half3 o = RealLight(s, sun, sun.shadowAttenuation * LandClouds(i.world.xz) * lerp(0.75, 1, i.up));
                return half4(RealAir(o, i.world, i.fog), 1);

            }
            ENDHLSL
        }
    }
}
