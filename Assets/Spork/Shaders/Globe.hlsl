// What the shaders of a planet share: where the line of sight meets it.
#ifndef SPORK_GLOBE
#define SPORK_GLOBE
// The line of sight through a point of the globe's own mesh: which way it goes, and the globe's middle seen from the eye.
void GlobeSight(float3 world, out float3 way, out float3 mid)
{
    way = normalize(world - _WorldSpaceCameraPos);
    mid = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23) - _WorldSpaceCameraPos;
}
// How much one dot of the picture covers at a distance of one meter.
float GlobeDot() { return 2 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y); }
float GlobeDepth(float3 fromEye)
{
    float4 c = TransformWorldToHClip(_WorldSpaceCameraPos + fromEye);
    #if UNITY_REVERSED_Z
        return saturate(c.z / c.w);
    #else
        return saturate(c.z / c.w * 0.5 + 0.5);
    #endif
}
// Is there a globe (its middle seen from here, its size) between a point and its sun? 0 dark, 1 light, soft at the edge.
float GlobeShade(float3 mid, float big, float3 sun)
{
    float along = dot(mid, sun);
    if (along <= 0) return 1;
    return smoothstep(0.96, 1.02, length(mid - sun * along) / big);
}
#endif
