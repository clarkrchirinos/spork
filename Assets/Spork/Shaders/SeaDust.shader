// Specks or bubbles floating all round the camera, drawn as one mesh. Each small card has its own place in a box
// (TEXCOORD1: xyz 0..1, w a random number) which wraps round the camera, so the water never runs out of them.
Shader "Spork/SeaDust"
{
    Properties
    {
        [HDR] _BaseColor ("Colour", Color) = (0.7, 1, 1, 0.6)
        _Box ("Box size", Vector) = (40, 24, 40, 0)
        _Size ("Smallest and biggest", Vector) = (0.02, 0.07, 0, 0)
        _Rise ("Rises (m a second)", Float) = 0
        _Drift ("Drifts about", Float) = 0.6
        _Bubble ("Bubble look", Range(0, 1)) = 0
        _Level ("Middle height (w = 1: fixed)", Vector) = (0, 0, 0, 0)
        _Top ("Never above", Float) = 9999
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _Box, _Size, _Level;
                float _Rise, _Drift, _Bubble, _Top;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 at : TEXCOORD1; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half fade : TEXCOORD1; half r : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float t = _Time.y, r = v.at.w;
                float3 mid = _WorldSpaceCameraPos;
                if (_Level.w > 0.5) mid.y = _Level.y;
                float3 p = v.at.xyz * _Box.xyz;
                p.y += t * _Rise * (0.6 + r * 0.8);
                p += float3(sin(t * 0.31 + r * 40), sin(t * 0.23 + r * 70), cos(t * 0.27 + r * 55)) * _Drift;
                p = (frac((p - mid) / _Box.xyz + 0.5) - 0.5) * _Box.xyz;
                float3 e = abs(p) / (_Box.xyz * 0.5);
                float3 world = mid + p;
                float d = distance(world, _WorldSpaceCameraPos);
                o.fade = saturate((1 - max(e.x, max(e.y, e.z))) * 5) * saturate(d * 0.7 - 0.5) * (0.35 + 0.65 * frac(r * 7.3));
                o.fade *= 0.72 + 0.28 * sin(t * (0.6 + r) + r * 90);
                // Fine particles are most visible when backlit.
                float facing = saturate(dot((world - _WorldSpaceCameraPos) / max(d, 0.01), _MainLightPosition.xyz));
                o.fade *= 0.9 + 1.65 * pow(facing, 5);
                if (world.y > _Top) o.fade = 0;
                float size = lerp(_Size.x, _Size.y, r * r * r) * (o.fade > 0);
                float3 view = mul(UNITY_MATRIX_V, float4(world, 1)).xyz;
                view.xy += v.pos.xy * size * 2;
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1));
                o.uv = v.pos.xy * 2;
                o.r = r;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float d = length(i.uv);
                float soft = 1 - smoothstep(0.15 + 0.6 * i.r * i.r, 1, d);
                float ring = smoothstep(0.55, 0.9, d) * (1 - smoothstep(0.9, 1, d));
                float shine = 1 - smoothstep(0.08, 0.2, length(i.uv - float2(-0.38, 0.4)));
                float bubble = saturate(ring * 0.9 + shine + (1 - smoothstep(0.9, 1, d)) * 0.13);
                half a = lerp(soft, bubble, _Bubble) * i.fade * _BaseColor.a;
                return half4(_BaseColor.rgb, a);
            }
            ENDHLSL
        }
    }
}
