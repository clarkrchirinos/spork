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
            #include "FireLight.hlsl"
            #include "Sea.hlsl"
            struct V { float4 pos : SV_POSITION; };
            V vert(uint id : SV_VertexID) { V o; o.pos = GetFullScreenTriangleVertexPosition(id); return o; }
            half4 frag(V i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.pos);
                float raw = SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r;
                float3 to = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
                float far = length(to);
                if (_SporkAir.x <= 0 || far < 1e-4) return 0;
                float3 way = to / far;
                Light sun = GetMainLight();
                float c = dot(way, sun.direction);
                // Mist throws light mostly onward: bright toward the sun, faint away from it.
                float toward = 0.16 + 0.5 * pow(saturate(c * 0.5 + 0.5), 5) + 1.1 * pow(saturate(c), 24);
                const int steps = 14;
                float reach = min(far, 60), jump = RealDither(i.pos.xy), all = 0;
                for (int k = 0; k < steps; k++)
                {
                    float a = (k + jump) / steps;
                    float3 p = _WorldSpaceCameraPos + way * reach * a * a;
                    float layer = exp(-max(0, p.y - _SporkAir.w) / max(0.1, _SporkAir.z * 0.44));
                    float bank = SeaNoise(p.xz * 0.095 - _Time.y * float2(0.035, 0.014));
                    all += MainLightRealtimeShadow(TransformWorldToShadowCoord(p)) * layer * (0.62 + 0.86 * bank) * 2 * a;
                }
                // Light caught in smoke close to the fire. Stop at the first opaque surface.
                float3 toFire = _SporkFireAt.xyz - _WorldSpaceCameraPos;
                float along = clamp(dot(toFire, way), 0, far);
                float3 off = toFire - along * way;
                half glow = exp(-dot(off, off) * 0.41) * saturate(along * 0.4);
                half3 shafts = sun.color * toward * all / steps * reach * 0.0082 * _SporkAir.x;
                return half4(shafts + _SporkFireColor.rgb * glow * 0.13, 0);
            }
            ENDHLSL
        }
    }
}
