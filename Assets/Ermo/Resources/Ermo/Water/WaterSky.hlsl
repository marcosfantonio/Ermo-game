#ifndef ERMO_WATER_SKY
#define ERMO_WATER_SKY
float4 _ErmoSunDirection;
float WaterHash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
float WaterNoise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f*f*(3-2*f);
    return lerp(lerp(WaterHash(i),WaterHash(i+float2(1,0)),f.x),
        lerp(WaterHash(i+float2(0,1)),WaterHash(i+1),f.x),f.y);
}
float3 OtherSideSky(float3 direction)
{
    float3 ray = normalize(direction);
    float h = saturate(ray.y);
    // Clear sunlit afternoon: pale cyan horizon, saturated blue zenith, white clouds.
    float3 sky = lerp(float3(.72,.87,.95),float3(.07,.34,.72),pow(h,.62));
    float2 plane = ray.xz/max(ray.y,.12);
    float clouds = WaterNoise(plane*float2(.8,2.4))*.75+WaterNoise(plane*5)*.25;
    float cloud = smoothstep(.55,.73,clouds)*smoothstep(.03,.28,h);
    sky = lerp(sky,float3(.98,.99,1),cloud*.82);
    float3 sunDirection = _ErmoSunDirection.xyz;
    sunDirection = dot(sunDirection,sunDirection) > .0001 ? normalize(sunDirection) : float3(0,.8,-.6);
    float sunDot = saturate(dot(ray,sunDirection));
    float disk = smoothstep(.9991,.9996,sunDot);
    float glow = pow(sunDot,24)*.18 + pow(sunDot,6)*.06;
    return sky + float3(1,.94,.78)*(disk*1.15+glow);
}
#endif
