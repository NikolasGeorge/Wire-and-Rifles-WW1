// Flat, solid drops in the colour the particle has (BloodSpray.cs): lighter
// where a side looks up.
Shader "WireAndWarfare/BloodDrop"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        Pass
        {
            Cull Off

            HLSLPROGRAM
            #pragma vertex Place
            #pragma fragment Paint
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Corner { float4 at : POSITION; float4 colour : COLOR; float3 normal : NORMAL; };
            struct Spot { float4 at : SV_POSITION; float4 colour : COLOR; float fog : TEXCOORD0; };

            Spot Place(Corner i)
            {
                Spot o;
                o.at = TransformObjectToHClip(i.at.xyz);
                o.colour = i.colour * (0.75 + 0.25 * TransformObjectToWorldNormal(i.normal).y);
                o.fog = ComputeFogFactor(o.at.z);
                return o;
            }

            half4 Paint(Spot i) : SV_Target { return half4(MixFog(i.colour.rgb, i.fog), 1); }
            ENDHLSL
        }
    }
}
