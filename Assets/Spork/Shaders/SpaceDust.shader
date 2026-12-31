// Specks of dust that the ship flies past, so that one sees how fast it is: short lines along its way, in a box that goes with it.
Shader "Spork/SpaceDust"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (0.75, 0.85, 1, 0.7)
        _Box ("Box size", Float) = 300
        _Size ("Thickness", Float) = 0.09
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Box, _Size;
            CBUFFER_END
            // How far the ship has come (within one box), and its way in the last moment (as long as the lines are).
            float4 _SporkTravel, _SporkWay;
            struct A { float4 pos : POSITION; float4 at : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half fade : TEXCOORD1; };
            V vert(A v)
            {
                V o;
                float3 p = (frac(v.at.xyz - _SporkTravel.xyz / _Box) - 0.5) * _Box, e = abs(p) / (_Box * 0.5);
                float far = distance(p, _WorldSpaceCameraPos);
                // (Thicker the farther it is, so that it stays a dot and doesn't flicker.)
                float size = max(_Size * (0.5 + v.at.w), far * 0.0011);
                o.fade = saturate((1 - max(e.x, max(e.y, e.z))) * 4) * saturate(far / 14 - 0.4) * (0.3 + 0.7 * v.at.w) * _SporkWay.w;
                float3 way = _SporkWay.xyz, side = normalize(cross(way + float3(0, 1e-4, 1e-4), p - _WorldSpaceCameraPos));
                float len = length(way);
                float3 fwd = len > 1e-4 ? way / len : float3(0, 0, 1);
                p += fwd * v.pos.y * (len + size * 2) + side * v.pos.x * size * 2;
                o.pos = TransformWorldToHClip(p);
                o.uv = v.pos.xy * 2;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float k = saturate(1 - abs(i.uv.x)) * saturate((1 - abs(i.uv.y)) * 2);
                return half4(_BaseColor.rgb, k * k * i.fade * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
