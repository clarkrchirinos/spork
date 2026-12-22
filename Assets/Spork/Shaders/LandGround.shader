// The creature stage's ground: lit like the rest of the world, but its colour comes from each corner of the ground
// mesh, so neighbouring colours fade smoothly into each other instead of meeting in blocky steps.
Shader "Spork/LandGround"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        // 0 = matt (the ground). Above 0 = shiny like the other parts (the joined trees, rocks and grass).
        _Smoothness ("Shine", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "LandGround"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FireLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float fog : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color * _BaseColor;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                if (_Smoothness > 0)
                {
                    InputData input = (InputData)0;
                    input.positionWS = i.positionWS;
                    input.positionCS = i.positionCS;
                    input.normalWS = n;
                    input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                    input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                    input.bakedGI = SampleSH(n);
                    input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    input.shadowMask = half4(1, 1, 1, 1);
                    half4 shiny = UniversalFragmentPBR(input, i.color.rgb, 0, half3(0, 0, 0), _Smoothness, 1, half3(0, 0, 0), 1);
                    return half4(MixFog(shiny.rgb + i.color.rgb * FireLight(i.positionWS, n), i.fog), 1);
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 lit = sun.color * saturate(dot(n, sun.direction)) * sun.shadowAttenuation * sun.distanceAttenuation;
                half3 c = i.color.rgb * (lit + SampleSH(n) + FireLight(i.positionWS, n));
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
