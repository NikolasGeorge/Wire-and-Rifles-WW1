#ifndef WW_GAS_DEPTH
#define WW_GAS_DEPTH

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

// The gas's own picture: 1 / its width, 1 / its height, its width, its height; and the screen's.
float4 _WW_GasSize;
float4 _WW_GasScreen;

// The point of the screen a point of the gas's picture goes by: always the same one, so that whoever lays
// it over the view knows what it was reckoned against.
uint2 GasPixel(float2 pixel)
{
    return min((uint2)(floor(pixel) * _WW_GasScreen.zw * _WW_GasSize.xy + 0.5), (uint2)_WW_GasScreen.zw - 1);
}

float GasSceneDepth(uint2 at)
{
    return LinearEyeDepth(LoadSceneDepth(at), _ZBufferParams);
}

#endif
