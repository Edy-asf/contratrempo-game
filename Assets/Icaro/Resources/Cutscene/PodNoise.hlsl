// Ruído compartilhado pelos shaders da cutscene da cápsula (Icaro/Pod*): hash, ruído de valor e fbm em 2D e 3D.
#ifndef ICARO_POD_NOISE
#define ICARO_POD_NOISE

float PodHash13(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float3 PodHash33(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.xxy + p.yxx) * p.zyx);
}

float PodHash12(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float2 PodHash22(float2 p)
{
    float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.xx + q.yz) * q.zy);
}

float PodNoise3(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = PodHash13(i);
    float b = PodHash13(i + float3(1, 0, 0));
    float c = PodHash13(i + float3(0, 1, 0));
    float d = PodHash13(i + float3(1, 1, 0));
    float e = PodHash13(i + float3(0, 0, 1));
    float g = PodHash13(i + float3(1, 0, 1));
    float h = PodHash13(i + float3(0, 1, 1));
    float k = PodHash13(i + float3(1, 1, 1));
    return lerp(lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y), lerp(lerp(e, g, f.x), lerp(h, k, f.x), f.y), f.z);
}

float PodNoise2(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = PodHash12(i);
    float b = PodHash12(i + float2(1, 0));
    float c = PodHash12(i + float2(0, 1));
    float d = PodHash12(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float PodFbm3(float3 p)
{
    float sum = 0.0, amp = 0.5;
    [unroll] for (int k = 0; k < 5; k++)
    {
        sum += amp * PodNoise3(p);
        p = p * 2.03 + 17.1;
        amp *= 0.5;
    }
    return sum;
}

float PodFbm2(float2 p)
{
    float sum = 0.0, amp = 0.5;
    [unroll] for (int k = 0; k < 5; k++)
    {
        sum += amp * PodNoise2(p);
        p = p * 2.03 + 17.1;
        amp *= 0.5;
    }
    return sum;
}

#endif
