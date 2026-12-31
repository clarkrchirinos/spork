// The way into a hut, for somebody who walks right past it: behind the flat piece there seems to be a small room, with a woven
// mat on the floor, poles along the walls and a pot or two, dim by day and lit by a lamp at night.
//   _BaseColor = how much light there is inside (dark by day, orange at night; see HutLife)
//   _Room      = how high the floor is, where the opening is along z, how far the room goes back, half its width
Shader "Spork/Doorway"
{
    Properties
    {
        [MainColor] _BaseColor ("Light inside", Color) = (0.07, 0.05, 0.05, 1)
        _Room ("Room", Vector) = (0, 1.9, 2.6, 1.5)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Sea.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _Room;
            CBUFFER_END

            struct Varyings { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float3 eye : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings vert(float4 pos : POSITION)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(pos.xyz);
                o.at = pos.xyz;
                o.eye = TransformWorldToObject(_WorldSpaceCameraPos);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            // How far along the way p + d * t it meets a ball at c.
            float Ball(float3 p, float3 d, float3 c, float r)
            {
                float3 m = p - c;
                float b = dot(m, d), k = b * b - dot(m, m) + r * r;
                return k < 0 ? 99 : -b - sqrt(k);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.at, d = normalize(i.at - i.eye);
                float low = _Room.x, front = _Room.y, deep = _Room.z, wide = _Room.w, high = low + 2.3;
                // The nearest of the floor, the roof, the two sides and the back.
                float3 far = float3(d.x > 0 ? wide : -wide, d.y > 0 ? high : low, d.z > 0 ? front + 9 : front - deep);
                float3 t3 = (far - p) / (abs(d) < 1e-4 ? 1e-4 : d);
                float t = min(t3.x, min(t3.y, t3.z));
                bool side = t3.x < min(t3.y, t3.z), flat_ = !side && t3.y < t3.z;
                float3 at = p + d * t, n = side ? float3(-sign(d.x), 0, 0) : flat_ ? float3(0, -sign(d.y), 0) : float3(0, 0, 1);
                half3 c;
                if (flat_ && d.y < 0)
                {
                    // Earth, and a round mat of rings on it.
                    float r = length(at.xz - float2(0, front - deep * 0.5));
                    float ring = 0.5 + 0.5 * sin(r * 34), wave = 0.85 + 0.15 * sin(atan2(at.x, at.z - front + deep * 0.5) * 60 + floor(r * 5.4) * 2);
                    c = r < 0.95 ? lerp(half3(0.62, 0.42, 0.24), half3(0.8, 0.64, 0.4), ring) * wave : half3(0.42, 0.3, 0.21) * (0.8 + 0.4 * SeaNoise(at.xz * 7));
                }
                else
                {
                    // Hides on poles.
                    float along = side ? at.z : at.x, pole = abs(frac(along * 1.7 + 0.5) - 0.5);
                    c = lerp(half3(0.3, 0.19, 0.12), half3(0.66, 0.52, 0.38) * (0.85 + 0.3 * SeaNoise(float2(along, at.y) * 5)), smoothstep(0.1, 0.15, pole));
                }
                // A pot and a bowl by the back wall.
                float a = Ball(p, d, float3(wide * 0.36, low + 0.24, front - deep + 0.4), 0.27), b = Ball(p, d, float3(-wide * 0.42, low + 0.16, front - deep + 0.55), 0.19);
                if (min(a, b) < t && min(a, b) > 0)
                {
                    float3 mid = a < b ? float3(wide * 0.36, low + 0.24, front - deep + 0.4) : float3(-wide * 0.42, low + 0.16, front - deep + 0.55);
                    t = min(a, b);
                    at = p + d * t;
                    n = normalize(at - mid);
                    c = (a < b ? half3(0.62, 0.3, 0.18) : half3(0.7, 0.55, 0.32)) * (abs(n.y - 0.35) < 0.1 ? 1.5 : 1);
                }
                // By day some light falls in through the opening and is lost further back.
                float from = length(at - float3(0, low + 0.8, front));
                half3 sky = SampleSH(half3(0, 1, 0)) + _MainLightColor.rgb * 0.22;
                half day = 1.05 * exp(-from * 0.62) * (0.6 + 0.4 * saturate(n.z)) * (0.55 + 0.45 * saturate((at.y - low) * 1.5 + (n.y > 0.5)));
                // At night a lamp hangs in the middle.
                float3 lamp = float3(0, low + 1.5, front - deep * 0.55) - at;
                half near = 1 / (0.6 + dot(lamp, lamp) * 0.55) * (0.45 + 0.55 * saturate(dot(n, normalize(lamp))));
                half3 o = c * sky * day + c * _BaseColor.rgb * half3(0.85, 1.15, 1.9) * (0.08 + 1.5 * near);
                return half4(RealAir(o, TransformObjectToWorld(i.at), i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 pos : SV_POSITION; float3 n : TEXCOORD0; };
            Varyings vert(float4 pos : POSITION, float3 n : NORMAL) { Varyings o; o.pos = TransformObjectToHClip(pos.xyz); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
