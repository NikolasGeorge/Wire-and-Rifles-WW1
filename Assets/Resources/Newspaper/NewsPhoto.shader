// Any photograph, colour or not, as newspaper prints it: grey, hard, in dots
// of ink on the yellowed paper. Newspaper blits through it, once for a photo, every frame of a film.
Shader "Hidden/Wire and Warfare/News Photo"
{
    Properties
    {
        _MainTex ("Photo", 2D) = "white" {}
        _Crop ("Crop (scale, offset)", Vector) = (1, 1, 0, 0)
        _Size ("Size in pixels", Vector) = (1184, 660, 0, 0)
        _Paper ("Paper (sRGB)", Vector) = (0.86, 0.81, 0.69, 1)
        _Ink ("Ink (sRGB)", Vector) = (0.12, 0.11, 0.1, 1)
        _Dot ("Dot spacing in pixels", Float) = 4.2
        _Scope ("Scope circle, share of the height (0 = none)", Float) = 0
        _Light ("Light", Float) = 1
        _Hard ("Harder print, for a picture all of one tone", Float) = 0
        _Flash ("Flash (1 = white)", Float) = 0
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Crop, _Size, _Paper, _Ink;
            float _Dot, _Scope, _Light, _Flash, _Hard;

            fixed4 frag(v2f_img i) : SV_Target
            {
                float3 photo = tex2D(_MainTex, i.uv * _Crop.xy + _Crop.zw).rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                photo = LinearToGammaSpace(photo);
                #endif
                float grey = dot(photo, float3(0.3, 0.59, 0.11));
                grey = lerp(grey, saturate((grey - 0.42) * 2.4 + 0.38), _Hard);
                grey = pow(smoothstep(0.0, 0.92, grey * _Light), 0.6);

                // Through a scope: ScopeView's circle, crosshair and post.
                if (_Scope > 0)
                {
                    float2 p = (i.uv - 0.5) * _Size.xy / (_Size.y * 0.5 * _Scope); // 1 on the circle
                    float d = length(p);
                    float2 a = abs(p);
                    float thin = 2.2 / (_Size.y * _Scope);
                    float cross = max(a.y < thin && a.x > 0.08, a.x < thin && p.y > 0.08);
                    float mark = max(cross, a.x < 0.018 && p.y < 0);
                    grey *= 1 - max(smoothstep(0.97, 1, d), 0.45 * smoothstep(0.7, 0.97, d));
                    grey *= 1 - 0.9 * mark;
                }

                grey = lerp(grey, 1, _Flash);

                // The screen of dots, turned 45 degrees; the tone sets their size.
                float2 at = i.uv * _Size.xy / _Dot;
                at = float2(at.x + at.y, at.x - at.y) * 0.7071;
                float2 cell = cos(at * 6.2832);
                float dots = (cell.x + cell.y) * 0.25 + 0.5;
                float print = lerp(grey, smoothstep(-0.28, 0.28, grey - dots), 0.38);

                // Edges printed a little thin.
                float2 edge = min(i.uv, 1 - i.uv) * _Size.xy;
                print = lerp(1, print, 0.7 + 0.3 * saturate(min(edge.x, edge.y) / 14));

                float3 colour = lerp(_Ink.rgb, _Paper.rgb, print);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                colour = GammaToLinearSpace(colour);
                #endif
                return fixed4(colour, 1);
            }
            ENDCG
        }
    }
}
