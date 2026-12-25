// Light falling into the cells' pool from the upper left: brightest there, in shafts that sway, and swallowed further down.
#ifndef SPORK_POOL
#define SPORK_POOL
half PoolLight(float2 pixel)
{
    float2 s = pixel / _ScaledScreenParams.xy;
    #if UNITY_UV_STARTS_AT_TOP
        s.y = 1 - s.y;
    #endif
    s.x *= 1.35;
    float2 to = s - float2(0.3, -0.35);
    float near = length(to), way = atan2(to.x, to.y), t = _Time.y;
    float shaft = (0.5 + 0.5 * sin(way * 19 + t * 0.23 + sin(way * 43 - t * 0.17) * 1.2)) * (0.6 + 0.4 * sin(way * 71 - t * 0.31));
    return 0.3 + 2.1 * exp(-near * 1.75) + shaft * 1.5 * exp(-near * 1.9);
}
#endif
