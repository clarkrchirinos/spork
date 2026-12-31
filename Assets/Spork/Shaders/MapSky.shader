// The star map's background: the great wheel of stars as clouds of light, what your engine reaches, and your course (see StarMap.cs).
Shader "Spork/MapSky"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _View ("Middle (xy), light years high (z), wide to high (w)", Vector) = (0, 0, 230, 1.78)
        _Here ("You (xy), reach (z)", Vector) = (0, 0, 12, 0)
        _Course ("Course to (xy), on (z)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Space.hlsl"
            float4 _View, _Here, _Course;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            V vert(float4 p : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR) { V o; o.pos = TransformObjectToHClip(p.xyz); o.uv = uv; o.color = color; return o; }
            half4 frag(V i) : SV_Target
            {
                float2 p = _View.xy + (i.uv - 0.5) * float2(_View.w, 1) * _View.z;
                float r = length(p), a = atan2(p.y, p.x), dot_ = _View.z / 1080;
                float wob = (SpaceCloud(float3(p * 0.045, 3), 4) - 0.47) * 2.2;
                float arm = 0.5 + 0.5 * cos((a - log(max(r, 6) / 6) * 1.75 + wob * 0.5) * 2);
                float disc = exp(-r * r / 5200), body = pow(arm, 2.2) * disc;
                float n = SpaceCloud(float3(p * 0.085 + wob, 9), 6), m = SpaceCloud(float3(p * 0.03 + 5, 21), 4), dust = SpaceCloud(float3(p * 0.11 - wob, 40), 6);
                half3 c = half3(0.008, 0.008, 0.03) + half3(0.05, 0.03, 0.11) * disc;
                half3 one = lerp(half3(0.13, 0.22, 0.7), half3(0.62, 0.14, 0.6), smoothstep(0.35, 0.62, m));
                c += one * body * smoothstep(0.25, 0.75, n) * 1.15;
                c += half3(1, 0.42, 0.55) * body * smoothstep(0.55, 0.78, n) * 0.55;
                c += half3(0.1, 0.55, 0.6) * pow(1 - arm, 3) * disc * smoothstep(0.45, 0.8, n) * 0.2;
                // Its golden middle.
                c += half3(1, 0.72, 0.4) * (exp(-r * r / 130) * 0.9 + exp(-r / 17) * 0.42);
                c *= 1 - 0.75 * smoothstep(0.48, 0.66, dust) * (0.35 + 0.65 * arm) * disc * smoothstep(5, 20, r);
                // Countless small ones that nobody ever counted.
                for (int k = 0; k < 2; k++)
                {
                    float2 q = p * (k == 0 ? 1.6 : 3.1), id = floor(q);
                    float h = SpaceHash(float3(id, k + 2)), big = 0.1 + 0.12 * SpaceHash(float3(id, 7));
                    float d = length(q - id - 0.3 - 0.4 * float2(SpaceHash(float3(id, 11)), SpaceHash(float3(id, 13))));
                    c += lerp(half3(0.7, 0.8, 1), half3(1, 0.8, 0.6), SpaceHash(float3(id, 5))) * smoothstep(big, 0, d) * step(0.93 - 0.35 * body, h) * (0.12 + 0.5 * body + 0.3 * disc);
                }
                // What your engine reaches: a little lighter, with a fine edge.
                float2 o = p - _Here.xy;
                float d = length(o);
                float in_ = smoothstep(_Here.z, _Here.z - dot_ * 2, d);
                c *= lerp(0.62, 1, in_);
                c += half3(0.16, 0.3, 0.5) * in_ * 0.05 * pow(saturate(d / _Here.z), 6);
                float line_ = smoothstep(dot_ * 1.6, 0, abs(d - _Here.z)) * (0.55 + 0.45 * sin(atan2(o.y, o.x) * 90 + _Time.y));
                c += half3(0.5, 0.8, 1) * line_ * 0.8;
                if (_Course.z > 0.5)
                {
                    float2 to = _Course.xy - _Here.xy;
                    float len = max(length(to), 1e-3), along = dot(o, to) / len, side = abs(o.x * to.y - o.y * to.x) / len;
                    float on = step(0, along) * step(along, len) * smoothstep(dot_ * 2, dot_ * 0.6, side) * smoothstep(0.3, 0.4, abs(frac(along / (dot_ * 16) - _Time.y * 1.5) - 0.5));
                    c = lerp(c, half3(1, 0.62, 0.12), on);
                }
                return half4(c, 1) * i.color;
            }
            ENDHLSL
        }
    }
}
