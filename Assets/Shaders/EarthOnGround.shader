// Earth heaped up on the ground (the dugout): painted with the ground's own layers, just
// as they lie at that spot of the world, so that it has no paint of its own to stand out.
// Where it runs out it also takes the ground's normals: no seam. Higher up the grass gives
// way to bare earth. DugoutFittings hands it the terrain (_Grounded 1); without one (the
// blueprint, the build menu's picture) it is bare earth all over.
// Vertex colour: r = as good as on the ground, g = how bare.
Shader "Wire and Warfare/Earth On Ground"
{
    Properties
    {
        _Bare ("Bare earth", 2D) = "grey" {}
        [Normal] _BareNormal ("Its relief", 2D) = "bump" {}
        _BareTile ("Metres to a picture", Float) = 5
        [HideInInspector] _Control ("Where which layer lies", 2D) = "black" {}
        [HideInInspector] _GroundNormal ("The ground's normals", 2D) = "bump" {}
        [HideInInspector] _Layer0 ("Layer 0", 2D) = "grey" {}
        [HideInInspector] _Layer1 ("Layer 1", 2D) = "grey" {}
        [HideInInspector] _Layer2 ("Layer 2", 2D) = "grey" {}
        [HideInInspector] _Layer3 ("Layer 3", 2D) = "grey" {}
        [HideInInspector] [Normal] _Relief0 ("Relief 0", 2D) = "bump" {}
        [HideInInspector] [Normal] _Relief1 ("Relief 1", 2D) = "bump" {}
        [HideInInspector] [Normal] _Relief2 ("Relief 2", 2D) = "bump" {}
        [HideInInspector] [Normal] _Relief3 ("Relief 3", 2D) = "bump" {}
        [HideInInspector] _Tiles ("Metres to a picture", Vector) = (5, 5, 5, 5)
        [HideInInspector] _Frame ("Corner and size of the ground", Vector) = (0, 0, 1, 1)
        [HideInInspector] _Grounded ("Lies on a terrain", Float) = 0
        [HideInInspector] _HasNormals ("Its normals are there", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Tiles;
            float4 _Frame;
            float4 _Control_TexelSize;
            float4 _GroundNormal_TexelSize;
            float _BareTile;
            float _Grounded;
            float _HasNormals;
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
            float3 world : TEXCOORD0;
            half3 normal : TEXCOORD1;
            half2 lies : TEXCOORD2;
            half fog : TEXCOORD3;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.world = TransformObjectToWorld(input.position.xyz);
            output.position = TransformWorldToHClip(output.world);
            output.normal = TransformObjectToWorldNormal(input.normal);
            output.lies = input.color.rg;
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

            TEXTURE2D(_Bare); SAMPLER(sampler_Bare);
            TEXTURE2D(_BareNormal);
            TEXTURE2D(_Control); SAMPLER(sampler_Control);
            TEXTURE2D(_GroundNormal);
            TEXTURE2D(_Layer0); TEXTURE2D(_Layer1); TEXTURE2D(_Layer2); TEXTURE2D(_Layer3);
            TEXTURE2D(_Relief0); TEXTURE2D(_Relief1); TEXTURE2D(_Relief2); TEXTURE2D(_Relief3);

            // Laid on from above as the ground's is, and from the side where it is steep.
            static float2 above, alongX, alongZ;
            static half3 from;

            half3 Paint(TEXTURE2D_PARAM(map, used), float tile)
            {
                return SAMPLE_TEXTURE2D(map, used, above / tile).rgb * from.y + SAMPLE_TEXTURE2D(map, used, alongX / tile).rgb * from.x
                    + SAMPLE_TEXTURE2D(map, used, alongZ / tile).rgb * from.z;
            }

            // How far the relief leans the normal, along the world's axes.
            half3 Lean(TEXTURE2D_PARAM(map, used), float tile)
            {
                half3 top = UnpackNormal(SAMPLE_TEXTURE2D(map, used, above / tile)), x = UnpackNormal(SAMPLE_TEXTURE2D(map, used, alongX / tile)),
                    z = UnpackNormal(SAMPLE_TEXTURE2D(map, used, alongZ / tile));
                return half3(top.x, 0, top.y) * from.y + half3(0, x.y, x.x) * from.x + half3(z.x, z.y, 0) * from.z;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normal);
                float2 ground = (input.world.xz - _Frame.xy) / _Frame.zw;
                half onGround = saturate(input.lies.x) * _Grounded;

                if (_HasNormals > 0.5)
                {
                    float2 at = (ground * (_GroundNormal_TexelSize.zw - 1.0) + 0.5) * _GroundNormal_TexelSize.xy;
                    half3 its = normalize(SAMPLE_TEXTURE2D_LOD(_GroundNormal, sampler_Control, at, 0).rgb * 2 - 1);
                    normal = normalize(lerp(normal, its, smoothstep(0, 1, onGround)));
                }

                above = input.world.xz - _Frame.xy;
                alongX = input.world.zy;
                alongZ = input.world.xy;
                from = pow(abs(normal), 5) * half3(1, 3, 1);
                from /= from.x + from.y + from.z;
                from = lerp(from, half3(0, 1, 0), onGround);

                half3 paint = Paint(TEXTURE2D_ARGS(_Bare, sampler_Bare), _BareTile);
                half3 lean = Lean(TEXTURE2D_ARGS(_BareNormal, sampler_Bare), _BareTile);

                if (_Grounded > 0.5)
                {
                    half4 lies = SAMPLE_TEXTURE2D_LOD(_Control, sampler_Control, (ground * (_Control_TexelSize.zw - 1.0) + 0.5) * _Control_TexelSize.xy, 0);
                    half3 its = Paint(TEXTURE2D_ARGS(_Layer0, sampler_Bare), _Tiles.x) * lies.x + Paint(TEXTURE2D_ARGS(_Layer1, sampler_Bare), _Tiles.y) * lies.y
                        + Paint(TEXTURE2D_ARGS(_Layer2, sampler_Bare), _Tiles.z) * lies.z + Paint(TEXTURE2D_ARGS(_Layer3, sampler_Bare), _Tiles.w) * lies.w;
                    half3 itsLean = Lean(TEXTURE2D_ARGS(_Relief0, sampler_Bare), _Tiles.x) * lies.x + Lean(TEXTURE2D_ARGS(_Relief1, sampler_Bare), _Tiles.y) * lies.y
                        + Lean(TEXTURE2D_ARGS(_Relief2, sampler_Bare), _Tiles.z) * lies.z + Lean(TEXTURE2D_ARGS(_Relief3, sampler_Bare), _Tiles.w) * lies.w;
                    half bare = saturate(input.lies.y);
                    paint = lerp(its, paint, bare);
                    lean = lerp(itsLean, lean, bare);
                }

                InputData data = (InputData)0;
                data.positionWS = input.world;
                data.positionCS = input.position;
                data.normalWS = normalize(normal + lean);
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.world);
                data.shadowCoord = TransformWorldToShadowCoord(input.world);
                data.fogCoord = InitializeInputDataFog(float4(input.world, 1.0), input.fog);
                data.bakedGI = SampleSH(data.normalWS);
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
