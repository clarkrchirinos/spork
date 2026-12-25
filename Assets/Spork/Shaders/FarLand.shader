// The other islands: far off on the horizon, pale with haze; and close by, small as toys, in the sailing story. Their colours are
// in the mesh; where its alpha is 0 there are lamps, which shine at night.
Shader "Spork/FarLand"
{
    Properties
    {
        _Tint ("Colour", Color) = (1, 1, 1, 1)
        _Haze ("How much haze", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Land.hlsl"
            #include "Space.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Haze;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; half4 color : COLOR; float3 own : TEXCOORD2; };
            V vert(A a)
            {
                V o;
                o.world = TransformObjectToWorld(a.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(a.normal);
                o.color = a.color;
                o.own = a.pos.xyz;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.normal);
                half3 c = i.color.rgb * _Tint.rgb * (_Haze > 0 ? 1 : 0.7) * (0.86 + 0.28 * SpaceNoise(i.own * 0.16));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half shade = _Haze > 0 ? 1 : sun.shadowAttenuation;
                half3 o = c * (sun.color * saturate((dot(n, sun.direction) + 0.25) / 1.25) * shade + RealAround(n));
                o = lerp(o, half3(2.2, 1.15, 0.42), (1 - i.color.a) * _SporkSunTo.w);
                // Paler near the water, where the haze lies.
                float high = saturate(i.world.y / 26);
                o = lerp(o, lerp(_SporkSkyLow.rgb, _SporkSkyMid.rgb, high * 0.7), _Haze * lerp(1.28, 0.86, high));
                return half4(o, 1);
            }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
