// The sea and the lake seen from the land: clear and light at the edge, darker further out, with waves, glints of sun, foam
// washing up the sand, and rings round whoever wades in it. How deep it is comes from the island's picture.
Shader "Spork/LandWater"
{
    Properties
    {
        [MainColor] _BaseColor ("Deep", Color) = (0.07, 0.36, 0.56, 1)
        _Shallow ("Shallow", Color) = (0.3, 0.78, 0.8, 1)
        _TrueFog ("Haze by how far each spot is, not by the corners of the sheet", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Land.hlsl"
            #include "FireLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Shallow;
                float _TrueFog;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float fog : TEXCOORD1; };
            Varyings vert(float4 p : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            float Wave(float2 p, float t)
            {
                return SeaNoise(p * 0.32 + t * float2(0.3, 0.18)) * 0.6 + SeaNoise(p * 0.9 - t * float2(0.26, 0.4)) * 0.28 + SeaNoise(p * 2.4 + t * float2(0.5, -0.6)) * 0.12;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.world.xz;
                float3 toEye = _WorldSpaceCameraPos - i.world;
                float far = length(toEye);
                float3 v = toEye / far;
                float2 uv = LandUv(p);
                float depth = i.world.y - LandHeight(p);
                if (any(uv < 0.004) || any(uv > 0.996)) depth = 30;
                float w = Wave(p, t), soft = saturate(1.3 - far / 130);
                float2 slope = float2(w - Wave(p + float2(0.2, 0), t), w - Wave(p + float2(0, 0.2), t)) * 2.6 * soft;
                float rings = 0;
                for (int k = 0; k < min(_SporkTreadCount, 10); k++)
                {
                    float2 d = p - _SporkTreads[k].xy;
                    float r = length(d) / _SporkTreads[k].z;
                    if (_SporkTreads[k].w > 0.5 || r > 3.2) continue;
                    float ring = sin(r * 9 - t * 5) * saturate(1 - r / 3.2) * saturate(r * 2 - 0.6);
                    rings += max(0, ring);
                    slope += d / max(length(d), 0.05) * ring * 0.3;
                }
                float3 n = normalize(float3(slope.x, 1, slope.y));
                Light sun = GetMainLight();
                half3 day = saturate((SampleSH(float3(0, 1, 0)) + sun.color * 0.5) * 0.76);
                float edge = pow(1 - saturate(dot(v, n)), 4);
                half3 c = lerp(_Shallow.rgb, _BaseColor.rgb, smoothstep(0.05, 3.2, depth + (w - 0.5) * 0.7));
                c *= 0.9 + 0.35 * w;
                c += SeaWeb(p * 0.4, t) * 0.045 * soft;
                c *= day * LandClouds(p);
                c = lerp(c, _SporkSkyMid.rgb, saturate(edge * 0.75 + 0.06));
                c += sun.color * smoothstep(0.975, 0.997, dot(n, normalize(sun.direction + v))) * 0.75 * soft;
                c += _SporkFireColor.rgb * FireLight(i.world, n) * 0.05;
                half a = lerp(smoothstep(-0.03, 0.45, depth) * 0.62, 0.95, smoothstep(0.25, 2.6, depth));
                a = max(a, edge * 0.8 * saturate(depth * 4));
                // Foam: lines of it wash in and out along the edge.
                float lace = SeaNoise(p * 1.9 + t * 0.2) * 0.6 + SeaNoise(p * 5 - t * 0.15) * 0.4;
                float wash = depth + (lace - 0.5) * 0.16, reach = 0.085 + 0.045 * sin(t * 0.8 + SeaNoise(p * 0.06) * 6);
                float foam = smoothstep(reach, reach * 0.4, wash) * smoothstep(-0.2, -0.04, depth) * (0.35 + 0.65 * smoothstep(0.36, 0.56, SeaNoise(p * 3.1 - t * 0.1) * 0.6 + lace * 0.4));
                foam = max(foam, smoothstep(0.07, 0, abs(wash - reach - 0.24)) * 0.55 * smoothstep(0.35, 0.6, lace));
                foam = max(foam, saturate(rings) * 0.45 * smoothstep(0.02, 0.15, depth));
                c = lerp(c, half3(1, 1, 1) * lerp(day, 1, 0.15), saturate(foam) * 0.92);
                a = max(a, saturate(foam) * 0.9);
                float fog = _TrueFog > 0.5 ? ComputeFogFactor(TransformWorldToHClip(i.world).z) : i.fog;
                return half4(MixFog(c, fog), a);
            }
            ENDHLSL
        }
    }
}
