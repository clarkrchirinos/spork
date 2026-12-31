// The asteroid, its pieces and its crumbs, as solid rock (see SpaceRock.cs). Vertex colours: red = sheltered, green = inside,
// blue = crystal; uv.x = how far from a seam. The light is given as seen, so it stays put while the rock tumbles.
Shader "Spork/Asteroid"
{
    Properties
    {
        _Light ("Toward the light (as seen; z toward the viewer)", Vector) = (-0.55, 0.6, 0.5, 0)
        [HDR] _Sun ("Light's colour", Color) = (1.5, 1.38, 1.25, 1)
        _Sky ("Light from all round", Color) = (0.12, 0.09, 0.2, 1)
        _Heat ("How hot", Range(0, 1)) = 0
        _HeatDir ("Which way it flies (as seen)", Vector) = (0, -1, 0, 0)
        _Crack ("How much the seams glow", Range(0, 1)) = 0
        _Wet ("Rippling light under water", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            // (Broken faces are thin in places: both sides show.)
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Space.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Sun, _Sky;
                float4 _Light, _HeatDir;
                float _Heat, _Crack, _Wet;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float3 n : TEXCOORD1; half4 c : COLOR; float2 uv : TEXCOORD2; float fog : TEXCOORD3; float3 world : TEXCOORD4; };
            V vert(A i)
            {
                V o;
                o.world = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.at = i.pos.xyz;
                o.n = i.n;
                o.c = i.c;
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 q = i.at * 17;
                float inside = i.c.g, crystal = step(0.5, i.c.b);
                // Pits and grain, too fine for the shape.
                float g = SpaceCloud(q, 5), e = 0.11;
                float3 up = float3(SpaceCloud(q + float3(e, 0, 0), 5), SpaceCloud(q + float3(0, e, 0), 5), SpaceCloud(q + float3(0, 0, e), 5)) - g;
                float3 on = normalize(i.n);
                up -= on * dot(up, on);
                on = normalize(on - up * (3.6 - 1.2 * inside) * (1 - crystal));
                float3 n = normalize(TransformWorldToViewDir(TransformObjectToWorldNormal(on)));
                float3 toEye = normalize(TransformWorldToViewDir(_WorldSpaceCameraPos - i.world));
                float3 L = normalize(_Light.xyz);
                float nl = dot(n, L), edge = 1 - saturate(dot(n, toEye));

                // The crust: dark, burnt stone, dusty where it stands out, rusty in patches.
                float patchy = SpaceCloud(i.at * 6 + 9, 3), pits = smoothstep(0.42, 0.25, g);
                half3 rock = lerp(half3(0.045, 0.038, 0.046), half3(0.16, 0.135, 0.138), smoothstep(0.28, 0.7, g));
                rock = lerp(rock, half3(0.27, 0.15, 0.1), smoothstep(0.42, 0.66, patchy) * 0.6);
                rock = lerp(rock, half3(0.3, 0.26, 0.25), smoothstep(0.5, 0.75, g + on.y * 0.05) * 0.35);
                // Fresh rock inside: lighter, with grains.
                float speck = SpaceNoise(i.at * 160);
                half3 fresh = lerp(half3(0.16, 0.125, 0.12), half3(0.36, 0.29, 0.26), smoothstep(0.3, 0.7, g)) * (0.8 + 0.4 * speck);
                rock = lerp(rock, fresh, inside);
                float shade = (1 - 0.6 * i.c.r) * (1 - 0.5 * pits);
                float lit = smoothstep(-0.06, 1, nl) * lerp(1, 0.72, i.c.r);
                half3 sky = _Sky.rgb * (0.75 + 0.5 * n.y) * shade;
                half3 c = rock * (_Sun.rgb * lit * 1.7 * shade + sky * 1.5);
                // A dull sheen, and a thin bright edge on the lit side.
                float3 h = normalize(L + toEye);
                c += _Sun.rgb * pow(saturate(dot(n, h)), 22) * 0.07 * shade * saturate(nl * 4);
                c += (_Sun.rgb * saturate(nl + 0.3) * 0.16 + _Sky.rgb * 0.35) * pow(edge, 3.5) * shade;

                if (crystal > 0.5)
                {
                    // Dark glass: it takes its colour from the light on it, and only those inside have a faint shine of their own.
                    float depth = saturate(dot(n, toEye));
                    half3 glass = lerp(half3(0.085, 0.19, 0.22), half3(0.02, 0.06, 0.08), depth) * (0.7 + 0.6 * SpaceNoise(i.at * 30));
                    c = glass * (_Sun.rgb * (0.35 + 0.65 * saturate(nl)) + _Sky.rgb);
                    c += _Sun.rgb * pow(saturate(dot(n, h)), 60) * 0.5;
                    c += half3(0.012, 0.06, 0.07) * inside;
                }
                // Sunlight rippling down through the water.
                float2 w = i.world.xz * 0.55 + n.xy * 0.3;
                float ripple = pow(saturate(1 - abs(SpaceNoise(float3(w, _Time.y * 0.5)) - SpaceNoise(float3(w * 1.4 + 7, _Time.y * 0.4 + 3))) * 2.6), 6);
                c += c * ripple * saturate(n.y + 0.15) * _Wet * 1.3;

                if (_Heat > 0)
                {
                    // Red hot at the front, with glowing cracks further back.
                    float front = dot(n.xy, normalize(_HeatDir.xy + 1e-4)) * 0.85 + 0.12;
                    float hot = saturate(front + (g - 0.45) * 1.5 - 0.15 * i.c.r) * _Heat;
                    float vein = smoothstep(0.1, 0.01, SpaceCracks(i.at * 9 + 4)) * _Heat * smoothstep(-0.7, 0.3, front);
                    float k = saturate(hot * 1.1 + vein * 0.45);
                    half3 fire = lerp(half3(0.55, 0.03, 0.01), half3(2, 0.3, 0.03), smoothstep(0.15, 0.7, k));
                    fire = lerp(fire, half3(3, 1.25, 0.3), smoothstep(0.72, 1.05, k));
                    c = lerp(c, fire * (0.6 + 0.8 * g), smoothstep(0.05, 0.55, k));
                }
                if (_Crack > 0)
                {
                    // The seams open: a thin white-hot line with a red glow round it, starting in some places before others.
                    float open = saturate(_Crack * 2.2 - SpaceNoise(i.at * 7 + 2) * 1.2);
                    float s = i.uv.x + (g - 0.45) * 0.05;
                    float thin = smoothstep(0.03 * open + 0.001, 0, s), wide = exp(-max(0, s) * 26) * 0.4;
                    c = lerp(c, half3(0.02, 0.01, 0.01), smoothstep(0.06, 0.02, s) * open * 0.6);
                    c += (half3(3, 1.35, 0.4) * thin + half3(1.1, 0.16, 0.03) * wide) * open;
                }
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
