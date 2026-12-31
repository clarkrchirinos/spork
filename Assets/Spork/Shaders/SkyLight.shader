// Makes the sky picture (see SkyLight.cs). Pass 0: a plain sky for stages without one. Pass 1: one side of the cube for one
// roughness. Pass 2: the light on a matt surface.
Shader "Hidden/Spork/SkyLight"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURECUBE(_Raw); SAMPLER(sampler_Raw);
        float4 _Right, _Up, _Ahead;     // which way the side looks
        half4 _SkyC, _SideC, _GroundC;  // the stage's three colours of light from round about
        float4 _Set;    // x = roughness, y = how much of the ground's colour lies below the horizon, z = size of the raw side, w = how strong
        struct V { float4 pos : SV_POSITION; float2 at : TEXCOORD0; };
        V vert(uint id : SV_VertexID)
        {
            V o;
            o.pos = GetFullScreenTriangleVertexPosition(id);
            o.at = GetFullScreenTriangleTexCoord(id) * 2 - 1;
            return o;
        }
        float3 Way(V i) { return normalize(_Ahead.xyz + _Right.xyz * i.at.x - _Up.xyz * i.at.y); }
        half3 Seen(float3 d, float lod)
        {
            half3 c = min(SAMPLE_TEXTURECUBE_LOD(_Raw, sampler_Raw, d, lod).rgb, 12);
            // Below the horizon lies the land, lit by the same sky.
            // A horizon band prevents the lower hemisphere from looking like a flat grey card.
            half3 bounce = lerp(_SideC.rgb, _GroundC.rgb, smoothstep(0.04, 0.72, -d.y));
            return lerp(c, bounce, (1 - smoothstep(-0.19, 0.025, d.y)) * _Set.y);
        }
        float2 Spread(uint i, uint n) { return float2((i + 0.5) / n, frac(i * 0.61803399)); }
        void Turned(float3 n, out float3 a, out float3 b) { a = normalize(cross(abs(n.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0), n)); b = cross(n, a); }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target
            {
                float3 d = Way(i);
                half3 c = d.y > 0 ? lerp(_SideC.rgb, _SkyC.rgb, smoothstep(0, 0.7, d.y)) : lerp(_SideC.rgb, _GroundC.rgb, smoothstep(0, 0.7, -d.y));
                // A bright window overhead, as the water's surface is from below.
                float tilt = d.y + 0.05 * sin(d.x * 19 + _Time.y * 0.24) * sin(d.z * 17);
                float window = smoothstep(0.62, 0.86, tilt);
                float sun = saturate(dot(d, normalize(float3(-0.45, 1, 0.32))));
                c += _SkyC.rgb * window * (1.95 + pow(sun, 12) * 2.1);
                c += half3(1, 0.91, 0.75) * pow(sun, 140) * window * 2.4;
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target
            {
                float3 n = Way(i);
                float rough = _Set.x;
                if (rough < 0.01) return half4(Seen(n, 0), 1);
                float a2 = pow(rough, 4);
                float3 x, y;
                Turned(n, x, y);
                float3 sum = 0;
                float all = 0;
                const uint many = 48;
                for (uint k = 0; k < many; k++)
                {
                    float2 u = Spread(k, many);
                    float c = sqrt((1 - u.x) / (1 + (a2 - 1) * u.x)), s = sqrt(1 - c * c), f = u.y * 6.2832;
                    float3 h = x * (cos(f) * s) + y * (sin(f) * s) + n * c, l = reflect(-n, h);
                    float nl = dot(n, l);
                    if (nl <= 0) continue;
                    // Fewer samples where the lobe is wide, so each takes in more of the sky.
                    float d = c * c * (a2 - 1) + 1, pdf = a2 / (PI * d * d) * 0.25 + 1e-4;
                    float lod = max(0, 0.5 * log2(6 * _Set.z * _Set.z / (4 * PI * many * pdf)) + 0.5);
                    sum += Seen(l, lod) * nl;
                    all += nl;
                }
                return half4(sum / max(all, 1e-3), 1);
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target
            {
                float3 n = Way(i), x, y;
                Turned(n, x, y);
                float3 sum = 0, whole = 0;
                const uint many = 64;
                for (uint k = 0; k < many; k++)
                {
                    float2 u = Spread(k, many);
                    float r = sqrt(u.x), f = u.y * 6.2832, c = 1 - 2 * u.x, s = sqrt(1 - c * c);
                    sum += Seen(x * (cos(f) * r) + y * (sin(f) * r) + n * sqrt(1 - u.x), 3.5);
                    whole += Seen(float3(cos(f) * s, c, sin(f) * s), 3.5);
                }
                // The colours and directions are the sky's; how strong it is, is what the stage asks for.
                const half3 eye = half3(0.2126, 0.7152, 0.0722);
                float asked = dot(_SkyC.rgb * 0.3 + _SideC.rgb * 0.4 + _GroundC.rgb * 0.3, eye);
                return half4(sum / many * asked / max(dot(whole / many, eye), 1e-4), 1);
            }
            ENDHLSL
        }
    }
}
