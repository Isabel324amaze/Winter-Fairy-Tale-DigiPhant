#ifndef WFT_FOREST_SKYLIGHT_INCLUDED
#define WFT_FOREST_SKYLIGHT_INCLUDED
TEXTURE2D(_WFTForestSkylight);
SAMPLER(sampler_WFTForestSkylight);
float4 _WFTForestRect;

// x is canopy obstruction to indirect sky, y is optical depth of the fog under the trees.
float2 WFTForestShelter(float3 world)
{
    if (_WFTForestRect.z < 1) return 0;
    float2 uv = (world.xz - _WFTForestRect.xy) / _WFTForestRect.zw;
    if (any(uv < 0) || any(uv > 1)) return 0;
    float4 bank = SAMPLE_TEXTURE2D(_WFTForestSkylight,sampler_WFTForestSkylight,uv);
    float ground = bank.a*64-12;
    float reach = smoothstep(-1.6,-.3,world.y-ground) * smoothstep(0,.40,bank.b);
    float top = max(ground+4,bank.g*80);
    float below = 1-smoothstep(ground+2,top+5,world.y);
    return float2(smoothstep(.08,.94,bank.r)*below,bank.b*bank.b*(1-smoothstep(8,30,world.y-ground)))*reach;
}
float3 WFTForestAmbient(float shelter)
{
    return lerp(float3(1,1,1),float3(.11,.17,.23),shelter);
}
// Snow caught by upward-facing surfaces along the eastern lakeshore approach.
float WFTShoreSnow(float3 world, float up)
{
    float2 shore = (world.xz - float2(83,-4)) / float2(72,43);
    float extent = 1-smoothstep(.76,1.12,length(shore));
    float drift = sin(world.x*1.6+world.z*.95+.8*sin(world.y*1.4))
                + .42*sin(world.z*4.1-world.x*2.7+world.y);
    return extent*smoothstep(.03,.53,up+.10*drift);
}
#endif
