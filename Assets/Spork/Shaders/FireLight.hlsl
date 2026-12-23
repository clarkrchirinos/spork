// The light of the tribe's campfire, and up to twelve small lights at night (torches, doorways, fires far off), set by the
// game for every shader at once (all zero where there are none).
#ifndef SPORK_FIRE_LIGHT
#define SPORK_FIRE_LIGHT
float4 _SporkFireAt;    // where it is, and how far it reaches
half4 _SporkFireColor;
float4 _SporkLamps[12]; // where, and how far it reaches
half4 _SporkLampColor;
int _SporkLampCount;

half3 FireLight(float3 at, float3 normal)
{
    float3 way = _SporkFireAt.xyz - at;
    float far = max(length(way), 0.01);
    float k = saturate(1 - far / max(_SporkFireAt.w, 0.01));
    half3 light = _SporkFireColor.rgb * (k * k * saturate(dot(normal, way / far) * 0.6 + 0.4));
    half sum = 0;
    for (int i = 0; i < _SporkLampCount; i++)
    {
        way = _SporkLamps[i].xyz - at;
        far = max(length(way), 0.01);
        k = saturate(1 - far / _SporkLamps[i].w);
        sum += k * k * saturate(dot(normal, way / far) * 0.6 + 0.4);
    }
    return light + _SporkLampColor.rgb * sum;
}
#endif
