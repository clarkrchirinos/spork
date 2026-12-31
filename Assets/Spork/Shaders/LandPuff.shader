// Small soft clouds: dust, smoke, spray, sparks (see Puffs.cs). COLOR = colour and strength; TEXCOORD0 xy = the card, z = its own
// random number, w = how much it shines by itself.
Shader "Spork/LandPuff"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            struct Varyings { float4 pos : SV_POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; half3 light : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings vert(float4 p : POSITION, half4 color : COLOR, float4 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(p.xyz);
                o.color = color;
                o.uv = uv;
                o.light = lerp(SampleSH(float3(0, 1, 0)) + GetMainLight().color * 0.5, 1, uv.w);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 q = i.uv.xy;
                float r = length(q), n = SeaCloud(q * 1.6 + i.uv.z * 40);
                float wisp = SeaNoise(q * 5.7 + n * 1.6 + i.uv.z * 21 + _Time.y * float2(0.22, -0.6));
                float soft = smoothstep(1, 0.25, r + ((n - 0.5) * 0.81 + (wisp - 0.5) * 0.23) * (1 - i.uv.w));
                half3 c = i.color.rgb * i.light * lerp(0.82 + 0.3 * (q.y * 0.5 + 0.5), 1, i.uv.w);
                return half4(MixFog(c, i.fog), soft * i.color.a);
            }
            ENDHLSL
        }
    }
}
