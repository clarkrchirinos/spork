// The foam a boat leaves behind it on the water (see Wakes.cs): two bright edges that run apart, and churned water between them.
// COLOR.a = how strong it is there; TEXCOORD0 x = across (-1..1), y = how fresh (1 at the boat, 0 at the end).
Shader "Spork/Wake"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Sea.hlsl"
            struct Varyings { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; half3 light : TEXCOORD1; float fog : TEXCOORD2; float2 at : TEXCOORD3; };
            Varyings vert(float4 p : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(p.xyz);
                o.pos = TransformWorldToHClip(w);
                o.color = color;
                o.uv = uv;
                o.at = w.xz;
                o.light = SampleSH(float3(0, 1, 0)) + GetMainLight().color * 0.5;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float x = abs(i.uv.x), fresh = i.uv.y;
                // Fine flecks in larger patches; the older, the fewer.
                float n = SeaCloud(i.at * 1.9) * 0.65 + SeaCloud(i.at * 0.55 + 7) * 0.35;
                float edge = smoothstep(0.45, 0.8, x) * smoothstep(1, 0.86, x), middle = smoothstep(1, 0.2, x) * fresh * fresh;
                float foam = saturate(edge + middle * 0.9);
                float a = foam * smoothstep(0.62 - 0.42 * fresh, 0.86 - 0.3 * fresh, n + foam * 0.16);
                // (A pale veil under the flecks.)
                a = saturate(a + foam * 0.16 * fresh);
                return half4(MixFog(i.color.rgb * i.light, i.fog), a * i.color.a);
            }
            ENDHLSL
        }
    }
}
