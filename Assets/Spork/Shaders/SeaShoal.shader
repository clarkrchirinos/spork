// A shoal of tiny fish in one mesh (see SeaLife). TEXCOORD1: xyz = where in the shoal this one swims (in a ball), w = its own
// random number. Each wanders a little round its place, leans into its turns and beats its tail.
Shader "Spork/SeaShoal"
{
    Properties
    {
        [MainColor] _BaseColor ("Back", Color) = (0.16, 0.42, 0.62, 1)
        _Stripe ("Stripe", Color) = (0.95, 0.85, 0.35, 1)
        _Room ("Size of the shoal", Vector) = (2.3, 1.2, 3, 0)
        _Size ("Length of a fish", Float) = 0.3
        _Spread ("Scattered", Float) = 1
        _Hurry ("Hurrying", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Stripe;
            float4 _Room;
            float _Size, _Spread, _Hurry;
        CBUFFER_END
        float3 Turn(float3 p, float a) { float s = sin(a), c = cos(a); return float3(p.x * c + p.z * s, p.y, p.z * c - p.x * s); }
        float3 Place(float3 p, float4 own, inout float3 n)
        {
            float t = _Time.y, r = own.w * 6.2832;
            float3 home = own.xyz * _Room.xyz * _Spread;
            home += float3(sin(t * 0.7 + r * 3) + 0.5 * sin(t * 1.7 + r * 7), 0.6 * sin(t * 0.8 + r * 5), sin(t * 0.6 + r * 11)) * 0.4 * _Spread;
            // Which way it is wandering, so it points there.
            float yaw = (cos(t * 0.7 + r * 3) * 0.7 + 0.85 * cos(t * 1.7 + r * 7)) * 0.32 + own.x * (_Spread - 1) * 0.9;
            float size = _Size * (0.75 + 0.5 * frac(own.w * 7.3));
            // The body bends in a wave, most at the tail.
            float bend = sin(t * lerp(9, 24, _Hurry) + r * 9 + p.z * 4.5) * saturate(0.35 - p.z) * 0.22;
            p.x += bend;
            n = Turn(n, yaw);
            return home + Turn(p * size, yaw);
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Sea.hlsl"
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; float4 own : TEXCOORD1; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; float3 body : TEXCOORD2; float fog : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 n = v.n;
                o.world = TransformObjectToWorld(Place(v.pos.xyz, v.own, n));
                o.pos = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(n);
                o.body = v.pos.xyz;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n), v = normalize(_WorldSpaceCameraPos - i.world);
                if (dot(n, v) < 0) n = -n;
                float up = i.body.y / 0.2;
                half3 silver = half3(0.78, 0.88, 0.9);
                half3 c = lerp(silver, _BaseColor.rgb, smoothstep(-0.1, 0.35, up));
                c = lerp(c, _Stripe.rgb, smoothstep(0.16, 0.06, abs(up - 0.08)) * step(-0.36, i.body.z));
                c = lerp(c, _BaseColor.rgb * 0.7, step(i.body.z, -0.36));
                // A dark eye.
                c = lerp(c, half3(0.02, 0.03, 0.05), step(length(i.body.zy - float2(0.36, 0.035)), 0.032));
                Light sun = GetMainLight();
                sun.color *= SeaDaylight(i.world);
                Real s = RealSurface(c, n, i.world, i.pos.xy, 0.24);
                s.metal = 0.55 * step(up, 0.35);
                s.wrap = 0.3;
                half3 lit = RealLight(s, sun, 1);

                // Their sides flash as they turn.
                lit += pow(saturate(dot(n, normalize(sun.direction + v))), 22) * sun.color * 0.8 * (up < 0.3);
                lit += SeaSun(i.world, float3(0, 1, 0), sun.color) * c * 0.8;
                return half4(RealAir(lit, i.world, i.fog), 1);
            }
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
            float4 vert(float4 pos : POSITION, float4 own : TEXCOORD1) : SV_POSITION { float3 n = 0; return TransformObjectToHClip(Place(pos.xyz, own, n)); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
