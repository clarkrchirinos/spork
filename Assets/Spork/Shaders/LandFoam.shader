// The foam round a raft: broken white lines that lap against its sides. A flat sheet on the water, its shape in the raft's own
// measure (_Half: half as wide and as long as the raft), so it is right for the little rafts on the map too.
Shader "Spork/LandFoam"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (0.93, 0.98, 1, 0.85)
        _Half ("Half the raft (m)", Vector) = (2.95, 3.45, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+4" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Sea.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _Half;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 at : TEXCOORD0; float fog : TEXCOORD1; };
            V vert(float4 p : POSITION)
            {
                V o;
                o.pos = TransformObjectToHClip(p.xyz);
                o.at = p.xz;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float2 d = abs(i.at) - _Half.xy + 0.35;
                float off = length(max(d, 0)) + min(max(d.x, d.y), 0) - 0.35;
                off += (SeaNoise(i.at * 1.3 + t * 0.25) - 0.5) * 0.4;
                // Lapping: it creeps out and draws back.
                float lap = 0.14 * sin(t * 1.4 + SeaNoise(i.at * 0.5) * 9);
                float web = SeaWeb(i.at * 1.5 + 9, t * 0.8), fine = SeaNoise(i.at * 6 - t * 0.3) * 0.6 + SeaNoise(i.at * 13 + t * 0.4) * 0.4;
                half near = smoothstep(0.34 + lap, 0.05, off) * smoothstep(0.34, 0.72, fine + 0.16);
                half far = smoothstep(1.15 + lap, 0.2, off) * smoothstep(0.25, 0.7, web) * 0.75;
                half a = saturate(max(near, far)) * _BaseColor.a;
                Light sun = GetMainLight();
                half3 c = _BaseColor.rgb * (sun.color * saturate(sun.direction.y * 0.8 + 0.2) * 0.85 + RealAround(float3(0, 1, 0)));
                return half4(MixFog(c, i.fog), a);
            }
            ENDHLSL
        }
    }
}
