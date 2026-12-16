#ifndef GAMEKIT_NOISE_INCLUDED
#define GAMEKIT_NOISE_INCLUDED

float SurfaceHash(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.x + p.y) * p.z);
}

float SurfaceNoise(float3 p)
{
    float3 cell = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float3 x = float3(1.0, 0.0, 0.0);
    float3 y = x.yxz;
    float3 z = x.yzx;
    return lerp(
        lerp(lerp(SurfaceHash(cell), SurfaceHash(cell + x), f.x),
             lerp(SurfaceHash(cell + y), SurfaceHash(cell + x + y), f.x), f.y),
        lerp(lerp(SurfaceHash(cell + z), SurfaceHash(cell + z + x), f.x),
             lerp(SurfaceHash(cell + z + y), SurfaceHash(cell + 1.0), f.x), f.y),
        f.z);
}

#endif
