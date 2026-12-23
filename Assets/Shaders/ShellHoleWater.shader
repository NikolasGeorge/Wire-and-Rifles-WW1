// Rain in a shell hole (MapBuilder.Puddles.cs): muddy where one looks down into it, the sky
// in it where one looks along it. No textures; the colours are on Shell Hole Water.mat.
Shader "Wire/ShellHoleWater"
{
    Properties
    {
        _Mud ("Looking down", Color) = (0.135, 0.115, 0.085, 1)
        _Sky ("Looking along", Color) = (0.4, 0.42, 0.41, 1)
        _Least ("Sky, looking down", Range(0, 1)) = 0.1
        _Bend ("How soon it turns to sky", Range(1, 6)) = 3.2
        _Ripple ("Ripples", Range(0, 0.2)) = 0.06
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Mud, _Sky;
                half _Least, _Bend, _Ripple;
            CBUFFER_END

            struct Attributes { float4 at : POSITION; };
            struct Varyings { float4 clip : SV_POSITION; float3 world : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.at.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = normalize(GetCameraPositionWS() - i.world);
                float2 p = i.world.xz * 5.0 + _Time.y * float2(0.7, 0.45);
                half ripple = (sin(p.x + 1.7 * sin(p.y * 0.8)) + sin(p.y * 1.3 - p.x * 0.6)) * 0.5h * _Ripple;
                half sky = _Least + (1.0h - _Least) * pow(1.0h - saturate(view.y), _Bend);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 mud = _Mud.rgb * (0.55h + 0.45h * sun.shadowAttenuation);
                half3 colour = lerp(mud, _Sky.rgb, saturate(sky + ripple));
                return half4(MixFog(colour, i.fog), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Mud, _Sky;
                half _Least, _Bend, _Ripple;
            CBUFFER_END

            float4 Vert(float4 at : POSITION) : SV_POSITION { return TransformObjectToHClip(at.xyz); }
            half4 Frag() : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
}
