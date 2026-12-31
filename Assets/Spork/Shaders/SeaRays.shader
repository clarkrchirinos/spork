// Beams of sunlight slanting down through the water round the camera, fading in and out. One mesh of tall cards:
// TEXCOORD0 = across (-1..1) and down (0 top .. 1), TEXCOORD1 = place (xy 0..1), width and a random number.
Shader "Spork/SeaRays"
{
    Properties
    {
        [HDR] _BaseColor ("Colour", Color) = (0.6, 0.95, 0.9, 0.12)
        _Box ("Box size", Float) = 70
        _Length ("Length", Float) = 26
        _Slant ("Which way they run", Vector) = (0.3, -1, 0.25, 0)
        _Top ("The water's height", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha One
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
                float4 _Slant;
                float _Box, _Length, _Top;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 at : TEXCOORD1; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half fade : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 cam = _WorldSpaceCameraPos, dir = normalize(_Slant.xyz);
                float r = v.at.w, t = _Time.y;
                // Wrapped round the camera at the camera's own height, so a beam doesn't jump while it is in view.
                float2 p = v.at.xy * _Box + float2(sin(t * 0.05 + r * 30), cos(t * 0.04 + r * 50)) * 2;
                p = (frac((p - cam.xz) / _Box + 0.5) - 0.5) * _Box;
                float gap = length(p);
                float3 foot = float3(cam.x + p.x, cam.y, cam.z + p.y);
                float3 top = foot - dir * ((_Top - cam.y) / max(0.2, -dir.y));
                float3 world = top + dir * v.uv.y * _Length;
                float3 side = normalize(cross(dir, foot - cam + float3(0.001, 0, 0)));
                world += side * v.uv.x * v.at.z * (0.6 + 0.7 * v.uv.y);
                o.pos = TransformWorldToHClip(world);
                o.uv = v.uv;
                o.fade = saturate(gap * 0.12 - 0.5) * saturate((_Box * 0.5 - gap) * 0.12) * saturate(sin(t * (0.18 + r * 0.2) + r * 60) * 0.8 + 0.5);
                if (cam.y > _Top) o.fade = 0;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float x = 1 - i.uv.x * i.uv.x, y = 1 - i.uv.y;
                float bend = i.uv.x + 0.06 * sin(i.uv.y * 6 + _Time.y * 0.24);
                float bands = 0.94 + 0.34 * sin(bend * 12 - _Time.y * 0.42) + 0.21 * sin(bend * 24 + _Time.y * 0.31);
                return half4(_BaseColor.rgb * half3(0.76, 1.08, 1.12), _BaseColor.a * x * x * y * sqrt(y) * smoothstep(0, 0.06, i.uv.y) * i.fade * bands * 1.7);
            }
            ENDHLSL
        }
    }
}
