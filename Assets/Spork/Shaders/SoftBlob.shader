// A big, blurry, slowly wobbling shape: the out-of-focus life and light of the ocean below the cell.
Shader "Spork/SoftBlob"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (0, 0.1, 0.15, 0.5)
        _Softness ("Softness", Range(0.05, 1)) = 0.75
        _Wobble ("Wobble", Range(0, 1)) = 0.6
        _Phase ("Phase", Float) = 0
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

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Softness;
                half _Wobble;
                float _Phase;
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
                half3 c = MixFog(_BaseColor.rgb, i.fog);
                return half4(c, a * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
