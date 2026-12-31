// The light of the tribe's campfire, and up to 32 small lights at night (torches, doorways, fires far off), set by the
// game for every shader at once (all zero where there are none).
#ifndef SPORK_FIRE_LIGHT
#define SPORK_FIRE_LIGHT
float4 _SporkFireAt;    // where it is, and how far it reaches
half4 _SporkFireColor;
float4 _SporkLamps[32]; // where, and how far it reaches
half4 _SporkLampColor;
int _SporkLampCount;

// A small emitting area rather than a point singularity. The squared cutoff meets zero smoothly.
half LocalFalloff(float3 way, float radius, float3 normal)
{
    float d2 = dot(way, way);
    float q = d2 / max(radius * radius, 1e-4);
    float fade = saturate(1 - q);
    half face = saturate(dot(normal, way) * rsqrt(max(d2, 0.0001)) * 0.74 + 0.26);
    return (0.07 + face) * fade * fade * (1.65 / (1 + 15 * q));
}

half3 FireLight(float3 at, float3 normal)
{
    float3 way = _SporkFireAt.xyz - at;
    half3 light = _SporkFireColor.rgb * LocalFalloff(way, _SporkFireAt.w, normal);
    half sum = 0;
    for (int i = 0; i < _SporkLampCount; i++)
    {
        way = _SporkLamps[i].xyz - at;
        sum += LocalFalloff(way, _SporkLamps[i].w, normal);
    }
    return light + _SporkLampColor.rgb * sum;
}
#endif
