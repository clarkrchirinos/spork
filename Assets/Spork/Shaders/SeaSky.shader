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
            half4 _Water, _Up, _Down, _Air, _Haze;
            float4 _Sun;
            float _Top;
            struct Varyings { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(float4 p : POSITION) { Varyings o; o.pos = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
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
                half3 c = lerp(_Haze.rgb, _Air.rgb, smoothstep(0, 0.45, d.y));
                float cloud = SeaCloud(d.xz / max(0.08, d.y + 0.1) * 0.9 + _Time.y * 0.01);
                c = lerp(c, half3(1, 1, 1), smoothstep(0.5, 0.78, cloud) * smoothstep(0.02, 0.2, d.y) * 0.75);
                return half4(c + half3(1, 0.9, 0.7) * (pow(sun, 60) * 0.5 + pow(sun, 900) * 2), 1);
            }
            ENDHLSL
        }
    }
}
