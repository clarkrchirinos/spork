// Sunlight hanging in the air: over the whole screen, a short walk from the eye to whatever is there, adding up where the sun
// gets to and where a tree, a roof or a hill keeps it out.
Shader "Spork/SunBeams"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+400" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            struct V { float4 pos : SV_POSITION; };
            V vert(uint id : SV_VertexID) { V o; o.pos = GetFullScreenTriangleVertexPosition(id); return o; }
            half4 frag(V i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.pos);
                float raw = SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r;
                float3 to = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
                float far = length(to);
                float3 way = to / far;
                Light sun = GetMainLight();
                float c = dot(way, sun.direction);
                // Mist throws light mostly onward: bright toward the sun, faint away from it.
                float toward = 0.16 + 0.5 * pow(saturate(c * 0.5 + 0.5), 5) + 1.1 * pow(saturate(c), 24);
                const int steps = 10;
                float reach = min(far, 60), jump = RealDither(i.pos.xy), all = 0;
                for (int k = 0; k < steps; k++)
                {
                    float a = (k + jump) / steps;
                    float3 p = _WorldSpaceCameraPos + way * reach * a * a;
                    all += MainLightRealtimeShadow(TransformWorldToShadowCoord(p)) * exp(-max(0, p.y - _SporkAir.w) / (_SporkAir.z * 0.5)) * 2 * a;
                }
                return half4(sun.color * toward * all / steps * reach * 0.0065 * _SporkAir.x, 0);
            }
            ENDHLSL
        }
    }
}
