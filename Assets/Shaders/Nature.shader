// Trees, rocks, grass, reeds, brambles, leaves (NatureSetup.cs): the colour is on the corners,
// one picture lays bark, wood grain or stone over it, and the wind moves what may move.
// Vertex colour: rgb as painted (sRGB), a = how far the wind takes it. UV 0: xy on the
// picture, z = 0 bark, 1 wood, 2 stone, 3 none.
Shader "Wire and Warfare/Nature"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _Grain ("Bark, wood, stone", 2D) = "grey" {}
        _GrainDepth ("How deep the grain is", Range(0, 1.5)) = 1
        _Sway ("Metres it sways", Range(0, 0.5)) = 0.05
        _Gusts ("How fast", Range(0.2, 4)) = 1.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Hidden side", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _GrainDepth;
            float _Sway;
            float _Gusts;
            float _Cull;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            half4 color : COLOR;
            float4 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 position : SV_POSITION;
            float3 world : TEXCOORD0;
            half3 normal : TEXCOORD1;
            half3 color : TEXCOORD2;
            float3 uv : TEXCOORD3;
            half fog : TEXCOORD4;
        };

        // Gusts that run over the country from the west, and a shiver of its own.
        float3 Blown(float3 world, half much)
        {
            float t = _Time.y * _Gusts, along = world.x * 0.09 + world.z * 0.05;
            float gust = 0.55 + 0.45 * sin(t * 0.55 - along * 2.0) * sin(t * 0.23 - along);
            float lean = gust * (0.55 + 0.45 * sin(t * 1.9 + dot(world, float3(1.7, 0.6, 2.3))));
            float aside = 0.35 * sin(t * 2.7 + dot(world, float3(2.9, 1.1, -1.9)));
            float2 way = float2(0.86, 0.5);
            float2 push = (way * lean + way.yx * float2(-1, 1) * aside * gust) * (much * _Sway);
            return world + float3(push.x, -0.35 * dot(push, push) / max(_Sway, 0.001), push.y);
        }

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            output.world = Blown(TransformObjectToWorld(input.position.xyz), input.color.a);
            output.position = TransformWorldToHClip(output.world);
            output.normal = TransformObjectToWorldNormal(input.normal);
            output.color = SRGBToLinear(input.color.rgb) * _BaseColor.rgb;
            output.uv = input.uv.xyz;
            output.fog = ComputeFogFactor(output.position.z);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);

            half4 Frag(Varyings input) : SV_Target
            {
                // Leaves and blades are lit alike from either side: the light comes through them.
                half3 normal = normalize(input.normal);

                half3 grain = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, input.uv.xy).rgb;
                half shade = input.uv.z < 0.5 ? grain.r : input.uv.z < 1.5 ? grain.g : input.uv.z < 2.5 ? grain.b : 0.5;
                half3 paint = input.color * max(0.12, 1 + (shade * 2 - 1) * _GrainDepth);

                InputData data = (InputData)0;
                data.positionWS = input.world;
                data.positionCS = input.position;
                data.normalWS = normal;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.world);
                data.shadowCoord = TransformWorldToShadowCoord(input.world);
                data.fogCoord = InitializeInputDataFog(float4(input.world, 1.0), input.fog);
                data.bakedGI = SampleSH(normal);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.position);
                data.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(data, paint, 0.0h, half3(0, 0, 0), 0.0h, 1.0h, half3(0, 0, 0), 1.0h);
                color.rgb = MixFog(color.rgb, data.fogCoord);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            float4 VertShadow(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 world = Blown(TransformObjectToWorld(input.position.xyz), input.color.a), normal = TransformObjectToWorldNormal(input.normal);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 towards = normalize(_LightPosition - world);
                #else
                float3 towards = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, normal, towards)));
            }

            half4 FragShadow() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            #pragma multi_compile_instancing
            half FragDepth(Varyings input) : SV_Target { return input.position.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragNormals
            #pragma multi_compile_instancing
            half4 FragNormals(Varyings input) : SV_Target { return half4(NormalizeNormalPerPixel(input.normal), 0); }
            ENDHLSL
        }
    }
}
