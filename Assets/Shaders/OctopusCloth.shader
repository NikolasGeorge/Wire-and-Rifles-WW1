// The Flame Trooper's cloak, which takes on the look of what is behind him like an octopus
// (OctopusCloak): patch by patch from its own colour (_BaseColor) to the picture of what he
// hides from the player's eyes. That picture is lit and fogged already, so it is shown as it
// is, but for the folds of the cloth. UV 3 = where the cloth lies as he stands, in metres, so
// that the patches stay on it as he moves (SoldierAnimationSetup.Octopus.cs).
Shader "Wire and Warfare/Octopus Cloth"
{
    Properties
    {
        _BaseColor ("Its own colour", Color) = (0.5, 0.5, 0.5, 1)
        _Strength ("At most so much of the other", Range(0, 1)) = 0.94
        _Blur ("How blurred it is", Range(0, 5)) = 1.4
        _Small ("Patches to a metre", Float) = 20
        _Large ("Clusters to a metre", Float) = 7
        _Soft ("How softly a patch turns", Range(0.02, 1)) = 0.09
        _Rim ("Dark edge as it turns", Range(0, 1)) = 0.45
        _Uneven ("Patches of different shade", Range(0, 1)) = 0.06
        _Fold ("Light and shade of the folds", Range(0, 1)) = 0.36
        _Light ("The light on the cloth itself", Range(0, 1)) = 0
        _Edge ("Darker where the cloth turns away", Range(0, 1)) = 0
        _Keep ("Seams, hem and burns still seen", Range(0, 1)) = 0
        _Own ("Share of the patches that stay as they are", Range(0, 1)) = 0
        [HideInInspector] _Shade ("This part's shade against the cloth's", Float) = 1
        [HideInInspector] _Blend ("How far it has changed", Float) = 0
        [HideInInspector] _Behind ("What is behind him", 2D) = "grey" {}
        [HideInInspector] _Before ("The same, a moment ago", 2D) = "grey" {}
        [HideInInspector] _Turn ("From the one to the other", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4x4 _BehindFrom;
            float4x4 _BeforeFrom;
            half4 _BaseColor;
            float _Blend;
            float _Turn;
            float _Strength;
            float _Blur;
            float _Small;
            float _Large;
            float _Soft;
            float _Rim;
            float _Uneven;
            float _Fold;
            float _Light;
            float _Edge;
            float _Keep;
            float _Own;
            float _Shade;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float3 rest : TEXCOORD3;
        };

        struct Varyings
        {
            float4 position : SV_POSITION;
            float3 world : TEXCOORD0;
            half3 normal : TEXCOORD1;
            float3 rest : TEXCOORD2;
            half fog : TEXCOORD3;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.world = TransformObjectToWorld(input.position.xyz);
            output.position = TransformWorldToHClip(output.world);
            output.normal = TransformObjectToWorldNormal(input.normal);
            output.rest = input.rest;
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            TEXTURE2D(_Behind); SAMPLER(sampler_Behind);
            TEXTURE2D(_Before);

            float3 Dice(float3 cell)
            {
                float3 p = frac(cell * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // Patches so many to a metre: each its own number, 0 to 1.
            float Patch(float3 at, float many)
            {
                float3 p = at * many, cell = floor(p), inside = p - cell;
                float nearest = 9, number = 0;
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                {
                    float3 next = float3(x, y, z), dice = Dice(cell + next), way = next + dice - inside;
                    float far = dot(way, way);
                    if (far < nearest) { nearest = far; number = frac(dice.x * 7.31 + dice.y * 3.17); }
                }
                return number;
            }

            float2 Seen(float4x4 from, float3 world)
            {
                float4 at = mul(from, float4(world, 1));
                return at.xy / max(at.w, 0.01) * 0.5 + 0.5;
            }

            // What lies behind here; every patch a little beside the mark and of its own shade.
            half3 Behind(Varyings input, float number, half3 lit, half3 view)
            {
                float2 beside = (frac(number * float2(57.3, 91.7)) - 0.5) * (0.03 + 0.015 * _Blur);
                half3 now = SAMPLE_TEXTURE2D_LOD(_Behind, sampler_Behind, Seen(_BehindFrom, input.world) + beside, _Blur).rgb;
                half3 was = SAMPLE_TEXTURE2D_LOD(_Before, sampler_Behind, Seen(_BeforeFrom, input.world) + beside, _Blur).rgb;
                half3 paint = lerp(was, now, smoothstep(number * 0.6, number * 0.6 + 0.4, _Turn));
                half fold = 1.02 - 0.72 * _Fold + _Fold * saturate(dot(normalize(input.normal), GetMainLight().direction) * 0.5 + 0.5);
                half3 normal = normalize(input.normal), sun = GetMainLight().color;

                // As light or dark as cloth is there, against level ground in the open: its folds, the shadow in them and of what hangs on him.
                half level = Luminance(sun * saturate(GetMainLight().direction.y) + SampleSH(half3(0, 1, 0))), here = Luminance(lit) / max(Luminance(_BaseColor.rgb), 0.01);
                fold = lerp(fold, clamp(here / max(level, 0.01), 0.3, 1.45), _Light);
                fold *= 1 - _Edge * pow(1 - saturate(dot(normal, view)), 2.5);
                return paint * fold * lerp(1, _Shade, _Keep) * (1 - _Uneven + 2 * _Uneven * frac(number * 33.1));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                InputData data = (InputData)0;
                data.positionWS = input.world;
                data.positionCS = input.position;
                data.normalWS = normalize(input.normal);
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.world);
                data.shadowCoord = TransformWorldToShadowCoord(input.world);
                data.fogCoord = InitializeInputDataFog(float4(input.world, 1.0), input.fog);
                data.bakedGI = SampleSH(data.normalWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.position);
                data.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(data, _BaseColor.rgb, 0.0h, half3(0, 0, 0), 0.0h, 1.0h, half3(0, 0, 0), 1.0h);
                half3 lit = color.rgb;
                color.rgb = MixFog(color.rgb, data.fogCoord);

                if (_Blend > 0.001)
                {
                    // In clusters, and within them one patch after the other.
                    float small = Patch(input.rest + 5.3, _Small), turn = 0.45 * Patch(input.rest, _Large) + 0.55 * small;
                    float changed = smoothstep(turn, turn + _Soft, _Blend * (1 + _Soft)) * step(_Own, frac(small * 17.3)), rim = changed * (1 - changed) * 4;
                    color.rgb = lerp(color.rgb, Behind(input, small, lit, data.viewDirectionWS), changed * _Strength) * (1 - _Rim * rim);
                }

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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            float4 VertShadow(Attributes input) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(input.position.xyz), normal = TransformObjectToWorldNormal(input.normal);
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
            half4 FragNormals(Varyings input) : SV_Target { return half4(NormalizeNormalPerPixel(input.normal), 0); }
            ENDHLSL
        }
    }
}
