// The smoke grenade's low-poly puffs: two flat tones, pale above and grey
// below, whatever the light (lit by the sun they looked like boulders). Close
// to the eye they run together into one plain grey.
// See-through as one cloud, however many puffs lie behind each other: each
// puff covers the same of a pixel's anti-aliasing samples, so the nearest one
// shows and what is behind the cloud fills the rest. Ordinary blending would
// add the puffs up to a solid wall. What does not come out in whole samples
// (90% is 3 of 4 and most of the last) the second pass blends onto the next
// sample, once for the whole cloud (stencil). With anti-aliasing off it leaves
// out single pixels instead.
// Drawn with the transparent things: out of the depth texture, with no
// occlusion painted on.
Shader "Wire and Warfare/Smoke Puff"
{
    Properties
    {
        _LightColor ("Above", Color) = (0.83, 0.82, 0.785, 1)
        _ShadeColor ("Below", Color) = (0.54, 0.54, 0.525, 1)
        _InsideColor ("Inside", Color) = (0.68, 0.675, 0.65, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.9
        _Edge ("Where the tones meet", Range(-1, 1)) = 0
        _Softness ("How softly they meet", Range(0.01, 1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #pragma target 4.5
        #pragma multi_compile_fog
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _LightColor;
            half4 _ShadeColor;
            half4 _InsideColor;
            half _Opacity;
            half _Edge;
            half _Softness;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 position : SV_POSITION;
            half3 normal : TEXCOORD0;
            half4 color : COLOR;
            float fog : TEXCOORD1;
            float away : TEXCOORD2;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.position = TransformObjectToHClip(input.position.xyz);
            output.normal = TransformObjectToWorldNormal(input.normal);
            output.color = input.color;
            output.fog = ComputeFogFactor(output.position.z);
            output.away = output.position.w;
            return output;
        }

        // The samples of this pixel the smoke covers whole, and the share of
        // the next one that is left over.
        uint Whole(float2 pixel, out half rest)
        {
            static const float spread[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            uint samples = GetRenderTargetSampleCount();
            float share = saturate(_Opacity) * samples;

            if (samples < 2)
            {
                uint2 at = uint2(pixel) & 3;
                rest = 0;
                return min((uint)floor(share + spread[at.y * 4 + at.x] / 16.0), samples);
            }

            uint whole = (uint)floor(share + 0.001);
            rest = max(0, share - whole);
            return whole;
        }
        ENDHLSL

        Pass
        {
            Name "Puffs"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            Blend Off
            Stencil
            {
                Ref 2
                WriteMask 2
                Pass Replace // the gas goes by its depth there (GasLayer)
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input, bool outside : SV_IsFrontFace, out uint coverage : SV_Coverage) : SV_Target
            {
                half rest;
                uint whole = Whole(input.position.xy, rest);
                coverage = (1u << whole) - 1u;
                if (whole == 0)
                    discard;

                // A little from the side, or the puffs would run together.
                half up = dot(normalize(input.normal), normalize(half3(0.35, 1, 0.25)));
                half3 color = lerp(_ShadeColor.rgb, _LightColor.rgb, smoothstep(_Edge - _Softness, _Edge + _Softness, up));
                color = outside ? color : _InsideColor.rgb;
                color = lerp(_InsideColor.rgb, color * input.color.rgb, max(0.06, smoothstep(2.5, 6.5, input.away)));
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        // The rest, in one plain tone: whichever puff is drawn first gives it.
        Pass
        {
            Name "Rest"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil
            {
                Ref 1
                ReadMask 1
                WriteMask 1
                Comp NotEqual
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input, out uint coverage : SV_Coverage) : SV_Target
            {
                half rest;
                coverage = 1u << Whole(input.position.xy, rest);
                if (rest < 0.01)
                    discard;

                return half4(MixFog(_InsideColor.rgb, input.fog), rest);
            }
            ENDHLSL
        }
    }
}
