// Sea grass, fans and anemone arms: soft two-sided leaves that sway in the water. COLOR rgb = colour, a = how much that
// point sways (0 at the root).
Shader "Spork/SeaPlant"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Sway ("Sway (m)", Float) = 0.28
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Sea.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Sway;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; half4 color : COLOR; float fog : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.pos.xyz);
                float t = _Time.y, k = v.color.a * _Sway;
                float2 push = float2(sin(t * 1.1 + w.x * 0.45 + w.z * 0.3) + 0.4 * sin(t * 2.3 + w.z * 1.7), cos(t * 0.9 + w.z * 0.5) * 0.7 + 0.3 * sin(t * 2 + w.x * 2.1));
                w.xz += push * k;
                w.y -= dot(push, push) * k * 0.12;
                o.world = w;
                o.pos = TransformWorldToHClip(w);
                o.n = TransformObjectToWorldNormal(v.n);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.n);
                Light sun = SurfaceSun(i.world);
                sun.color *= SeaDaylight(i.world);
                float nl = dot(n, sun.direction);
                // Thin leaves glow when the light is behind them.
                half through = saturate(abs(nl) * 0.75 + 0.3);
                half3 c = i.color.rgb * _BaseColor.rgb * (0.62 + 0.5 * saturate(i.color.a));
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                Real s = RealSurface(c, dot(n, v) < 0 ? -n : n, i.world, i.pos.xy, 0.38);
                s.thin = 0.9;
                s.wrap = 0.5;
                s.lamps = sun.color * through * 0.22;
                half3 lit = RealLight(s, sun, lerp(0.45, 1, sun.shadowAttenuation));

                lit += SeaSun(i.world, float3(0, 1, 0), sun.color) * c * 0.9;
                return half4(RealAir(lit, i.world, i.fog), 1);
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
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Sway;
            CBUFFER_END
            float4 vert(float4 pos : POSITION, half4 color : COLOR) : SV_POSITION
            {
                float3 w = TransformObjectToWorld(pos.xyz);
                float t = _Time.y, k = color.a * _Sway;
                float2 push = float2(sin(t * 1.1 + w.x * 0.45 + w.z * 0.3) + 0.4 * sin(t * 2.3 + w.z * 1.7), cos(t * 0.9 + w.z * 0.5) * 0.7 + 0.3 * sin(t * 2 + w.x * 2.1));
                w.xz += push * k;
                w.y -= dot(push, push) * k * 0.12;
                return TransformWorldToHClip(w);
            }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
