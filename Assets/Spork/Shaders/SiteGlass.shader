// The glass of a helmet: hardly there, with the sky in it and a bright edge.
Shader "Spork/SiteGlass"
{
    Properties { _BaseColor ("Color", Color) = (0.8, 0.92, 1, 1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; };
            V vert(float4 p : POSITION, float3 n : NORMAL) { V o; o.world = TransformObjectToWorld(p.xyz); o.pos = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n), v = GetWorldSpaceNormalizeViewDir(i.world);
                Light sun = GetMainLight();
                half share = 0.04 + 0.96 * pow(1 - saturate(dot(n, v)), 4);
                float3 h = normalize(v + sun.direction);
                float3 r = reflect(-v, n);
                half3 c = (LocalMirror(i.world, n, r, 0.05, RealSky(r, 0.05)) * 0.9 + 0.12) * _BaseColor.rgb;
                half spot = pow(saturate(dot(n, h)), 700) * 3 + smoothstep(0.985, 0.992, dot(n, normalize(v + float3(-0.5, 0.75, 0.1)))) * 0.35;
                c += sun.color * spot;
                return half4(c, saturate(share * 0.8 + spot + 0.05));
            }
            ENDHLSL
        }
    }
}
