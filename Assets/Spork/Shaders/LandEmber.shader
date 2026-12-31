// A rock that fell from the sky: dark burnt stone, with cracks that glow while it is hot.
Shader "Spork/LandEmber"
{
    Properties
    {
        _Heat ("How hot it still is", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "FireLight.hlsl"
            #include "Space.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Heat;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; float3 own : TEXCOORD2; float fog : TEXCOORD3; };
            V vert(float4 p : POSITION, float3 n : NORMAL)
            {
                V o;
                o.world = TransformObjectToWorld(p.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(n);
                o.own = p.xyz;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 q = i.own * 3.1;
                float lumps = SpaceNoise(q * 2.3), fine = SpaceNoise(q * 7), crack = SpaceCracks(q * 0.62 + 2);
                float3 n = normalize(normalize(i.n) + (float3(SpaceNoise(q * 3), SpaceNoise(q * 3 + 20), SpaceNoise(q * 3 + 40)) - 0.5) * 0.9);
                half3 c = lerp(half3(0.04, 0.034, 0.04), half3(0.15, 0.125, 0.135), lumps * 0.7 + fine * 0.3);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 light = sun.color * saturate(dot(n, sun.direction)) * sun.shadowAttenuation + RealAround(n) + FireLight(i.world, n);
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half3 o = c * light + sun.color * pow(saturate(dot(n, normalize(sun.direction + v))), 22) * 0.12;
                // The cracks cool last.
                half open = smoothstep(0.13, 0.02, crack), all = smoothstep(0.45, 1, _Heat) * (0.35 + 0.65 * lumps);
                half beat = 0.85 + 0.15 * sin(_Time.y * 2.3 + lumps * 9);
                o += (half3(2.6, 0.72, 0.12) * open * saturate(_Heat * 1.6) + half3(1.7, 0.32, 0.04) * all * 0.55) * beat;
                return half4(RealAir(o, i.world, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
