// Drifting clouds laid over the existing sky. Drawn on a dome round the
// camera, pushed to the far plane so it only shows where nothing else is
// drawn, premultiplied alpha so the sky (and its colours) shows through.
// The sky itself, ambient light and reflections are untouched.
//
// FrontAmbience sets _WW_FlashDir / _WW_Flash when a distant gun fires: a
// warm glow low in the sky that way, lighting the cloud bellies.
// Orthographic cameras (structure icons) skip it.
Shader "Wire and Warfare/Cloud Layer"
{
    Properties
    {
        _Coverage ("Coverage (higher = fewer clouds)", Range(0, 1)) = 0.5
        _Softness ("Edge softness", Range(0.01, 0.5)) = 0.18
        _Scale ("Scale", Float) = 1.3
        _Speed ("Drift (x, z per second)", Vector) = (0.004, 0.0015, 0, 0)
        _LitColour ("Lit colour", Color) = (0.98, 0.97, 0.94, 1)
        _ShadeColour ("Shade colour", Color) = (0.66, 0.69, 0.76, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.9
        _HorizonFade ("Horizon fade", Range(0.01, 0.5)) = 0.16
        _FlashColour ("Gun flash colour", Color) = (1, 0.6, 0.3, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-499" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Skybox" }

        Pass
        {
            Name "CloudLayer"
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Coverage;
                float _Softness;
                float _Scale;
                float4 _Speed;
                float4 _LitColour;
                float4 _ShadeColour;
                float _Opacity;
                float _HorizonFade;
                float4 _FlashColour;
            CBUFFER_END

            float4 _WW_FlashDir;
            float _WW_Flash;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 direction = normalize(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(GetCameraPositionWS() + direction * 50.0);
                #if UNITY_REVERSED_Z
                    output.positionCS.z = output.positionCS.w * 1e-6;
                #else
                    output.positionCS.z = output.positionCS.w * (1.0 - 1e-6);
                #endif
                output.direction = direction;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0.0;
                float amplitude = 0.5;

                [unroll]
                for (int k = 0; k < 5; k++)
                {
                    sum += amplitude * Noise(p);
                    p = p * 2.03 + 17.1;
                    amplitude *= 0.5;
                }

                return sum;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (unity_OrthoParams.w > 0.5)
                {
                    clip(-1.0);
                }

                float3 d = normalize(input.direction);
                float up = d.y;
                float2 uv = d.xz / (max(up, 0.0) + 0.12) * _Scale - _Time.y * _Speed.xy;

                float n = Fbm(uv);
                float density = smoothstep(_Coverage, _Coverage + _Softness, n);

                // Thicker cloud between here and the sun = the shaded side.
                Light sun = GetMainLight();
                float2 toSun = normalize(sun.direction.xz + 1e-4) * 0.15;
                float n2 = Fbm(uv + toSun);
                float lit = saturate(0.6 + (n - n2) * 3.5 + (1.0 - density) * 0.25);
                float3 colour = lerp(_ShadeColour.rgb, _LitColour.rgb, lit);

                float fade = smoothstep(0.0, _HorizonFade, up);
                float alpha = density * _Opacity * fade;

                // Distant gunfire: a glow low in the sky towards it.
                float2 flat = normalize(d.xz + 1e-5);
                float toward = saturate(dot(flat, _WW_FlashDir.xz));
                float glow = _WW_Flash * pow(toward, 6.0) * exp(-max(up, 0.0) * 7.0)
                    * smoothstep(-0.03, 0.02, up) * (0.3 + density);

                return half4(colour * alpha + _FlashColour.rgb * glow, alpha);
            }
            ENDHLSL
        }
    }
}
