// The red marks over men shown up by a flare (SpotMarks.cs). Pass 0 notes in the
// stencil where a soldier can be seen; pass 1 draws the marks over everything
// but there.
Shader "WireAndWarfare/SpotMark"
{
    Properties { _FontTex ("Font", 2D) = "white" {} _IconTex ("Class signs, as distances", 2D) = "black" {} }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Men"
            ColorMask 0
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off
            Stencil { Ref 64 ReadMask 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex Place
            #pragma fragment Paint
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Place(float4 at : POSITION) : SV_POSITION { return TransformObjectToHClip(at.xyz); }
            half4 Paint() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "Marks"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            Stencil { Ref 64 ReadMask 64 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex Place
            #pragma fragment Paint
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_FontTex); SAMPLER(sampler_FontTex);
            TEXTURE2D(_IconTex); SAMPLER(sampler_IconTex);
            struct Corner { float4 at : POSITION; float4 colour : COLOR; float3 uv : TEXCOORD0; };
            struct Spot { float4 at : SV_POSITION; float4 colour : COLOR; float3 uv : TEXCOORD0; };

            Spot Place(Corner i)
            {
                Spot o;
                o.at = TransformWorldToHClip(i.at.xyz);
                o.colour = i.colour;
                o.uv = i.uv;
                return o;
            }

            half4 Paint(Spot i) : SV_Target
            {
                // z 1 = a letter out of the font; 2 and more = a class's sign, its edge where the
                // picture is as high as the rest of it.
                half letter = SAMPLE_TEXTURE2D(_FontTex, sampler_FontTex, i.uv.xy).a;
                float deep = SAMPLE_TEXTURE2D(_IconTex, sampler_IconTex, i.uv.xy).a, soft = max(fwidth(deep) * 0.7, 0.002);
                float sign = smoothstep(-soft, soft, deep - (i.uv.z - 2));
                return half4(i.colour.rgb, i.colour.a * (i.uv.z > 1.5 ? sign : letter));
            }
            ENDHLSL
        }
    }
}
