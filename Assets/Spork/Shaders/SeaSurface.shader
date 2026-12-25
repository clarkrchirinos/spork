// The top of the water. From below: a bright, rippling window onto the sky overhead, fading into the water further off.
// From above: blue-green water with glints, clear at the edge, and foam washing up the sand.
// TEXCOORD0.x = how deep the water is there (in metres).
Shader "Spork/SeaSurface"
{
    Properties
    {
        _Water ("Water", Color) = (0.11, 0.43, 0.52, 1)
        _Bright ("Sky seen through it", Color) = (0.72, 0.98, 0.98, 1)
        _Deep ("Deep water from above", Color) = (0.06, 0.36, 0.5, 1)
        _Shallow ("Shallow water from above", Color) = (0.3, 0.78, 0.76, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "RealWater.hlsl"
            #include "Sea.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Water, _Bright, _Deep, _Shallow;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float depth : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings vert(float4 p : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.depth = uv.x;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            float Wave(float2 p, float t) { return SeaNoise(p * 0.55 + t * float2(0.35, 0.2)) * 0.6 + SeaNoise(p * 1.4 - t * float2(0.3, 0.45)) * 0.28 + SeaNoise(p * 3.3 + t * float2(0.5, -0.6)) * 0.12; }
            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.world.xz;
                float3 toEye = _WorldSpaceCameraPos - i.world;
                float far = length(toEye);
                float3 v = toEye / far;
                float w = Wave(p, t), soft = saturate(1.4 - far * 0.012);
                float3 n = normalize(float3((w - Wave(p + float2(0.12, 0), t)) * 4 * soft, 1, (w - Wave(p + float2(0, 0.12), t)) * 4 * soft));
                Light sun = GetMainLight();
                if (v.y < 0)
                {
                    // Looking up: the sky shows through nearly overhead; further off it mirrors the water.
                    float up = dot(-v, n);
                    float window = smoothstep(0.34, 0.8, up);
                    float web = SeaWeb(p * 0.42, t * 1.2) * 0.7 + SeaWeb(p * 0.9 + 7, t * 1.5) * 0.4;
                    half3 c = lerp(SeaMurk(_Water.rgb) * 1.08, _Bright.rgb, window * 0.62);
                    c += _Bright.rgb * web * (0.22 + 0.55 * window);
                    c += sun.color * pow(saturate(dot(-v, normalize(sun.direction + n * 0.35))), 24) * 0.5;
                    // (Seen at a slant it is a mirror: nothing of the land shows through.)
                    half a = saturate(lerp(0.97, 0.86, window) + web * 0.4) * smoothstep(0, 0.25, i.depth);
                    return half4(MixFog(c, i.fog), a);
                }
                float edge = pow(1 - saturate(dot(v, n)), 4);
                half3 c = lerp(_Shallow.rgb, _Deep.rgb, smoothstep(0.1, 4.5, i.depth));
                float3 r = reflect(-v, n);
                r.y = abs(r.y);
                c = lerp(c, WaterMirror(i.world, r, i.pos.xy, 0.08), (0.03 + 0.97 * edge) * saturate(i.depth * 4));
                c += min(RealGleam(0.02, 0.16, n, v, sun.direction) * sun.color, 5);
                c += SeaWeb(p * 0.6, t) * 0.08;
                half a = lerp(smoothstep(-0.02, 0.5, i.depth) * 0.6, 0.93, smoothstep(0.3, 5, i.depth));
                a = max(a, edge * 0.8 * saturate(i.depth * 4));
                // Foam: lines of it wash in and out along the edge.
                float lace = SeaNoise(p * 2.3 + t * 0.2) * 0.6 + SeaNoise(p * 6 - t * 0.15) * 0.4;
                float wash = i.depth + (lace - 0.5) * 0.16;
                float reach = 0.09 + 0.05 * sin(t * 0.8 + p.x * 0.15);
                float foam = smoothstep(reach, reach * 0.45, wash) * smoothstep(-0.12, -0.02, i.depth);
                foam = max(foam, smoothstep(0.05, 0, abs(wash - reach - 0.17)) * 0.55 * smoothstep(0.35, 0.6, lace));
                c = lerp(c, half3(1, 1, 1), foam);
                a = max(a, foam * 0.92);
                return half4(MixFog(c, i.fog), a);
            }
            ENDHLSL
        }
    }
}
