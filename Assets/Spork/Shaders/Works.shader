// Whole streets, vehicles and flags of the modern war stage: many pieces in one mesh (see Works.cs). In each corner: its colour
// (alpha 0: a window or a lamp, lit at night), what it is made of (TEXCOORD0 x, as in Craft.shader), and how much it waves (y).
Shader "Spork/Works"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
        CBUFFER_END
        // Cloth swings to and fro, as much as its scale is big.
        float3 WorksPlace(float3 p, float wave)
        {
            if (wave > 0) p.z += wave * (sin(_Time.y * 3.1 - p.x * 1.7) * 0.6 + sin(_Time.y * 4.7 - p.x * 2.9 + p.y) * 0.25);
            return p;
        }
        ENDHLSL

        Pass
        {
            Name "Works"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Land.hlsl"
            #include "FireLight.hlsl"
            #include "Space.hlsl"
            struct A { float4 pos : POSITION; float3 normal : NORMAL; half4 color : COLOR; float2 kind : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; half4 color : COLOR; float3 own : TEXCOORD2; float3 ownNormal : TEXCOORD3; float3 more : TEXCOORD4; };
            V vert(A a)
            {
                V o;
                float3 p = WorksPlace(a.pos.xyz, a.kind.y);
                o.world = TransformObjectToWorld(p);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(a.normal);
                o.color = a.color;
                o.own = a.pos.xyz;
                o.ownNormal = a.normal;
                o.more = float3(a.kind, ComputeFogFactor(o.pos.z));
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.normal), w = i.world, m = normalize(i.ownNormal);
                float far = distance(w, _WorldSpaceCameraPos), near = saturate(1.3 - far / 90);
                half3 c = i.color.rgb * _BaseColor.rgb;
                int kind = (int)(i.more.x + 0.5);
                // Wood 1, reeds 2, cloth 3, stone 4, iron 7, anything else painted.
                half rough = kind == 7 ? 0.36 : kind == 4 ? 0.78 : kind == 3 || kind == 2 ? 0.88 : kind == 1 ? 0.64 : 0.5, metal = kind == 7 ? 0.9 : 0;
                int map = kind == 1 ? REAL_WOOD : kind == 2 ? REAL_STRAW : kind == 3 ? REAL_CLOTH : kind == 4 ? REAL_STONE : kind == 7 ? REAL_METAL : REAL_STONE;
                if (far < 130)
                {
                    float3x3 turned = (float3x3)GetObjectToWorldMatrix();
                    half2 k = RealMap(map, i.own, m, kind == 2 ? 1.6 : 2.1, (kind == 0 ? 0.3 : 0.75) * near, turned / max(length(turned._m00_m10_m20), 1e-4), n);
                    c *= lerp(1, 0.72 + 0.56 * k.y, near * (kind == 0 ? 0.4 : 1));
                    rough = saturate(rough + (k.x - 0.5) * 0.35 * near);
                }
                // Not two walls or roofs are quite the same shade, and all are dirtier near the ground.
                c *= 0.88 + 0.24 * SpaceNoise(w * 0.35 + 7) + (SpaceNoise(w * 2.7) - 0.5) * 0.14 * near;
                if (_SporkLand.w > 0.5 && i.more.y <= 0)
                {
                    float above = w.y - LandHeight(w.xz);
                    if (above > -1.2) c *= lerp(half3(0.62, 0.52, 0.47), 1, smoothstep(-0.05, 0.9, above));
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(w));
                Real s = RealSurface(kind == 7 ? saturate(c * 1.25 + 0.06) : c, n, w, i.pos.xy, rough);
                s.metal = metal;
                s.wrap = kind == 3 ? 0.25 : 0;
                s.lamps = FireLight(w, n);
                half3 o = RealLight(s, sun, sun.shadowAttenuation * sun.distanceAttenuation * LandClouds(w.xz));
                o += (1 - i.color.a) * c * _SporkSunTo.w * 3.2;
                return half4(RealAir(o, w, i.more.z), 1);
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
            float4 vert(float4 pos : POSITION, float3 nrm : NORMAL, float2 kind : TEXCOORD0) : SV_POSITION
            {
                float4 p = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(WorksPlace(pos.xyz, kind.y)), TransformObjectToWorldNormal(nrm), _LightDirection));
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
            float4 vert(float4 pos : POSITION, float2 kind : TEXCOORD0) : SV_POSITION { return TransformObjectToHClip(WorksPlace(pos.xyz, kind.y)); }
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
            V vert(float4 pos : POSITION, float3 nrm : NORMAL, float2 kind : TEXCOORD0) { V o; o.pos = TransformObjectToHClip(WorksPlace(pos.xyz, kind.y)); o.n = TransformObjectToWorldNormal(nrm); return o; }
            half4 frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
        // How it moves, for the smoothing over time and the blur.
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ColorMask RG
            HLSLPROGRAM
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }
}
