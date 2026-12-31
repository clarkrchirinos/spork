// Corals, sponges, clams, starfish and pebbles: painted by corner (COLOR rgb), covered in little polyps up close, soft in the
// light and darker at the foot. TEXCOORD0.w = how much it shines, TEXCOORD1 = the place on the thing itself.
Shader "Spork/SeaCoral"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Polyps ("Polyps", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Polyps;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Sea.hlsl"
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; half4 color : COLOR; float4 skin : TEXCOORD0; float4 rest : TEXCOORD1; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; half4 color : COLOR; float4 rest : TEXCOORD2; float fog : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(v.n);
                o.color = half4(v.color.rgb * _BaseColor.rgb, v.skin.w);
                o.rest = float4(v.rest.xyz, v.rest.w);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 v = _WorldSpaceCameraPos - i.world;
                float far = length(v);
                v /= far;
                half3 c = i.color.rgb;
                half shine = i.color.a;
                // Little knobs all over (none on shiny things: shells, spines and wet stones).
                float near = saturate(1.4 - far * 0.07) * _Polyps * step(shine, 0.4);
                float3 p = i.rest.xyz * 23, cell = floor(p), at = p - cell - 0.5;
                float own = SeaHash(cell.xz + cell.y * 7.3);
                at += (float3(own, frac(own * 7.1), frac(own * 13.7)) - 0.5) * 0.5;
                float knob = 1 - smoothstep(0.12, 0.42, length(at));
                n = normalize(n + at * knob * 1.1 * near);
                c *= 1 + (knob - 0.35) * 0.34 * near;
                c *= 0.8 + 0.4 * SeaNoise3(i.rest.xyz * 3.1 + 4);
                // Little light gets in between the things at the foot.
                c *= lerp(0.55, 1, smoothstep(0, 0.24, i.rest.y));
                Light sun = SurfaceSun(i.world);
                sun.color *= SeaDaylight(i.world);
                float nl = dot(n, sun.direction);
                half wrap = saturate((nl + 0.35) / 1.35), shade = lerp(1, sun.shadowAttenuation, saturate(nl * 4 + 0.6));
                half deep = _SporkSea.x > 0 ? SeaDeepness(i.world.y) : 1;
                half2 grain = RealMapWorld(REAL_STONE, i.world, normalize(i.n), 0.7, 0.35 * step(shine, 0.4), n);
                c *= lerp(1, 0.75 + 0.5 * grain.y, step(shine, 0.4));
                Real s = RealSurface(c, n, i.world, i.pos.xy, lerp(0.66, 0.18, saturate(shine)));
                s.wrap = 0.3;
                s.thin = 0.08;
                sun.color *= deep;
                half3 lit = RealLight(s, sun, shade);

                // Light shines through its thin edges.
                half edge = pow(1 - saturate(dot(n, v)), 3);
                lit += c * edge * (0.25 + 0.55 * shade * saturate(nl + 0.6)) * sun.color * 0.8;
                lit += SeaSun(i.world, n, sun.color) * c * (0.3 + 0.7 * shade) * 1.7;
                return half4(RealAir(lit, i.world, i.fog), 1);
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
