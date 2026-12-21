// Sand, rocks and the cave in the fish stage: the picture (laid twice at different sizes so it doesn't look tiled), soft
// changes of shade over a distance, rippling sunlight, and weed growing on top of the rocks.
Shader "Spork/SeaGround"
{
    Properties
    {
        [MainTexture] _BaseMap ("Picture", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Weed ("Weed on top", Range(0, 1)) = 0
        _WeedColor ("Weed", Color) = (0.32, 0.55, 0.3, 1)
        _WeedColor2 ("Weed, other", Color) = (0.62, 0.32, 0.5, 1)
        _Sand ("Sand (ripples, sparkle)", Range(0, 1)) = 0
        _Blend ("How much the second picture shows", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _WeedColor, _WeedColor2;
            half _Weed, _Sand, _Blend;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Sea.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(v.n);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.n);
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float2 turned = float2(i.uv.x * 0.83 - i.uv.y * 0.56, i.uv.x * 0.56 + i.uv.y * 0.83) * 0.37;
                half3 c2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, turned).rgb;
                c = lerp(c, c2, _Blend * smoothstep(0.3, 0.7, SeaNoise(i.world.xz * 0.23)));
                c *= _BaseColor.rgb;
                float wide = SeaCloud(i.world.xz * 0.055 + 11);
                if (_Sand <= 0) c *= 0.82 + 0.36 * SeaCloud(i.world.xz * 0.6 + i.world.y * 0.2);
                if (_Sand > 0)
                {
                    // Pale crests and cooler, darker hollows.
                    c *= lerp(half3(0.74, 0.8, 0.86), half3(1.1, 1.05, 0.98), smoothstep(0.28, 0.72, wide));
                    float2 q = i.world.xz;
                    q.x += (SeaNoise(q * 0.35) - 0.5) * 3;
                    float slope = cos((q.y + q.x * 0.35) * 3.4 + SeaNoise(q * 0.5) * 6);
                    float near = saturate(1.3 - distance(i.world, _WorldSpaceCameraPos) * 0.03);
                    n = normalize(n + float3(0.06, 0, 0.17) * slope * near * _Sand);
                    // Wet sand along the water's edge is darker.
                    c *= lerp(1, 0.78, smoothstep(0.35, 0.1, abs(i.world.y - _SporkSea.y)) * step(_SporkSea.y, i.world.y + 0.02));
                }
                if (_Weed > 0)
                {
                    float patchy = SeaCloud(i.world.xz * 0.5 + i.world.y * 0.3);
                    float grow = smoothstep(0.25, 0.75, n.y + (patchy - 0.5) * 1.5) * _Weed;
                    half3 weed = lerp(_WeedColor.rgb, _WeedColor2.rgb, smoothstep(0.42, 0.62, wide)) * (0.7 + 0.6 * SeaNoise(i.world.xz * 5 + i.world.y * 5));
                    c = lerp(c, weed, grow * 0.72);
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float nl = dot(n, sun.direction);
                half wrap = saturate((nl + 0.15) / 1.15);
                half shade = lerp(1, sun.shadowAttenuation, saturate(nl * 4 + 0.5));
                half3 lit = c * (SampleSH(n) + sun.color * wrap * shade * 0.95);
                lit += SeaSun(i.world, n, sun.color) * c * (0.35 + 0.65 * shade) * 1.25;
                return half4(MixFog(lit, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(float4 pos : POSITION, float3 nrm : NORMAL) : SV_POSITION
            {
                float4 p = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(pos.xyz), TransformObjectToWorldNormal(nrm), _LightDirection));
                #if UNITY_REVERSED_Z
                    p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return p;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 pos : SV_POSITION; float3 n : TEXCOORD0; };
            V vert(float4 pos : POSITION, float3 nrm : NORMAL) { V o; o.pos = TransformObjectToHClip(pos.xyz); o.n = TransformObjectToWorldNormal(nrm); return o; }
            half4 frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
}
