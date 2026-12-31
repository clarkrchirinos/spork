// What water shows: the things standing round it, mirrored from the picture on the screen, the sky where there is nothing, and the
// ground below, bent by the waves. Include after Real.hlsl.
#ifndef SPORK_REALWATER
#define SPORK_REALWATER
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

float2 ScreenOf(float4 clip)
{
    float2 uv = clip.xy / clip.w * 0.5 + 0.5;
    #if UNITY_UV_STARTS_AT_TOP
        uv.y = 1 - uv.y;
    #endif
    return uv;
}
float DepthThere(float2 uv) { return LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r, _ZBufferParams); }

// The mirror picture along r from w: longer and longer steps, then a closer look at where it went behind something.
half3 WaterMirror(float3 w, float3 r, float2 pixel, half rough)
{
    half3 sky = RealSky(normalize(float3(r.x, max(r.y, 0.02), r.z)), rough) * _SporkSkyOn.x;
    float far = distance(w, _WorldSpaceCameraPos);
    if (far > 160 || r.y < 0.005) return sky;
    int steps = _SporkSimple > 0.5 ? 7 : 18;
    float reach = clamp(far * 2.2, 14, 90), last = 0, jump = RealDither(pixel);
    [loop] for (int i = 0; i < steps; i++)
    {
        float t = (i + jump) / steps;
        t = t * t * reach + 0.05;
        float4 c = TransformWorldToHClip(w + r * t);
        if (c.w <= 0) break;
        float2 uv = ScreenOf(c);
        if (any(uv < 0) || any(uv > 1)) break;
        float over = c.w - DepthThere(uv);
        if (over > 0 && over < (t - last) * 1.6 + 0.25)
        {
            float a = last, b = t;
            [loop] for (int k = 0; k < (_SporkSimple > 0.5 ? 2 : 4); k++)
            {
                float m = (a + b) * 0.5;
                c = TransformWorldToHClip(w + r * m);
                uv = ScreenOf(c);
                if (c.w > DepthThere(uv)) b = m; else a = m;
            }
            // It fades toward the sides of the screen, past which nothing is known.
            float2 side = smoothstep(0, 0.12, uv) * smoothstep(0, 0.12, 1 - uv);
            return lerp(sky, min(SampleSceneColor(uv), 6), side.x * side.y * saturate((160 - far) / 40));
        }
        last = t;
    }
    return sky;
}

// What lies below the surface, bent by its slope. (Nothing that stands in front of the water.)
half3 WaterBelow(float2 pixel, float2 slope, float eye, out float2 uv)
{
    float2 here = GetNormalizedScreenSpaceUV(pixel);
    uv = here + slope * 0.09 / max(1, eye * 0.16);
    if (any(uv < 0) || any(uv > 1) || DepthThere(uv) < eye) uv = here;
    return SampleSceneColor(uv);
}
#endif
