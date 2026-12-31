// What is behind everything in the fish stage. Under water: the fog's own colour level with the eye, lighter above with
// a glow where the sun is, darker below. Out of the water: a soft sky.
Shader "Spork/SeaSky"
{
    Properties
    {
        _Water ("Water", Color) = (0.11, 0.43, 0.52, 1)
        _Up ("Water above", Color) = (0.42, 0.8, 0.82, 1)
        _Down ("Water below", Color) = (0.03, 0.2, 0.3, 1)
        _Air ("Sky", Color) = (0.42, 0.7, 0.92, 1)
        _Haze ("Sky by the horizon", Color) = (0.82, 0.92, 0.95, 1)
        _Sun ("Toward the sun", Vector) = (0.4, 0.8, -0.3, 0)
        _Top ("The water's height", Float) = 0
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
            #include "Sea.hlsl"
            #include "Space.hlsl"
            half4 _Water, _Up, _Down, _Air, _Haze;
            float4 _Sun;
            float _Top;
            struct Varyings { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(float4 p : POSITION) { Varyings o; o.pos = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
            // How thick the clouds are at a place overhead.
            float Thick(float3 q) { return SpaceCloud(q * 0.7 + 4, 3) * 1.2 - 0.56 + (SpaceBillow(q * 2.1) - 0.5) * 0.26 + (SpaceBillow(q * 7 + 9) - 0.5) * 0.1; }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float sun = saturate(dot(d, normalize(_Sun.xyz)));
                if (_WorldSpaceCameraPos.y < _Top)
                {
                    half3 water = SeaMurk(_Water.rgb), c = lerp(water, _Up.rgb * lerp(1, SeaMurk(1), 0.5), smoothstep(0.02, 0.8, d.y));
                    c = lerp(c, water * 0.5, smoothstep(0, 0.6, -d.y));
                    return half4(c + _Up.rgb * pow(sun, 5) * 0.4, 1);
                }
                half3 c = lerp(_Haze.rgb, _Air.rgb * half3(0.62, 0.86, 1), smoothstep(-0.02, 0.24, d.y));
                c = lerp(c, _Air.rgb * half3(0.12, 0.38, 0.78), smoothstep(0.1, 0.8, d.y));
                // Heaped clouds: white where the sun gets to them, grey below.
                float3 sd = normalize(_Sun.xyz), q = float3(37.3, 91.7, 5) + float3(d.xz / (max(d.y, 0) + 0.16) * 0.8 + _Time.y * 0.006, _Time.y * 0.004);
                float k = Thick(q), over = smoothstep(0, 0.08, k) * smoothstep(0.02, 0.14, d.y);
                if (over > 0.001)
                {
                    float2 way = sd.xz / (sd.y + 0.35);
                    float shadow = max(0, Thick(q + float3(way * 0.12, 0))) + max(0, Thick(q + float3(way * 0.28, 0))) * 0.7;
                    c = lerp(c, lerp(half3(0.5, 0.58, 0.7), half3(1.35, 1.32, 1.26), saturate(exp(-shadow * 5) * 1.1)), over * 0.95);
                }
                return half4(c + half3(1, 0.9, 0.7) * (pow(sun, 60) * 0.5 + pow(sun, 900) * 2), 1);
            }
            ENDHLSL
        }
    }
}
