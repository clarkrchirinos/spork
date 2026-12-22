// The light of the tribe's campfire, set by the game for every shader at once (all zero where there is no fire).
#ifndef SPORK_FIRE_LIGHT
#define SPORK_FIRE_LIGHT
float4 _SporkFireAt;    // where it is, and how far it reaches
half4 _SporkFireColor;

half3 FireLight(float3 at, float3 normal)
{
    float3 way = _SporkFireAt.xyz - at;
    float far = max(length(way), 0.01);
    float k = saturate(1 - far / max(_SporkFireAt.w, 0.01));
    return _SporkFireColor.rgb * (k * k * saturate(dot(normal, way / far) * 0.6 + 0.4));
}
#endif
