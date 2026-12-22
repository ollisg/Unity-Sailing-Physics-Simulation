// Shared by LevelTrees.shader (near and mid trees) and LevelTreesFar.shader (the cards). Levels/LevelTrees.cs sets the values.
#ifndef LEVEL_TREES_INCLUDED
#define LEVEL_TREES_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct Tree
{
    float3 pos;     // foot, world
    float  scale;
    float  yaw;     // radians
    float  shape;   // which TreeModels shape
    float  tint;    // 0-1, a little lighter or browner
    float  rank;    // 0-1 within its cell: the trees left out first in the distance have the highest
};
StructuredBuffer<Tree>  _Trees;
StructuredBuffer<uint>  _Visible;    // near and mid: indices into _Trees
StructuredBuffer<uint2> _Chunks;     // far: first tree and number of trees of each run of up to 64
StructuredBuffer<float4> _Shapes;    // height and width of a shape's card (m), unused, unused

TEXTURE2D(_Leaves); SAMPLER(sampler_Leaves);
TEXTURE2D(_Cards);  SAMPLER(sampler_Cards);
float4 _Leaves_TexelSize, _Cards_TexelSize;

float4 _TreeEye;      // xyz the camera the distances are measured from, w time for the sway (s)
float4 _TreeSteps;    // x near to mid (m), y mid to far (m), z share of the distance the change takes, w where the far ones end (m)
float4 _TreeThin;     // x distance from which trees are left out (m), y smallest share left
float4 _TreeWind;     // xy direction, z strength of the sway (m at the twigs)
float  _TreeFirst;    // near and mid: first entry in _Visible
float  _TreeLod;      // 0 near, 1 mid
float  _TreeShapes;   // how many shapes there are

float3 Turn(float3 v, float yaw)
{
    float s, c; sincos(yaw, s, c);
    return float3(c * v.x + s * v.z, v.y, -s * v.x + c * v.z);
}

float3 Tint(float t) { return lerp(float3(0.80, 0.86, 0.80), float3(1.16, 1.08, 0.92), t); }

// 0-1 pattern that differs from pixel to pixel
float Dither(float2 pixel) { return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))); }

// how far along the change to the next step a tree is: 0 before, 1 after
float Step(float dist, float at) { return saturate((dist - at) / (at * _TreeSteps.z) + 0.5); }

// leaves thin out in the smaller mips; this gives the lost area back
float Coverage(float alpha, float2 uv, float2 size)
{
    float2 dx = ddx(uv * size), dy = ddy(uv * size);
    float mip = max(0.0, 0.5 * log2(max(dot(dx, dx), dot(dy, dy))));
    return alpha * (1.0 + mip * 0.25);
}

// Leaves are lit softly round the crown and glow a little against the sun.
float3 Shade(float3 albedo, float3 n, float3 toEye, float leaf)
{
    Light sun = GetMainLight();
    float nl = dot(n, sun.direction);
    float direct = lerp(saturate(nl), saturate((nl + 0.35) / 1.35), leaf);
    float through = leaf * 0.35 * pow(saturate(dot(-toEye, sun.direction)), 4.0);
    return albedo * (sun.color * (direct + through) + SampleSH(n));
}

#endif
