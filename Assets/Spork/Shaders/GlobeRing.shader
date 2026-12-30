// A planet's ring: many fine bands of ice and dust with a dark gap, crumbs when one is near, and the planet's shadow on it.
Shader "Spork/GlobeRing"
{
    Properties
    {
        _A ("Color", Color) = (0.9, 0.8, 0.7, 1)
        _B ("Second color", Color) = (0.7, 0.75, 0.9, 1)
        _Big ("The planet's radius", Float) = 1
        _From ("Begins at (of the radius)", Float) = 1.4
        _To ("Ends at", Float) = 2.4
        _Light ("Toward its sun", Vector) = (0, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Space.hlsl"
            #include "Globe.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _A, _B;
                float4 _Light;
                float _Big, _From, _To;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 own : TEXCOORD1; };
            V vert(float4 pos : POSITION) { V o; o.own = pos.xyz; o.world = TransformObjectToWorld(pos.xyz); o.pos = TransformWorldToHClip(o.world); return o; }
            half4 frag(V i) : SV_Target
            {
                float d = length(i.own.xz), k = (d - _From) / (_To - _From), wide = fwidth(k);
                float fine = saturate(1.5 - wide * 90), finest = saturate(1.5 - wide * 420);
                float band = 0.45 + 0.75 * SpaceNoise(float3(k * 13, 0.5, 0)) * (0.75 + 0.5 * lerp(0.5, SpaceNoise(float3(k * 48, 7.5, 0)), fine));
                band *= lerp(1, 0.7 + 0.6 * SpaceNoise(float3(k * 230, 3.5, 0)), finest);
                float gap = saturate(abs(k - 0.58) * 26 - 0.4);
                float a = smoothstep(0, 0.05, k) * smoothstep(1, 0.94, k) * saturate(band) * lerp(0.08, 1, gap);
                // Crumbs of ice, from near.
                float3 to = i.world - _WorldSpaceCameraPos;
                float far = length(to), near = saturate(1.4 - far / 900);
                if (near > 0) a *= lerp(1, 0.35 + 1.1 * smoothstep(0.45, 0.8, SpaceNoise(i.own * _Big * 0.22)), near);
                half3 c = lerp(_A.rgb, _B.rgb, SpaceNoise(float3(k * 8, 3.5, 0)));
                float3 mid = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23) - i.world, L = normalize(_Light.xyz);
                float light = GlobeShade(mid, _Big, L);
                // Brighter with the sun behind it: ice lets light through.
                float through = pow(saturate(dot(to / far, L)), 5);
                c *= (0.95 + 1.3 * through) * light + 0.02;
                // (Flying right through it, it thins out.)
                return half4(c, a * 0.9 * saturate(far / 90 - 0.15));
            }
            ENDHLSL
        }
    }
}
