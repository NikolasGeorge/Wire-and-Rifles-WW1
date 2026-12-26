// Gas, one puff after the other, into a picture of its own half as wide and high as the screen
// (GasLayer; GasLayer.shader lays that over the view). No surface anywhere: how much gas there is
// between the eye and what lies behind it is reckoned out for every point, through a ball drawn out
// flat, so it is thin at its edge, runs softly into the ground and round whoever stands in it, and is the
// same from inside. A noise that drifts eats into it from its edge: that gives billows and wisps.
// The mesh only covers the ball; the furthest puff is drawn first.
Shader "Wire and Warfare/Gas Puff"
{
    Properties
    {
        _LightColor ("Where the light falls", Color) = (0.76, 0.74, 0.36, 1)
        _MidColor ("Between", Color) = (0.55, 0.57, 0.24, 1)
        _ShadeColor ("Below and behind", Color) = (0.3, 0.34, 0.13, 1)
        _Opacity ("Never more than this, however thick", Range(0, 1)) = 0.8
        _Density ("Density", Range(0, 4)) = 1
        [NoScaleOffset] _Noise ("Billows (r), wisps (g)", 3D) = "gray" {}
        _Billow ("Metres of a billow", Range(1, 20)) = 7
        _Wisp ("Metres of a wisp", Range(0.3, 8)) = 2.2
        _Flat ("How flat they lie", Range(0.5, 4)) = 1.4
        _Erode ("How far they eat in", Range(0, 1.5)) = 0.75
        _WispShare ("Share of the wisps in it", Range(0, 1)) = 0.35
        _Soft ("How softly it ends", Range(0.02, 1)) = 0.4
        _Relief ("How strongly the light picks them out", Range(0, 6)) = 2
        _Tones ("0 = tones run into each other, 1 = painted ones", Range(0, 1)) = 0.3
        _Drift ("Metres a second, and how fast it boils (w)", Vector) = (0.25, 0.03, 0.12, 0.05)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Gas"
            Tags { "LightMode" = "GasPuff" }
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:ParticleInstancingSetup
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ParticlesInstancing.hlsl"
            #include "GasDepth.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LightColor, _MidColor, _ShadeColor;
                float4 _Drift;
                half _Opacity;
                float _Density, _Billow, _Wisp, _Flat, _Erode, _WispShare, _Soft, _Relief, _Tones;
            CBUFFER_END

            TEXTURE3D(_Noise);
            SAMPLER(sampler_Noise);

            // Every puff is drawn as an instance: where it is and how large is in its matrix, how much of it is
            // there yet, or still, in the alpha of its colour.
            struct Attributes
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 at : TEXCOORD0;
                nointerpolation float4 centre : TEXCOORD1; // w: how much of it there is
                nointerpolation float2 size : TEXCOORD2;   // across and high
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float4x4 place = GetObjectToWorldMatrix();
                output.at = TransformObjectToWorld(input.position.xyz);
                output.position = TransformWorldToHClip(output.at);
                output.centre = float4(place._m03_m13_m23, 1);
                output.size = float2(length(place._m00_m10_m20), length(place._m01_m11_m21));
                #if defined(UNITY_PARTICLE_INSTANCING_ENABLED)
                    output.centre.w = (unity_ParticleInstanceData[unity_InstanceID].color >> 24) / 255.0;
                #endif
                return output;
            }

            float Billows(float3 at, float point1) // point1: metres that one point of the picture covers there
            {
                float3 flow = _Drift.xyz * _Time.y;
                float3 lie = float3(1, _Flat, 1);
                float2 large = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, (at - flow) * lie / _Billow * 0.25, log2(max(1, point1 * 16 / _Billow))).rg;
                // The small ones are carried about by the large: it curls.
                float3 curl = float3(large.r - 0.5, 0, large.g - 0.5) * _Wisp * 0.6;
                float small = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, (at + curl - flow * 1.7 + float3(0, -_Time.y * _Drift.w, 0)) * lie / _Wisp * 0.125, log2(max(1, point1 * 8 / _Wisp))).g;
                float fine = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, (at + curl * 0.5 - flow * 2.3) * lie / _Wisp * 0.4, log2(max(1, point1 * 25.6 / _Wisp))).g;
                return lerp(large.r, small, _WispShare) + (fine - 0.5) * 0.24;
            }

            void Frag(Varyings input, out half4 gas : SV_Target0, out float2 depth : SV_Target1)
            {
                float3 eye = _WorldSpaceCameraPos;
                float3 ahead = -UNITY_MATRIX_V[2].xyz;
                float3 way = input.at - eye;
                way /= dot(way, ahead); // a metre of depth
                float3 half1 = 2.0 / max(0.05, input.size.xyx);
                float3 o = (eye - input.centre.xyz) * half1, d = way * half1;
                float a = dot(d, d), b = dot(o, d), c = dot(o, o) - 1;
                float root = b * b - a * c;
                clip(root);
                root = sqrt(root);
                float behind = GasSceneDepth(GasPixel(input.position.xy));
                float from = max((-b - root) / a, _ProjectionParams.y), to = min((-b + root) / a, behind);
                clip(to - from);

                // Where it is thickest on the way, and a point nearer to its front to look at.
                float most = clamp(-b / a, from, to);
                float3 inside = o + d * most;
                float seenAt = lerp(from, most, 0.55);
                float3 at = eye + way * seenAt;
                float3 round = o + d * from; // on the ball: which way it faces there

                float point1 = seenAt * 2 / (abs(UNITY_MATRIX_P._m11) * _WW_GasSize.w);
                float eaten = Billows(at, point1);
                // Pushed out of shape, or a small one would be seen to be a ball.
                float3 push = (SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, at / (input.size.x * 2.2) + 0.37, 0).rgr - 0.5) * float3(0.7, 0.45, -0.7);
                float core = 1 - dot(inside + push, inside + push);
                float rim = 1 - dot(inside, inside);
                float thick = smoothstep(0, _Soft, min(core * 1.3 - eaten * _Erode, rim * 2.5));
                float metres = (to - from) * length(way);
                thick *= input.centre.w;
                float alpha = 1 - exp(-thick * metres * _Density * 0.55);
                clip(alpha - 0.003);

                // Light from above and a little from the side; hollows and undersides are dark.
                float3 sun = normalize(float3(0.4, 1, 0.25));
                float toLight = eaten - Billows(at + sun * _Wisp * 0.35, point1);
                float up = dot(normalize(round * float3(1, 1.4, 1) + float3(0, 0.001, 0)), sun);
                float lit = saturate(0.52 + up * 0.4 - toLight * _Relief + (0.5 - eaten) * 0.25);
                float painted = (smoothstep(0.3, 0.36, lit) + smoothstep(0.6, 0.66, lit)) * 0.5;
                lit = lerp(lit, painted, _Tones);
                half3 color = lit < 0.5 ? lerp(_ShadeColor.rgb, _MidColor.rgb, lit * 2) : lerp(_MidColor.rgb, _LightColor.rgb, lit * 2 - 1);

                float4 clipAt = TransformWorldToHClip(at);
                color = MixFog(color, ComputeFogFactor(clipAt.z));
                gas = half4(color * alpha, alpha);
                depth = float2(seenAt * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
