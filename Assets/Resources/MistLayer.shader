// Lays the mist's own picture (World/MapMist.cs, a third as wide and high as the screen) over the view. Each point
// goes by the sixteen of it round about, those most that lie about as deep as it does; what they say is reckoned
// from their distance to its own, so that thin things close by (wire, twigs, the gun) do not wear the mist of what
// lies behind them. In the picture: green and blue = the mist's light, red = its light and how much one sees through.
Shader "Hidden/Wire and Warfare/Mist Layer"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One SrcAlpha, Zero One

        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_WW_Mist);
            float4 _WW_MistSize;   // 1 / width, 1 / height, width, height
            float4 _WW_MistScreen;
            float4 _WW_MistOwn;    // the mist's red over its green; metres it is reckoned for; metres round the eye without any

            float4 Vert(uint corner : SV_VertexID) : SV_POSITION
            {
                return float4(corner == 1 ? 3 : -1, corner == 2 ? 3 : -1, 0.5, 1);
            }

            float Deep(uint2 at)
            {
                return min(LinearEyeDepth(LoadSceneDepth(at), _ZBufferParams), _WW_MistOwn.y);
            }

            half4 Frag(float4 position : SV_POSITION) : SV_Target
            {
                float here = Deep((uint2)position.xy);
                float2 low = position.xy * _WW_MistScreen.xy * _WW_MistSize.zw - 0.5;
                int2 first = (int2)floor(low) - 1;
                float2 part = low - floor(low);
                float3 light = 0;
                float through = 0, all = 0;

                for (int i = 0; i < 16; i++)
                {
                    int2 step = int2(i & 3, i >> 2);
                    int2 at = clamp(first + step, 0, (int2)_WW_MistSize.zw - 1);
                    float there = Deep((uint2)((at + 0.5) * _WW_MistSize.xy * _WW_MistScreen.zw));
                    float2 off = abs(step - 1 - part) * 0.5;
                    float share = saturate(1 - off.x) * saturate(1 - off.y) / (0.03 + abs(there - here) / min(there, here));
                    float3 mist = LOAD_TEXTURE2D(_WW_Mist, at).rgb;
                    float red = mist.g * _WW_MistOwn.x;
                    float seen = clamp(mist.r - red, 0.0005, 1);
                    float seenHere = pow(seen, max(here - _WW_MistOwn.z, 0) / there);
                    light += float3(red, mist.gb) * min((1 - seenHere) / max(1 - seen, 0.0005), 4) * share;
                    through += seenHere * share;
                    all += share;
                }

                return half4(light / all, through / all);
            }
            ENDHLSL
        }
    }
}
