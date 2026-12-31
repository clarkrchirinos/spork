// Deep space: soft coloured clouds along a slanting band, dark dust in front of them, and countless faint stars.
Shader "Spork/SpaceSky"
{
    Properties
    {
        _Deep ("Dark", Color) = (0.03, 0.025, 0.09, 1)
        _One ("Clouds", Color) = (0.42, 0.14, 0.55, 1)
        _Two ("Other clouds", Color) = (0.08, 0.36, 0.5, 1)
        _Three ("Brightest", Color) = (0.95, 0.45, 0.6, 1)
        _Strength ("Clouds' strength", Range(0, 2)) = 1
        _Shift ("Another part of the sky", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Space.hlsl"
            half4 _Deep, _One, _Two, _Three;
            float _Strength;
            float4 _Shift;
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.pos = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 e = d;
                d += _Shift.xyz;
                float3 w = float3(SpaceCloud(d * 2.4 + 4, 3), SpaceCloud(d * 2.4 + 17, 3), SpaceCloud(d * 2.4 + 29, 3)) - 0.45;
                // The band runs from low on the left to high on the right.
                float band = dot(e, normalize(float3(-0.42 + frac(_Shift.x * 3.7) - frac(_Shift.x) * 0.4, 0.9, 0.08 + frac(_Shift.y * 2.3) - frac(_Shift.y)))) - 0.03 + w.y * 0.5;
                float in_ = exp(-band * band * 11);
                float a = SpaceCloud(d * 3.2 + w * 2.6, 5), b = SpaceCloud(d * 2.7 + 40 + w * 2.2, 5), dark = SpaceCloud(d * 5 + 70 + w * 3, 5);
                half3 c = _Deep.rgb * (0.5 + 0.9 * in_);
                c += _One.rgb * smoothstep(0.32, 0.8, a) * (0.25 + in_) * 0.6 * _Strength;
                c += _Two.rgb * smoothstep(0.4, 0.8, b) * (0.35 + in_) * 0.55 * _Strength;
                c += _Three.rgb * smoothstep(0.52, 0.85, a) * smoothstep(0.35, 0.7, b) * in_ * 0.8 * _Strength;
                // Threads of brighter gas, lit from within where the clouds are thickest.
                float thread = 1 - abs(SpaceCloud(d * 6.5 + w * 4 + 11, 5) * 2 - 0.92) * 5;
                c *= 1 + 1.5 * saturate(thread) * in_;
                c = c * (0.55 + 2.6 * smoothstep(0.02, 0.4, dot(c, 0.33)));
                c *= 1 - 0.86 * smoothstep(0.44, 0.6, dark) * in_;
                // Faint stars, thicker in the band.
                for (int k = 0; k < 2; k++)
                {
                    float3 p = e * (k == 0 ? 170 : 310), id = floor(p), f = p - id - 0.5;
                    float h = SpaceHash(id + k * 57);
                    float on = step(0.982 - in_ * 0.03, h);
                    float3 off = float3(SpaceHash(id + 3), SpaceHash(id + 5), SpaceHash(id + 9)) * 0.5 - 0.25;
                    float s = smoothstep(0.26, 0, length(f - off)) * on;
                    c += lerp(half3(0.6, 0.75, 1), half3(1, 0.8, 0.7), SpaceHash(id + 21)) * s * (k == 0 ? 1.5 : 0.6);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
