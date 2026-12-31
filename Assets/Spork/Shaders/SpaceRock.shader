// The asteroid and its pieces: the drawing on a flat card, lit as solid rock. _Map holds which way each spot faces
// (red, green), the crystals (blue) and the craters (alpha). The light stays put while the card turns.
Shader "Spork/SpaceRock"
{
    Properties
    {
        [MainTexture] _BaseMap ("Drawing", 2D) = "white" {}
        _Map ("Shape", 2D) = "gray" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Light ("Toward the light (as seen; z toward the viewer)", Vector) = (-0.55, 0.6, 0.5, 0)
        [HDR] _Sun ("Light's colour", Color) = (1.5, 1.38, 1.25, 1)
        _Sky ("Light from all round", Color) = (0.12, 0.09, 0.2, 1)
        _Heat ("How hot", Range(0, 1)) = 0
        _HeatDir ("Which way it flies (as seen)", Vector) = (0, -1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Space.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _Sun, _Sky;
                float4 _Light, _HeatDir;
                float _Heat;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; float4 axes : TEXCOORD2; };
            V vert(float4 pos : POSITION, float2 uv : TEXCOORD0)
            {
                V o;
                o.pos = TransformObjectToHClip(pos.xyz);
                o.uv = uv;
                o.fog = ComputeFogFactor(o.pos.z);
                // Which way the card's right and up point on the screen.
                float2 r = TransformWorldToViewDir(TransformObjectToWorldDir(float3(1, 0, 0))).xy, u = TransformWorldToViewDir(TransformObjectToWorldDir(float3(0, 1, 0))).xy;
                o.axes = float4(normalize(r), normalize(u));
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float4 m = SAMPLE_TEXTURE2D(_Map, sampler_Map, i.uv);
                float crystal = m.b, crater = m.a;
                // Pits and grain, too fine for the map.
                float3 q = float3(i.uv * 9, 3);
                float g = SpaceCloud(q, 5);
                float2 grain = float2(g - SpaceCloud(q + float3(0.09, 0, 0), 5), g - SpaceCloud(q + float3(0, 0.09, 0), 5)) * 3;
                float2 slope = (m.rg * 2 - 1) + grain * (1 - crystal) * 0.6;
                slope *= min(1, 0.985 / max(length(slope), 1e-3));
                float nz = sqrt(saturate(1 - dot(slope, slope)));
                float3 n = float3(i.axes.xy * slope.x + i.axes.zw * slope.y, nz);
                float3 L = normalize(_Light.xyz);
                float nl = dot(n, L);

                half3 rock = lerp(half3(0.12, 0.105, 0.125), half3(0.33, 0.295, 0.31), smoothstep(0.25, 0.68, g));
                rock = lerp(rock, half3(0.4, 0.27, 0.22), smoothstep(0.5, 0.7, SpaceCloud(q * 0.45 + 9, 3)) * 0.5);
                rock *= 1 - 0.55 * crater;
                half3 c = rock * (_Sun.rgb * smoothstep(-0.12, 0.95, nl) * 1.25 + _Sky.rgb * (0.7 + 0.5 * n.y));
                // A thin bright edge on the lit side.
                c += _Sun.rgb * rock * pow(1 - nz, 3) * saturate(nl + 0.35) * 0.9;
                // The crystals shine by themselves.
                float pulse = 0.85 + 0.15 * sin(_Time.y * 2.2 + i.uv.x * 9);
                half3 shard = tex.rgb * tex.rgb * (0.55 + 0.5 * saturate(nl)) * _Sun.rgb + tex.rgb * half3(0.25, 0.85, 1) * 0.75 * pulse;
                c = lerp(c, shard, crystal);
                if (_Heat > 0)
                {
                    // Red hot at the front, with glowing cracks further back.
                    float front = dot(n.xy, normalize(_HeatDir.xy + 1e-4)) * 0.85 + 0.12;
                    float hot = saturate(front + (g - 0.45) * 1.1) * _Heat;
                    float vein = smoothstep(0.09, 0.005, SpaceCracks(q * 0.5 + 4)) * _Heat * smoothstep(-0.7, 0.3, front);
                    float k = saturate(hot * 1.15 + vein * 0.4) * (1 - 0.7 * crystal);
                    half3 fire = lerp(half3(0.55, 0.03, 0.01), half3(2, 0.3, 0.03), smoothstep(0.15, 0.7, k));
                    fire = lerp(fire, half3(3, 1.25, 0.3), smoothstep(0.72, 1.05, k));
                    c = lerp(c, fire, smoothstep(0.05, 0.55, k));
                }
                c = MixFog(c, i.fog);
                return half4(c, tex.a) * _BaseColor;
            }
            ENDHLSL
        }
    }
}
