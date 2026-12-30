// Flowers in the grass, drawn as one mesh round the view (see LandGrass). They grow in patches, one colour to a patch.
//   POSITION = a corner of the flower (its head is about 1 wide, up at y = 1); TEXCOORD0 = its place (0..1) and two random
//   numbers; TEXCOORD1 x = 0 stalk, 1 petals, 2 middle
Shader "Spork/LandFlower"
{
    Properties { _Box ("How wide the square is (m)", Float) = 60 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+11" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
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
            struct Attributes { float4 pos : POSITION; float4 at : TEXCOORD0; float part : TEXCOORD1; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; half3 color : TEXCOORD1; half3 lamps : TEXCOORD2; float fog : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                float2 mid = _SporkView.xy, p = mid + (frac(v.at.xy - mid / _Box + 0.5) - 0.5) * _Box;
                float edge = saturate((1 - length(p - mid) / (_Box * 0.5)) * 4);
                float grow = smoothstep(0.56, 0.7, SeaNoise(p * 0.11 + 77)) * smoothstep(0.9, 0.98, LandColor(p).a) * (1 - LandWorn(p)) * edge * _SporkView.z;
                for (int i = 0; i < _SporkTreadCount; i++)
                {
                    float4 s = _SporkTreads[i];
                    grow *= smoothstep(s.z * 0.8, s.z * 1.2, length(p - s.xy));
                }
                if (grow < 0.15) { o.pos = float4(0, 0, -10, 1); return o; }
                float tall = lerp(0.34, 0.6, v.at.z) * grow, turn = v.at.w * 6.283, size = lerp(0.15, 0.26, v.at.w) * grow;
                float3 world = float3(p.x, LandHeight(p) - 0.03, p.y);
                size *= max(1, distance(world, _WorldSpaceCameraPos) / 26);
                float2x2 r = float2x2(cos(turn), -sin(turn), sin(turn), cos(turn));
                float3 off = v.part < 0.5 ? float3(v.pos.x * 0.018, v.pos.y * tall, 0) : float3(v.pos.x * size, tall + (v.pos.y - 1) * size, v.pos.z * size);
                off.xz = mul(r, off.xz);
                float2 bend = LandWind(p, v.at.w) * 0.55;
                off.xz += bend * tall * saturate(v.pos.y) * saturate(v.pos.y);
                world += off;
                o.world = world;
                o.pos = TransformWorldToHClip(world);
                // One colour to a patch.
                float which = SeaNoise(p * 0.06 + 140);
                half3 petal = which < 0.4 ? half3(0.95, 0.9, 0.84) : which < 0.55 ? half3(1, 0.62, 0.1) : which < 0.68 ? half3(1, 0.32, 0.26) : half3(0.36, 0.72, 1);
                half3 heart = which < 0.4 ? half3(1, 0.6, 0.08) : which < 0.55 ? half3(0.5, 0.17, 0.05) : half3(1, 0.86, 0.5);
                o.color = v.part < 0.5 ? half3(0.1, 0.26, 0.2) : v.part < 1.5 ? petal * (0.8 + 0.3 * v.at.z) * (0.7 + 0.3 * saturate(length(v.pos.xz) * 2.4)) : heart;
                o.color = FeltPlant(o.color, float3(p.x, 0, p.y), v.part < 0.5 ? 0.3 : 0.9);
                o.lamps = FireLight(world, float3(0, 1, 0));
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                Real s = RealSurface(i.color, float3(0, 1, 0), i.world, i.pos.xy, 0.6);
                s.thin = 0.5;
                s.wrap = 0.3;
                s.coat = 0.4;
                s.lamps = i.lamps;
                half3 o = RealLight(s, sun, sun.shadowAttenuation * LandClouds(i.world.xz));
                return half4(RealAir(o, i.world, i.fog), 1);

            }
            ENDHLSL
        }
    }
}
