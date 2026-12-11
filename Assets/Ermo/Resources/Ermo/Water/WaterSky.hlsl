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
    // Clear sunlit holiday sky: turquoise horizon, saturated blue zenith, bright clouds.
    float3 sky = lerp(float3(.64,.88,.99),float3(.035,.28,.70),pow(h,.58));
    float2 plane = ray.xz/max(ray.y,.12);
    float clouds = WaterNoise(plane*float2(.8,2.4))*.75+WaterNoise(plane*5)*.25;
    float cloud = smoothstep(.55,.72,clouds)*smoothstep(.03,.26,h);
    sky = lerp(sky,float3(1,1,.99),cloud*.86);
    float3 sunDirection = _ErmoSunDirection.xyz;
    sunDirection = dot(sunDirection,sunDirection) > .0001 ? normalize(sunDirection) : float3(0,.8,-.6);
    float sunDot = saturate(dot(ray,sunDirection));
    float disk = smoothstep(.9991,.9996,sunDot);
    float glow = pow(sunDot,24)*.22 + pow(sunDot,6)*.08;
    return sky + float3(1,.91,.68)*(disk*1.25+glow);
}
#endif
