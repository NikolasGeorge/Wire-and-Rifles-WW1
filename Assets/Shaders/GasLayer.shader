// Lays the gas's own picture (GasPuff.shader, half as wide and high as the screen) over the view: after
// smoke and water, before sparks, flames and tracers. Each point goes by those of its four neighbours that
// lie about as deep as it does, or a rim of the background would show round everything in front of the gas.
// Where there is smoke (SmokePuff's stencil) it hides behind it by its own depth, if the smoke lies nearer.
Shader "Wire and Warfare/Gas Layer"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "GasDepth.hlsl"

        TEXTURE2D(_WW_Gas);
        TEXTURE2D(_WW_GasFar);
        float _WW_GasOpacity;

        float4 Vert(uint corner : SV_VertexID) : SV_POSITION
        {
            return float4(corner == 1 ? 3 : -1, corner == 2 ? 3 : -1, 0.5, 1);
        }

        half4 Lay(float4 position, out float depth)
        {
            float here = GasSceneDepth((uint2)position.xy);
            float2 low = position.xy * _WW_GasScreen.xy * _WW_GasSize.zw - 0.5;
            int2 first = (int2)floor(low);
            float2 part = low - first;
            half4 gas = 0;
            float2 far = 0;
            float all = 0;

            for (int i = 0; i < 4; i++)
            {
                int2 step = int2(i & 1, i >> 1);
                int2 at = clamp(first + step, 0, (int2)_WW_GasSize.zw - 1);
                float2 near = lerp(1 - part, part, step);
                float there = GasSceneDepth(GasPixel(at + 0.5));
                float share = (near.x * near.y + 0.001) / (0.02 + abs(there - here) / min(there, here));
                gas += LOAD_TEXTURE2D(_WW_Gas, at) * share;
                far += LOAD_TEXTURE2D(_WW_GasFar, at).rg * share;
                all += share;
            }

            gas /= all;
            clip(gas.a - 0.004);
            float away = min(far.x / max(far.y, 1e-4), here * 0.999);
            depth = saturate((1.0 / away - _ZBufferParams.w) / _ZBufferParams.z);
            return gas * _WW_GasOpacity;
        }

        half4 Frag(float4 position : SV_POSITION) : SV_Target
        {
            float depth;
            return Lay(position, depth);
        }

        half4 FragDeep(float4 position : SV_POSITION, out float depth : SV_Depth) : SV_Target
        {
            return Lay(position, depth);
        }
        ENDHLSL

        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Always
            Stencil { Ref 2 ReadMask 2 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZTest LEqual
            Stencil { Ref 2 ReadMask 2 Comp Equal }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDeep
            ENDHLSL
        }
    }
}
