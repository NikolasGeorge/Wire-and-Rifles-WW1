// The brook's and the canal's water: mud one sees through at the edge, darker where it is
// deep (told from the ground under it, dug or not), broken into slow flat facets that hold
// the sky, with scum where it stands and threads of light where it runs. The colours are on
// CanalWater.mat and Brook Water.mat.
Shader "Wire and Warfare/Stream"
{
    Properties
    {
        _BaseColor ("Deep", Color) = (0.16, 0.17, 0.12, 1)
        _Shallow ("Shallow", Color) = (0.27, 0.225, 0.15, 1)
        _Scum ("Scum", Color) = (0.2, 0.215, 0.09, 1)
        _ScumShare ("How much scum", Range(0, 1)) = 0.35
        _Flow ("How fast it runs east (m/s)", Range(0, 1.5)) = 0
        _Clear ("Metres one sees down", Range(0.01, 0.5)) = 0.07
        _Facet ("Size of a facet (m)", Range(0.1, 2)) = 0.55
        _Wave ("Height of the waves (m)", Range(0, 0.06)) = 0.022
        _Sky ("The sky in it", Color) = (0.4, 0.42, 0.41, 1)
        _Mirror ("How much sky is in it", Range(0, 1)) = 0.85
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-60" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Shallow, _Scum, _Sky;
                float _ScumShare, _Flow, _Clear, _Facet, _Wave, _Mirror;
            CBUFFER_END

            // uv: tens of metres along the brook and across it.
            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 clip : SV_POSITION; float3 world : TEXCOORD0; half fog : TEXCOORD1; float2 along : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.at.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.clip.z);
                o.along = v.uv * 10;
                return o;
            }

            float Dice(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Cloudy(float2 p)
            {
                float2 i = floor(p), f = p - i;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Dice(i), Dice(i + float2(1, 0)), f.x), lerp(Dice(i + float2(0, 1)), Dice(i + 1), f.x), f.y);
            }

            // A corner of a facet goes up and down by itself.
            float High(float2 cell) { return sin(Dice(cell) * 6.2832 + _Time.y * (0.7 + 0.9 * Dice(cell + 71.0))) * _Wave; }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = normalize(GetCameraPositionWS() - i.world);
                float2 drift = i.world.xz - float2(_Flow * _Time.y, 0);

                // How deep it is here.
                float2 screen = GetNormalizedScreenSpaceUV(i.clip);
                float raw = SampleSceneDepth(screen);
                #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                float3 bed = ComputeWorldSpacePosition(screen, raw, UNITY_MATRIX_I_VP);
                // A gun held before it is not its bed.
                float deep = LinearEyeDepth(raw, _ZBufferParams) < i.clip.w ? 0.3 : max(0, i.world.y - bed.y);

                // The facet this spot is on: a net of triangles, each corner with a height of its own.
                float2 s = drift / _Facet, cell = floor(s + (s.x + s.y) * 0.36602540);
                float2 inCell = s - cell + (cell.x + cell.y) * 0.21132487;
                float2 step1 = inCell.x > inCell.y ? float2(1, 0) : float2(0, 1);
                float2 b = step1 - 0.21132487, c = float2(0.57735027, 0.57735027);
                float h = High(cell);
                float3 one = float3(b.x * _Facet, High(cell + step1) - h, b.y * _Facet), two = float3(c.x * _Facet, High(cell + 1) - h, c.y * _Facet);
                float3 facet = cross(two, one);
                facet = normalize(facet.y < 0 ? -facet : facet);
                float blurred = saturate(max(fwidth(s.x), fwidth(s.y)) * 1.6 - 0.25);
                float3 normal = normalize(lerp(facet, float3(0, 1, 0), blurred));

                // Its colour.
                half through = 1 - exp(-deep / _Clear);
                float cloud = Cloudy(drift * 0.55) * 0.6 + Cloudy(drift * 2.1 + 9) * 0.4;
                half3 paint = lerp(_Shallow.rgb, _BaseColor.rgb, saturate(through * 1.25 - 0.3 + (cloud - 0.5) * 0.35));

                // Scum gathers along the edge and in rafts; it does not mirror.
                float raft = Cloudy(i.world.xz * 0.38 + float2(_Time.y * 0.012 + _Flow * _Time.y * -0.3, 3)) * 0.62 + Cloudy(drift * 3.3) * 0.38;
                half scum = smoothstep(0.02, 0.05, raft + 0.16 * exp(-deep * 14) - lerp(1.02, 0.5, _ScumShare)) * 0.85;
                paint = lerp(paint, _Scum.rgb * (0.8 + 0.4 * Dice(floor(drift * 9))), scum);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 light = SampleSH(normal) + sun.color * (sun.shadowAttenuation * saturate(dot(normal, sun.direction)));
                half3 colour = paint * light;

                // The sky in it.
                float3 seen = reflect(-view, normal);
                seen.y = abs(seen.y);
                half fresnel = 0.06 + 0.94 * pow(1 - saturate(dot(normal, view)), 3.2);
                half mirror = fresnel * _Mirror * (1 - scum * 0.85);
                // The same sky as in the shell holes' water; clouds go over it.
                colour = lerp(colour, _Sky.rgb * (0.72 + 0.56 * Cloudy(seen.xz * 2.4 + 40)), mirror);
                colour += sun.color * sun.shadowAttenuation * pow(saturate(dot(normal, normalize(view + sun.direction))), 420) * 0.8 * (1 - scum) * (1 - blurred);

                // Threads of light where it runs, a pale line where it ends.
                float2 run = float2(i.along.x - _Flow * _Time.y, i.along.y);
                float thread = Cloudy(float2(run.x * 1.1, run.y * 24 + 2.2 * Cloudy(run * 0.6)));
                colour += light * smoothstep(0.76, 0.95, thread) * saturate(_Flow * 3) * 0.014 * (1 - scum) * saturate(deep * 18);
                float edge = deep + 0.012 * sin(_Time.y * 0.9 + i.world.x * 1.3) + 0.02 * (cloud - 0.5);
                colour += light * _Shallow.rgb * 0.45 * smoothstep(0.034, 0.02, edge) * step(0.002, deep);

                half alpha = saturate(max(through * 1.05, mirror * 0.8 + scum * 0.6) * smoothstep(0, 0.012, deep));
                return half4(MixFog(colour, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
