// The cell's see-through body: a bright, thick wall at the edge, clear jelly in the middle with fine grains drifting
// in it, wet highlights, and light glowing through from the far side. Also used, less see-through, for the nucleus.
// TEXCOORD1 holds the rounded shape's own directions, so a faceted skin can show its facets a little or a lot.
Shader "Spork/CellJelly"
{
    Properties
    {
        [MainColor] _BaseColor ("Body", Color) = (0.45, 0.86, 0.74, 0.6)
        _Middle ("How solid the middle is", Range(0, 1)) = 0.42
        _Facet ("How much the facets show", Range(0, 1)) = 0.22
        _Grain ("Grains inside", Range(0, 1)) = 1
        _Core ("Dark core (nucleus)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            Name "CellJelly"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Pool.hlsl"
            #include "Sea.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Middle, _Facet, _Grain, _Core;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 round : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; float3 flatN : TEXCOORD1; float3 roundN : TEXCOORD2; float3 local : TEXCOORD3; float fog : TEXCOORD4; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.world = p.positionWS;
                o.flatN = TransformObjectToWorldNormal(v.normalOS);
                o.roundN = dot(v.round, v.round) > 0.1 ? TransformObjectToWorldNormal(v.round) : o.flatN;
                o.local = v.positionOS.xyz;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 rn = normalize(i.roundN), n = normalize(lerp(rn, normalize(i.flatN), _Facet));
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                float edge = 1 - saturate(dot(rn, v)), facetEdge = 1 - saturate(dot(n, v));
                half3 c = _BaseColor.rgb;
                Light sun = GetMainLight();

                // Drifting clouds and fine grains in the jelly.
                float t = _Time.y;
                float2 q = i.local.xz * 2.2;
                float cloud = SeaCloud(q + float2(sin(t * 0.21 + q.y), cos(t * 0.17 + q.x)) * 0.35);
                float2 g = i.local.xz * 13 + float2(sin(t * 0.3 + i.local.z * 3), cos(t * 0.26 + i.local.x * 3)) * 0.8;
                float2 cellAt = floor(g);
                float h = SeaHash(cellAt);
                float2 off = float2(SeaHash(cellAt + 7), SeaHash(cellAt + 19)) * 0.5 + 0.25;
                float grain = smoothstep(0.3 * h + 0.06, 0.02, length(g - cellAt - off)) * step(0.55, h) * _Grain * (1 - edge);

                half3 deep = c * lerp(half3(0.5, 0.58, 0.72), half3(0.86, 0.92, 0.96), cloud);
                // The wall: a pale band at the very edge, with a thin darker line just inside it.
                float band = smoothstep(0.5, 0.72, edge), line_ = smoothstep(0.3, 0.46, edge) * (1 - smoothstep(0.46, 0.62, edge));
                half3 wall = lerp(c, half3(1, 1, 1), 0.38);
                half3 col = lerp(deep, wall, band);
                col *= 1 - line_ * 0.2;
                col = lerp(col, lerp(c, half3(1, 1, 1), 0.6), grain * 0.7);
                // Rounder: the side away from the light is deep in colour.
                float side = dot(rn, normalize(float3(-0.55, 0.35, 0.6)));
                col = lerp(col, col * col * 1.25 + col * 0.12, smoothstep(0.35, -0.75, side) * 0.85);
                // A nucleus is darker and grainy toward its middle, with a small bright spot in it.
                float mid = saturate(dot(n, v));
                col = lerp(col, col * lerp(0.55, 0.95, cloud), _Core * mid);
                col += c * _Core * smoothstep(0.965, 0.99, dot(rn, normalize(v + float3(0.22, 0, 0.18)))) * 0.9;

                float nl = dot(n, sun.direction);
                half3 light = lerp(SampleSH(n), RealAround(n), 0.5) * 0.5 + sun.color * (pow(saturate(nl * 0.6 + 0.4), 2) * 0.9);
                half3 lit = col * light;
                // Light that has come through the jelly gathers on the side away from the sun.
                lit += c * sun.color * pow(saturate(dot(rn, normalize(float3(-sun.direction.x, 0.35, -sun.direction.z)))), 3) * 0.75;
                // A faint rainbow in the wall, like a soap bubble.
                lit += (0.5 + 0.5 * cos(6.28 * (edge * 1.4 + cloud * 0.5 + float3(0, 0.33, 0.67)))) * band * 0.13;
                // Wet highlights: a big soft one and a small sharp one.
                float3 hv = normalize(sun.direction + v);
                float s = saturate(dot(n, hv)), s2 = saturate(dot(rn, normalize(float3(-0.45, 0.75, 0.5) + v)));
                float gleam = pow(s, 60) * 0.16 + smoothstep(0.9945, 0.998, s) * 0.5 + smoothstep(0.992, 0.997, s2) * 0.4;
                gleam *= 1 - _Core * 0.85;
                lit += gleam;
                // What is all round it, in its wet skin: thin as a film in the middle, bright at the edge.
                float3 bent = normalize(lerp(rn, n, 0.6));
                half3 mirror = _SporkSkyOn.x * RealSky(reflect(-v, bent), 0.1) * RealShare(0.04, 0.1, saturate(dot(bent, v))) * 1.7 * (1 - _Core * 0.8);
                lit += mirror;
                gleam += dot(mirror, 0.33) * edge;
                lit += SeaSun(i.world, n, sun.color) * c * 0.8;


                half a = lerp(_Middle, 0.97, smoothstep(0.12, 0.74, edge));
                a = saturate(max(a, grain * 0.75) + gleam + line_ * 0.1 + facetEdge * 0.05) * saturate(_BaseColor.a / 0.6);
                // Lit from where the light falls into the pool.
                lit *= lerp(1, PoolLight(i.positionCS.xy), 0.3);
                return half4(MixFog(max(lit, 0), i.fog), a);
            }
            ENDHLSL
        }
    }
}
