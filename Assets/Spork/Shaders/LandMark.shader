// A glowing circle on the ground where a rock from the sky will land (see StarFall.cs). A flat disc that lies on the land.
Shader "Spork/LandMark"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (2.4, 0.62, 0.12, 1)
        _Part ("How soon it lands: 0 just now seen, 1 here it is", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+8" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Offset -1, -60
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Land.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Part;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 at : TEXCOORD0; float2 world : TEXCOORD1; };
            V vert(float4 p : POSITION)
            {
                V o;
                float3 w = TransformObjectToWorld(p.xyz);
                w.y = max(LandHeight(w.xz), w.y - 1.5) + 0.12;
                o.at = p.xz;
                o.world = w.xz;
                o.pos = TransformWorldToHClip(w);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.at), t = _Time.y;
                half rim = smoothstep(0.09, 0.02, abs(r - 0.9)), closing = smoothstep(0.1, 0.0, abs(r - 0.9 * (1 - _Part)));
                half inside = smoothstep(0.97, 0.88, r) * (0.1 + 0.42 * _Part * _Part) * (0.75 + 0.5 * SeaNoise(i.world * 2.2 - t));
                half come = saturate(_Part * 7);
                return half4(_BaseColor.rgb * (rim * (0.75 + 0.25 * sin(t * 14)) + closing * 0.7 + inside) * come, 0);
            }
            ENDHLSL
        }
    }
}
