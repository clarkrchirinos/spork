// A soft light round the edge of what the mouse is on, or what is picked, in the vehicle maker.
Shader "Spork/MakerShine"
{
    Properties { _Color ("Light", Color) = (1, 0.8, 0.35, 1) _Wide ("How wide, of the screen", Float) = 0.003 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Front ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Wide;
            CBUFFER_END
            float4 vert(float4 p : POSITION, float3 n : NORMAL) : SV_POSITION
            {
                float4 o = TransformObjectToHClip(p.xyz);
                float2 way = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(n)).xy * float2(_ScreenParams.x / _ScreenParams.y, 1);
                o.xy += way / max(length(way), 1e-4) * float2(_ScreenParams.y / _ScreenParams.x, 1) * _Wide * 2 * o.w;
                return o;
            }
            half4 frag() : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
