// Where vehicles are made: a big smooth floor that fades into a soft warm colour all round. Only the shadow of what stands there is on it.
Shader "Spork/MakerRoom"
{
    Properties
    {
        _Near ("Round the table", Color) = (0.72, 0.56, 0.42, 1)
        _Far ("Far away", Color) = (0.56, 0.41, 0.32, 1)
        _High ("Overhead", Color) = (0.42, 0.3, 0.26, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+20" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Near, _Far, _High;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 own : TEXCOORD0; float3 world : TEXCOORD1; };
            V vert(float4 p : POSITION) { V o; o.world = TransformObjectToWorld(p.xyz); o.pos = TransformWorldToHClip(o.world); o.own = p.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.own.xz);
                bool wall = i.own.y > 0.02;
                half3 c = lerp(_Near.rgb, _Far.rgb, smoothstep(1.5, 22, r));
                if (wall) c = lerp(_Far.rgb, _High.rgb, smoothstep(0, 0.75, i.own.y / 60));
                else
                {
                    // (Dark right under the table, and its shadow.)
                    c *= 1 - 0.34 * exp(-max(0, r - 1.8) * 2.4);
                    half lit = GetMainLight(TransformWorldToShadowCoord(i.world)).shadowAttenuation;
                    c *= lerp(1, lerp(half3(0.6, 0.55, 0.58), 1, lit), smoothstep(16, 6, r));
                }
                // (A little noise, or the soft colours would be seen as rings.)
                c += (frac(sin(dot(i.pos.xy, float2(12.99, 78.23))) * 43758.5) - 0.5) / 255;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
