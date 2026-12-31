// Clouds one comes down through, and the sea of clouds on planets of storms.
//   _Cover 1: over the whole picture, streaming by while the ship dives (_Much: how thick, _Down: which way they stream).
//   _Cover 0: a sheet that lies in the valleys, soft where the ground comes out of it.
Shader "Spork/SiteClouds"
{
    Properties
    {
        _Cover ("Over the picture", Float) = 0
        _Pale ("Bright", Color) = (1, 1, 1, 1)
        _Dark ("Shaded", Color) = (0.6, 0.6, 0.7, 1)
        _Much ("How much", Range(0, 1)) = 1
        _Travel ("How far it has streamed", Float) = 0
        _Down ("Which way", Vector) = (0, 1, 0, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _Test ("Depth test", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+60" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest [_Test]
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Space.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Pale, _Dark;
                float4 _Down;
                float _Cover, _Much, _Travel, _Test;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float2 uv : TEXCOORD1; float fog : TEXCOORD2; };
            float Heap(float2 p) { return (SpaceCloud(float3(p * 0.021, _Time.y * 0.02), 4) - 0.47) * 15 + (SpaceBillow(float3(p * 0.075, _Time.y * 0.05)) - 0.5) * 3.4; }
            V vert(float4 p : POSITION, float2 uv : TEXCOORD0)
            {
                V o;
                o.uv = uv;
                o.world = TransformObjectToWorld(p.xyz);
                if (_Cover > 0.5) { o.pos = float4(p.xy * 2, 0.5, 1); o.fog = 0; return o; }
                o.world.y += Heap(o.world.xz);
                o.pos = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                if (_Cover > 0.5)
                {
                    float2 uv = (i.pos.xy / _ScreenParams.xy - 0.5) * float2(_ScreenParams.x / _ScreenParams.y, 1);
                    // Layers coming at you, each growing as it goes by.
                    float all = 0, light = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        float t = frac(_Travel * 0.5 + k * 0.25), round = floor(_Travel * 0.5 + k * 0.25);
                        float2 p = (uv - _Down.xy * 0.35) * lerp(5.5, 0.9, t) + round * 7.3 + k * 3.1;
                        float c = SpaceCloud(float3(p, k * 9.1), 5), a = smoothstep(0.62 - 0.42 * _Much, 0.78 - 0.3 * _Much, c) * smoothstep(0, 0.25, t) * smoothstep(1, 0.7, t);
                        float l = saturate((c - SpaceCloud(float3(p + float2(-0.12, -0.2), k * 9.1), 3)) * 2.2 + 0.6);
                        light = lerp(light, l, a);
                        all = max(all, a);
                    }
                    float whole = smoothstep(0.55, 0.95, _Much);
                    float soft = SpaceCloud(float3(uv * 1.6 + _Down.xy * _Travel * 0.5, _Travel * 0.4), 4);
                    light = lerp(light, light * 0.5 + soft * 0.6, whole);
                    half3 c = lerp(_Dark.rgb, _Pale.rgb, saturate(light));
                    return half4(c, saturate(max(all, whole)) * saturate(_Much * 3));
                }
                float2 p = i.world.xz;
                float e = 1.2, h = Heap(p);
                float3 n = normalize(float3(h - Heap(p + float2(e, 0)), e, h - Heap(p + float2(0, e))));
                Light sun = GetMainLight();
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half lit = saturate(dot(n, sun.direction) * 0.7 + 0.35);
                half3 c = _Pale.rgb * sun.color * lit * 1.2 + lerp(_Dark.rgb, _Pale.rgb, 0.4) * RealAround(n) * 0.9;
                c += sun.color * pow(saturate(dot(-v, sun.direction)), 8) * 0.4;
                float there = LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, GetNormalizedScreenSpaceUV(i.pos), 0).r, _ZBufferParams);
                half a = saturate((there - i.pos.w) / 4.5) * saturate(i.pos.w / 3);
                return half4(RealAir(c, i.world, i.fog), a * a * (3 - 2 * a) * 0.97);
            }
            ENDHLSL
        }
    }
}
