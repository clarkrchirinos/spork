// The air round a planet, seen past its edge: brightest toward its sun, red where the day ends. Drawn on a mesh bigger than the planet.
Shader "Spork/GlobeAir"
{
    Properties
    {
        _Air ("Air (alpha: how much)", Color) = (1, 0.5, 0.78, 1)
        _Big ("Radius", Float) = 1
        _Room ("How far it reaches (of the radius)", Float) = 0.4
        _Light ("Toward its sun", Vector) = (0, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            Cull Front
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Globe.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Air;
                float4 _Light;
                float _Big, _Room;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            V vert(float4 pos : POSITION) { V o; o.world = TransformObjectToWorld(pos.xyz); o.pos = TransformWorldToHClip(o.world); return o; }
            half4 frag(V i, out float depth : SV_Depth) : SV_Target
            {
                float3 way, mid;
                GlobeSight(i.world, way, mid);
                // Where the line of sight comes nearest to the ground.
                float along = max(dot(mid, way), 0);
                float3 off = way * along - mid;
                float r = length(off) / _Big, out_ = (r - 1) / _Room;
                // (Never before the ship, which is near.)
                depth = GlobeDepth(way * max(along, 260));
                clip(1 - out_);
                out_ = saturate(out_);
                float3 L = normalize(_Light.xyz), n = off / max(length(off), 1e-4);
                float nl = dot(n, L), face = smoothstep(-0.45, 0.75, nl), k = 1 - out_;
                half3 c = lerp(half3(1.1, 0.5, 0.3) * _Air.rgb + 0.05, _Air.rgb, smoothstep(-0.25, 0.3, nl));
                float much = (exp(-out_ * 7) * 0.8 + exp(-out_ * 2.6) * 0.26) * k * k * face * _Air.a * saturate((r - 0.96) * 25);
                c *= much;
                return half4(c, saturate(dot(c, half3(0.3, 0.4, 0.3))) * 0.6);
            }
            ENDHLSL
        }
    }
}
