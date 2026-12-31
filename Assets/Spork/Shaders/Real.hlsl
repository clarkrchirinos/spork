// Real light, the same for everything in the game: what a surface is (its colour, which way it faces, how rough it is, whether it
// is metal), and how the sun, the sky all round it, fires and the things close by light it. Include after Lighting.hlsl.
// The game sets the globals: SkyLight.cs (the sky picture, the air), Surfaces.cs (the surface maps).
#ifndef SPORK_REAL
#define SPORK_REAL
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

TEXTURECUBE(_SporkSkyCube); SAMPLER(sampler_SporkSkyCube);      // the sky; every step smaller is a rougher mirror
TEXTURECUBE(_SporkSkySoft); SAMPLER(sampler_SporkSkySoft);      // the light that falls on a matt surface facing each way
float4 _SporkSkyOn;     // x = 1 if there is such a picture, y = how strong reflections are, z = a number that changes every frame
float4 _SporkSunlight; // x = how much stronger the sun is than the stage says, y = the same for the light from all round (0 = as it is)
float4 _SporkAir;       // how the air thickens: x = how much (0 = only the fog), y = over how many metres, z = how high it reaches, w = the ground's height
TEXTURE2D_ARRAY(_SporkSurfaces); SAMPLER(sampler_SporkSurfaces);
float4 _SporkSurfacesOn;

// The surface maps (see Surfaces.shader).
#define REAL_WOOD 0
#define REAL_STRAW 1
#define REAL_CLOTH 2
#define REAL_STONE 3
#define REAL_METAL 4
#define REAL_SKIN 5
#define REAL_SAND 6
#define REAL_EARTH 7

// ---------- Surface maps, laid on from three sides ----------

// Leans n as the map says and gives how rough (x) and how high (y) it is there, both round 0.5. p = the place on the thing, m =
// which way it faces there (both in the same space), size = metres to one turn of the map, deep = how strong. toWorld: turns a
// direction from that space into the world.
half2 RealMap(int map, float3 p, float3 m, float size, float deep, float3x3 toWorld, inout float3 n)
{
    if (_SporkSurfacesOn.x < 0.5) return 0.5;
    float3 k = pow(abs(m), 6);
    k /= k.x + k.y + k.z + 1e-5;
    p /= size;
    float3 dx = ddx(p), dy = ddy(p);
    half4 x = 0.5, y = 0.5, z = 0.5;
    if (k.x > 0.02) x = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SporkSurfaces, sampler_SporkSurfaces, p.zy, map, dx.zy, dy.zy);
    if (k.y > 0.02) y = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SporkSurfaces, sampler_SporkSurfaces, p.xz, map, dx.xz, dy.xz);
    if (k.z > 0.02) z = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SporkSurfaces, sampler_SporkSurfaces, p.xy, map, dx.xy, dy.xy);
    x.rg = x.rg * 2 - 1; y.rg = y.rg * 2 - 1; z.rg = z.rg * 2 - 1;
    float3 lean = float3(0, x.g, x.r) * k.x + float3(y.r, 0, y.g) * k.y + float3(z.r, z.g, 0) * k.z;
    lean = mul(toWorld, lean);
    n = normalize(n + (lean - n * dot(lean, n)) * deep);
    return x.ba * k.x + y.ba * k.y + z.ba * k.z;
}
half2 RealMapWorld(int map, float3 w, float3 m, float size, float deep, inout float3 n)
{
    return RealMap(map, w, m, size, deep, float3x3(1, 0, 0, 0, 1, 0, 0, 0, 1), n);
}

// ---------- The sky as a lamp ----------

half3 RealSky(float3 way, half rough)
{
    return SAMPLE_TEXTURECUBE_LOD(_SporkSkyCube, sampler_SporkSkyCube, way, rough * (1.7 - 0.7 * rough) * 6).rgb;
}

// The light from all round on a surface facing n.
half3 RealAround(float3 n)
{
    if (_SporkSkyOn.x < 0.5) return SampleSH(n);
    // Keep a little of the stage ambient so the player stays readable in dark water.
    return lerp(SampleSH(n), SAMPLE_TEXTURECUBE_LOD(_SporkSkySoft, sampler_SporkSkySoft, n, 0).rgb, 0.79);
}

float _SporkSimple;

// Estimate blocker separation in meters using the active directional cascade.
// Only D3D uses a raw depth read here. Other targets retain URP's regular soft shadows.
Light SurfaceSun(float3 world)
{
    #if (defined(SHADER_API_D3D11) || defined(SHADER_API_D3D12)) && defined(_MAIN_LIGHT_SHADOWS_CASCADE) && !defined(_RECEIVE_SHADOWS_OFF)
        if (_SporkSimple < 0.5 && _MainLightShadowParams.y > 0 && distance(world, _WorldSpaceCameraPos) < 58)
        {
            uint index = (uint)ComputeCascadeIndex(world);
            if (index < 4)
            {
                float4x4 projection = _MainLightWorldToShadow[index];
                float3 sc = mul(projection, float4(world, 1)).xyz;
                float2 texel = _MainLightShadowmapSize.xy;
                // Stay off neighboring atlas tiles and outside the caster bounds.
                float2 tile = frac(sc.xy * 2);
                if (all(min(tile, 1 - tile) > texel * 16) && sc.z > 0 && sc.z < 1)
                {
                    float meters = rcp(max(1e-6, length(projection[2].xyz)));
                    float density = length(projection[0].xyz) * _MainLightShadowmapSize.z;
                    float blockers = 0, gap = 0;
                    static const float2 disk[12] = {
                        float2(0.12, 0.13), float2(-0.36, 0.1), float2(0.24, -0.4), float2(0.1, 0.54),
                        float2(-0.46, -0.41), float2(0.67, 0.02), float2(-0.6, 0.47), float2(0.16, -0.78),
                        float2(0.44, 0.71), float2(-0.90, -0.14), float2(0.77, -0.55), float2(-0.29, 0.93)
                    };
                    [unroll] for (int j = 0; j < 6; j++)
                    {
                        float depth = SAMPLE_TEXTURE2D_LOD(_MainLightShadowmapTexture, sampler_PointClamp, sc.xy + disk[j] * texel * 6, 0).r;
                        float separation = (depth - sc.z) * meters;
                        #if !UNITY_REVERSED_Z
                            separation = -separation;
                        #endif
                        if (separation > 0.025 + 3 / density)
                        {
                            blockers++;
                            gap += separation;
                        }
                    }
                    float radius = clamp(0.78 + gap / max(1, blockers) * 0.025 * density, 0.78, 6.5);
                    half visible = 0;
                    [unroll] for (int k = 0; k < 12; k++)
                        visible += SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(sc.xy + disk[k] * radius * texel, sc.z));
                    Light light = GetMainLight();
                    light.shadowAttenuation = lerp(1, visible / 12, _MainLightShadowParams.x);
                    return light;
                }
            }
        }
    #endif
    return GetMainLight(TransformWorldToShadowCoord(world));
}

// ---------- Contact shadows ----------

float RealDither(float2 pixel)
{
    pixel += 5.588238 * _SporkSkyOn.z;
    return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
}

// Small shadows right where things touch, too fine for the shadow map: a short walk toward the sun over what is on the screen.
half RealContact(float3 w, float3 n, float3 sun, float2 pixel)
{
    #if defined(_SCREEN_SPACE_OCCLUSION)
        float far = distance(w, _WorldSpaceCameraPos), facing = dot(n, sun);
        if (_SporkSimple > 0.5 || far > 45 || facing <= 0) return 1;
        float reach = clamp(far * 0.045, 0.06, 0.7);
        float3 from = w + n * (0.004 + far * 0.0015);
        float4 a = TransformWorldToHClip(from), b = TransformWorldToHClip(from + sun * reach);
        const int steps = 8;
        float jump = RealDither(pixel);
        for (int i = 0; i < steps; i++)
        {
            float t = (i + jump) / steps;
            float4 c = lerp(a, b, t * t);
            float2 uv = c.xy / c.w * 0.5 + 0.5;
            #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
            #endif
            if (any(uv < 0) || any(uv > 1)) break;
            float there = LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r, _ZBufferParams), over = c.w - there;
            if (over > 0.006 + far * 0.0012 && over < reach * 0.75)
            {
                float2 border = min(uv, 1 - uv);
                half fade = saturate(min(border.x, border.y) * 24) * saturate((45 - far) / 15);
                return lerp(1, smoothstep(0.12, 1, t), fade * saturate(facing * 5) * 0.93);
            }
        }
    #endif
    return 1;
}

// The last completed HDR picture and matching depth. Never read from the frame being drawn.
TEXTURE2D(_SporkSceneDepth);
TEXTURE2D(_SporkSceneColor);
float4x4 _SporkSceneMatrix;
float _SporkHasScene;

float2 SceneUV(float4 clip)
{
    float2 uv = clip.xy / max(0.001, clip.w) * 0.5 + 0.5;
    #if UNITY_UV_STARTS_AT_TOP
        uv.y = 1 - uv.y;
    #endif
    return uv;
}

float SceneMeters(float2 uv)
{
    return LinearEyeDepth(SAMPLE_TEXTURE2D_LOD(_SporkSceneDepth, sampler_PointClamp, uv, 0).r, _ZBufferParams);
}

half3 SceneRadiance(float2 uv)
{
    return min(6, SAMPLE_TEXTURE2D_LOD(_SporkSceneColor, sampler_LinearClamp, uv, 0).rgb);
}

// Reproject a ray into the previous view and require an actual front-to-back crossing.
// Fall back smoothly to the filtered environment at silhouettes, cuts and screen edges.
half3 LocalMirror(float3 w, float3 n, float3 r, half rough, half3 sky)
{
    if (_SporkHasScene < 0.5 || rough >= 0.48) return sky;
    float4 from = mul(_SporkSceneMatrix, float4(w + n * 0.035, 1));
    if (from.w <= 0.04 || from.w >= 65) return sky;
    float4 ray = mul(_SporkSceneMatrix, float4(r, 0));
    float span = clamp(from.w * 1.35, 4, 28);
    float last = 0;
    bool free = false;
    [loop] for (int k = 1; k <= 16; k++)
    {
        float t = 0.025 + span * (k * k / 256.0);
        float4 p = from + ray * t;
        if (p.w < 0.08) break;
        float2 uv = SceneUV(p);
        if (any(uv <= 0) || any(uv >= 1)) break;
        float over = p.w - SceneMeters(uv);
        if (over < -0.012) free = true;
        if (free && over > 0)
        {
            float lo = last, hi = t;
            [unroll] for (int j = 0; j < 4; j++)
            {
                float mid = (lo + hi) * 0.5;
                p = from + ray * mid;
                if (p.w > SceneMeters(SceneUV(p))) hi = mid;
                else lo = mid;
            }
            p = from + ray * hi;
            uv = SceneUV(p);
            float diff = abs(p.w - SceneMeters(uv));
            float2 border = min(uv, 1 - uv);
            float confidence = saturate(min(border.x, border.y) * 12) * (1 - smoothstep(0.04, 0.21 + 0.025 * t, diff));
            confidence *= (1 - smoothstep(42, 65, from.w)) * (1 - smoothstep(0.14, 0.48, rough));
            float2 blur = rough * rough * min(0.075, hi / max(1, p.w) * 0.044) * float2(0.6, 1);
            half3 hit = SceneRadiance(uv) * 0.4;
            hit += (SceneRadiance(uv + blur) + SceneRadiance(uv - blur) +
                    SceneRadiance(uv + float2(blur.x, -blur.y)) + SceneRadiance(uv + float2(-blur.x, blur.y))) * 0.15;
            return lerp(sky, hit, confidence * 0.9);
        }
        last = t;
    }
    return sky;
}

// A short-range contribution from glowing windows, instruments and bright surfaces.
// Depth rejection keeps distant stars and the sky from lighting the back of nearby objects.
half3 LocalBounce(float3 world)
{
    if (_SporkHasScene < 0.5) return 0;
    float4 center = mul(_SporkSceneMatrix, float4(world, 1));
    float2 uv = SceneUV(center);
    if (center.w <= 0.1 || center.w > 36 || any(uv <= 0) || any(uv >= 1)) return 0;
    float radius = min(0.055, 0.65 / center.w);
    if (abs(SceneMeters(uv) - center.w) > 0.09 + 0.01 * center.w) return 0;
    half3 bounce = 0;
    float2 arm = float2(0.38, 0.12);
    [unroll] for (int j = 0; j < 8; j++)
    {
        float2 at = uv + arm * radius * float2(_ScreenParams.y / _ScreenParams.x, 1);
        float gap = abs(SceneMeters(at) - center.w);
        half3 color = SceneRadiance(at);
        half hot = smoothstep(1.05, 2.25, max(color.r, max(color.g, color.b)));
        bounce += color * hot * saturate(1 - gap * 1.35) * (1 - j * 0.095);
        arm = mul(float2x2(-0.7374, -0.6755, 0.6755, -0.7374), arm) * 1.14;
    }
    float2 edge = min(uv, 1 - uv);
    return bounce * (0.063 * saturate(min(edge.x, edge.y) / radius) * saturate((36 - center.w) / 12));
}

// ---------- A surface, and the light on it ----------

struct Real
{
    half3 colour;
    float3 normal, view, world;
    half rough;     // 0 = a mirror, 1 = chalk
    half metal;
    half wrap;      // light creeps round it (skin, cloth)
    half thin;      // light comes through it (leaves)
    half coat;      // how much of a mirror the sky finds in it (1 = as physics says)
    half dark;      // hollows the sky doesn't reach: 1 = open
    half3 lamps;    // light of fires on it
    float2 pixel;   // SV_POSITION.xy
};

Real RealSurface(half3 colour, float3 normal, float3 world, float2 pixel, half rough)
{
    Real s = (Real)0;
    s.colour = colour;
    s.normal = normal;
    s.world = world;
    s.view = GetWorldSpaceNormalizeViewDir(world);
    s.rough = rough;
    s.coat = 1;
    s.dark = 1;
    s.pixel = pixel;
    return s;
}

half3 RealFirst(Real s) { return lerp(0.04, s.colour, s.metal); }

// The sun's own reflection: long and soft on rough things, small and sharp on smooth ones.
half3 RealGleam(half3 first, half rough, float3 n, float3 v, float3 l)
{
    float3 h = normalize(l + v);
    float nh = saturate(dot(n, h)), lh = saturate(dot(l, h)), a = max(rough * rough, 0.012), a2 = a * a;
    float d = nh * nh * (a2 - 1) + 1.00001;
    return first * min(a2 / (d * d * max(0.1, lh * lh) * (a * 4 + 2)), 24);
}

// How much of the sky a surface throws back, seen at this slant.
half3 RealShare(half3 first, half rough, half nv)
{
    half4 r = rough * half4(-1, -0.0275, -0.572, 0.022) + half4(1, 0.0425, 1.04, -0.04);
    half a = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y;
    return first * (-1.04 * a + r.z) + 1.04 * a + r.w;
}

// Everything together. sunShade = the shadow map, clouds and so on.
half3 RealLight(Real s, Light sun, half sunShade)
{
    float3 n = s.normal, v = s.view, l = sun.direction;
    half most = 1;
    if (_SporkSunlight.x > 0) { sun.color *= _SporkSunlight.x; most = _SporkSunlight.y; }
    // (The stages' colours were picked for flat light: under a real sun they are a little deeper.)
    s.colour *= 0.7 + 0.32 * s.colour;
    half3 first = RealFirst(s), matt = s.colour * (1 - s.metal);
    half nv = saturate(dot(n, v)), open = s.dark;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(s.pixel));
        open *= ao.indirectAmbientOcclusion;
        sunShade *= ao.directAmbientOcclusion;
    #endif
    // (Blades and leaves are not in the depth picture, so nothing can be told about what touches them.)
    if (sunShade > 0.01 && s.thin < 0.1) sunShade *= RealContact(s.world, n, l, s.pixel);
    float nl = dot(n, l);
    half face = saturate((nl + s.wrap) / ((1 + s.wrap) * (1 + s.wrap)));
    // Light that has come through skin is redder at the edge of the shade.
    half3 lit = s.wrap > 0 ? lerp(face, saturate(nl), half3(0, 0.45, 0.6)) : face;
    half3 o = matt * sun.color * lit * sunShade;
    if (s.thin > 0)
    {
        half through = saturate(-nl * 0.6 + 0.3) * 0.7 + pow(saturate(dot(-v, normalize(l + n * 0.25))), 4) * 1.4;
        o += matt * (matt + 0.35) * sun.color * through * s.thin * sunShade;
    }
    // Dark hollows take on the colour of what is round them, rather than going grey.
    // Multiple scattering returns some of the surrounding pigment in occluded areas.
    half3 hollow = open * (1 + (1 - open) * saturate(matt) * 0.46);
    half3 ambient = RealAround(n);
    half cool = saturate(_SporkAir.x * 1.5) * (1 - saturate(nl) * sunShade);
    ambient *= lerp(1, half3(0.83, 0.94, 1.08), cool);
    o += matt * ambient * hollow * most;
    o += matt * s.lamps;
    if (s.thin < 0.1) o += matt * LocalBounce(s.world) * open;
    // What shines.
    o += RealGleam(first, s.rough, n, v, l) * sun.color * saturate(nl) * sunShade;
    if (_SporkSkyOn.x > 0.5)
    {
        float3 r = reflect(-v, n);
        // (Nothing of the sky is seen from inside a hollow.)
        half shut = saturate(pow(nv + open, exp2(-16 * s.rough - 1)) - 1 + open) * saturate(1 + 1.3 * r.y + n.y * 0.4);
        // (Metal has no colour of its own to fall back on: it always finds something to mirror.)
        shut = max(shut, s.metal * 0.6 * open);
        half3 mirror = RealSky(r, s.rough);
        if (s.metal > 0.12 || s.rough < 0.32)
            mirror = LocalMirror(s.world, n, r, s.rough, mirror);
        o += mirror * RealShare(first, s.rough, nv) * shut * s.coat * _SporkSkyOn.y;
    }
    o += s.lamps * RealShare(first, s.rough, nv) * 0.6;
    return o;
}

// ---------- The air in between ----------

// fog = the usual fog's factor. On land the air also thickens before that, more so low down, and takes its colour from the sky behind.
half3 RealAir(half3 c, float3 world, float fog)
{
    c = MixFog(c, fog);
    if (_SporkAir.x <= 0) return c;
    float3 way = world - _WorldSpaceCameraPos;
    float far = length(way);
    way /= max(far, 1e-3);
    // Mean density along the line of sight through an exponential layer of air.
    // Using the midpoint alone makes a valley clear abruptly as the viewer rises.
    float2 h = max(0, float2(world.y, _WorldSpaceCameraPos.y) - _SporkAir.w) / max(0.1, _SporkAir.z);
    float dh = abs(h.x - h.y);
    float low = exp(-min(h.x, h.y)) * (dh > 0.01 ? (1 - exp(-dh)) / dh : 1 - dh * 0.5);
    float range = max(_SporkAir.y, 1);
    float optical = pow(far / range, 1.4) * (0.36 + 0.86 * low);
    float much = (1 - exp(-optical)) * _SporkAir.x;
    half3 air = RealSky(normalize(float3(way.x, max(way.y, 0) + 0.06, way.z)), 0.55);
    // From high up, haze over the ground takes on the local horizon color.
    // This also limits the contribution of a bright sky when night falls.
    half down = smoothstep(0.04, 0.68, -way.y);
    air = lerp(air, unity_FogColor.rgb, down * 0.68);
    // Toward the sun it glows.
    Light sun = GetMainLight();
    half forward = saturate(dot(way, sun.direction));
    air *= lerp(half3(0.78, 0.89, 1.13), 1, forward * forward);
    air += sun.color * pow(forward, 6) * 0.3;
    return lerp(c, air, saturate(much));
}
#endif
