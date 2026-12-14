#ifndef DIGIPHANT_FOREST_FOG_POCKETS_INCLUDED
#define DIGIPHANT_FOREST_FOG_POCKETS_INCLUDED

// xy is the centre on the forest floor, z the inverse squared outer radius, w enables it.
float4 _FogPocketA, _FogPocketB;

float ForestPocket(float2 position, float4 pocket)
{
    float2 offset = position - pocket.xy;
    return pocket.w * (1.0 - smoothstep(.24, 1.0, dot(offset, offset) * pocket.z));
}

float ForestFogWeight(float2 position)
{
    return max(ForestPocket(position, _FogPocketA), ForestPocket(position, _FogPocketB));
}
#endif
