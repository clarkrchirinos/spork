// The little meadow of the creature and gun makers: ground, grass, leafy trees, flowers and stones that sway a little in the
// wind and throw shadows. COLOR rgb = colour, a = how much that point sways (0 at the root).
Shader "Spork/Meadow"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Sway ("Sway (m)", Float) = 0.5
        _Ground ("1: it is the ground (mottled); 0: things that grow on it", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #pragma editor_sync_compilation
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Sea.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Sway, _Ground;
        CBUFFER_END
        float3 Blown(float3 pos, float much)
        {
            float3 w = TransformObjectToWorld(pos);
            float t = _Time.y, gust = SeaNoise(w.xz * 0.12 - t * 0.5);
            float2 push = float2(gust * 0.9 + 0.22 * sin(t * 2.3 + w.x * 1.1 + w.z * 0.7), 0.3 * gust + 0.18 * sin(t * 1.9 + w.z * 1.3));
            w.xz += push * much * _Sway;
            return w;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Real.hlsl"
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; half4 color : COLOR; float fog : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = Blown(v.pos.xyz, v.color.a);
                o.pos = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(v.n);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n);
                // Leaves and blades are thin: some of the light comes through, and both sides look alike.
                half thin = step(0.001, i.color.a) * (1 - _Ground);
                if (!front && _Ground < 0.5 && thin < 0.5) n = -n;
                half3 c = i.color.rgb * _BaseColor.rgb;
                if (_Ground > 0.5)
                {
                    float2 p = i.world.xz;
                    float close = saturate(1 - distance(i.world, _WorldSpaceCameraPos) / 16);
                    c *= 0.78 + 0.3 * SeaCloud(p * 0.35) + 0.2 * SeaNoise(p * 6.5) + 0.16 * (SeaNoise(p * 27) - 0.4) * close;
                    c = lerp(c, c * half3(0.86, 0.95, 1.12), smoothstep(0.4, 0.75, SeaNoise(p * 0.13 + 7)));
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half rough = lerp(0.8, 0.55, thin);
                if (_Ground > 0.5) { half2 k = RealMapWorld(REAL_EARTH, i.world, n, 2.4, 0.6, n); c *= 0.72 + 0.56 * k.y; rough = 0.9; }
                Real s = RealSurface(c, normalize(lerp(n, float3(n.x * 0.5, 0.9, n.z * 0.5), thin)), i.world, i.pos.xy, rough);
                s.thin = thin * 0.7;
                s.wrap = thin * 0.4;
                s.coat = lerp(1, 0.5, thin);
                return half4(RealAir(RealLight(s, sun, sun.shadowAttenuation), i.world, i.fog), 1);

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
            float4 vert(float4 pos : POSITION, float3 n : NORMAL, half4 color : COLOR) : SV_POSITION
            {
                float4 p = TransformWorldToHClip(ApplyShadowBias(Blown(pos.xyz, color.a), TransformObjectToWorldNormal(n), _LightDirection));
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
            float4 vert(float4 pos : POSITION, half4 color : COLOR) : SV_POSITION { return TransformWorldToHClip(Blown(pos.xyz, color.a)); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
