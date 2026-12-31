// A big, blurry, slowly wobbling shape: the out-of-focus life and light of the ocean below the cell.
Shader "Spork/SoftBlob"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (0, 0.1, 0.15, 0.5)
        _Softness ("Softness", Range(0.05, 1)) = 0.75
        _Wobble ("Wobble", Range(0, 1)) = 0.6
        _Phase ("Phase", Float) = 0
        // 0 = a plain soft shape, 1 = a cell far out of focus, 2 = a drifting strand of beads
        _Ghost ("Out-of-focus life", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SoftBlob"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Pool.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Softness;
                half _Wobble;
                float _Phase;
                half _Ghost;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float ang = atan2(p.y, p.x);
                float t = _Time.y * 0.35 + _Phase;
                float r = length(p) * (1.0 + (sin(ang * 3.0 + t) * 0.07 + sin(ang * 5.0 - t * 1.3) * 0.04) * _Wobble);
                half a = 1.0 - smoothstep(1.0 - _Softness, 1.0, r);
                a = a * a * (3.0 - 2.0 * a);
                if (_Ghost > 0.5 && _Ghost < 1.5)
                {
                    // A pale ring for its wall, a nucleus and a few specks inside.
                    float ring = smoothstep(0.5, 0.74, r) * (1.0 - smoothstep(0.76, 0.98, r));
                    float2 m = float2(sin(_Phase * 3.0), cos(_Phase * 5.0)) * 0.22;
                    float core = 1.0 - smoothstep(0.1, 0.36, length(p - m));
                    float speck = 1.0 - smoothstep(0.03, 0.17, length(p + m * 1.6));
                    a = (1.0 - smoothstep(0.7, 0.96, r)) * 0.3 + ring * 0.75 + core * 0.5 + speck * 0.35;
                }
                else if (_Ghost > 1.5)
                {
                    // Beads along a slow wave, thinning at both ends.
                    float y = p.y - sin(p.x * 3.2 + t) * 0.35;
                    float bead = (frac(p.x * 4.5 + _Phase) - 0.5) / 4.5;
                    float size = 0.15 * (1.0 - p.x * p.x);
                    a = (1.0 - smoothstep(size * 0.35, size + 0.015, length(float2(bead, y)))) * smoothstep(1.0, 0.75, abs(p.x));
                }
                half3 c = MixFog(_BaseColor.rgb, i.fog);
                #if defined(FOG_EXP2)
                    c *= PoolLight(i.positionCS.xy);
                #endif
                return half4(c, a * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
