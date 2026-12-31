// The deep water under the cell: soft clouds of light and shade at two depths and a faint web of sunlight, all sliding
// past at different speeds as the camera moves.
Shader "Spork/SeaDeep"
{
    Properties
    {
        _Water ("Water", Color) = (0.07, 0.36, 0.5, 1)
        _Dark ("Shade", Color) = (0.01, 0.14, 0.22, 1)
        _Light ("Light", Color) = (0.45, 0.82, 0.88, 1)
        _Glow ("How light it is", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Background+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Sea.hlsl"
            #include "Pool.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Water, _Dark, _Light;
                half _Glow;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings vert(float4 p : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p.xyz);
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 cam = _WorldSpaceCameraPos.xz;
                float2 far = i.world.xz * 0.045 + 40, near = (i.world.xz - cam * 0.45) * 0.075;
                float a = SeaCloud(far + float2(SeaCloud(far * 1.4 + t * 0.012), SeaCloud(far * 1.4 + 9 - t * 0.01)) * 1.1);
                float b = SeaCloud(near + float2(SeaNoise(near * 1.3 - t * 0.02), SeaNoise(near * 1.3 + 23 + t * 0.017)) * 1.2);
                half3 c = lerp(_Dark.rgb * 1.25, _Water.rgb, smoothstep(0.12, 0.66, a));
                c = lerp(c, lerp(_Water.rgb, _Light.rgb, 0.24), smoothstep(0.45, 0.9, a) * 0.85 * _Glow);
                // Two layers drift past the swimmer at different rates. Cool shadows give the far layer depth.
                half light = smoothstep(0.22, 0.77, a * 0.72 + b * 0.28);
                c *= lerp(half3(0.54, 0.69, 0.92), half3(1.03, 1.22, 1.09), light);
                c *= lerp(0.78, 1.16, b);
                // Sunlight shimmering a long way down, only in the lighter parts.
                float web = SeaWeb(i.world.xz * 0.16, t * 0.5) * 0.7 + SeaWeb(i.world.xz * 0.09 + 13, t * 0.35) * 0.6;
                float edge = SeaWeb(near * 3.2 + float2(7.1, 23.4), t * 0.36);
                c += _Light.rgb * (web * 0.13 + edge * web * 0.21) * light * _Glow;
                c += _Water.rgb * half3(0.38, 0.66, 0.81) * edge * smoothstep(0.4, 0.8, b) * 0.17;
                return half4(c * PoolLight(i.pos.xy), 1);
            }
            ENDHLSL
        }
    }
}
