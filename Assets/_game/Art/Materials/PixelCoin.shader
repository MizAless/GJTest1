Shader "Game/Pixel Coin"
{
    Properties
    {
        _Pixels ("Pixels Across Coin", Range(12, 32)) = 18
        _Outline ("Outline", Color) = (0.32, 0.12, 0.07, 1)
        _Copper ("Copper", Color) = (0.73, 0.28, 0.08, 1)
        _Gold ("Gold", Color) = (1, 0.64, 0.13, 1)
        _Highlight ("Highlight", Color) = (1, 0.91, 0.46, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Back
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float _Pixels;
            fixed4 _Outline;
            fixed4 _Copper;
            fixed4 _Gold;
            fixed4 _Highlight;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 faceCoordinates : TEXCOORD0;
                float edge : TEXCOORD1;
            };

            Varyings Vert(appdata_full input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.faceCoordinates = input.texcoord.xy;
                output.edge = input.color.r;
                return output;
            }

            fixed3 CoinColor(Varyings input)
            {
                // Object-space cells stay attached to the metal during spins and pickups.
                float pixels = round(_Pixels);
                float2 cell = (floor((input.faceCoordinates + 0.5) * pixels) + 0.5) / pixels - 0.5;
                float diagonal = cell.y - cell.x;

                if (input.edge > 0.5)
                {
                    float groove = frac(atan2(cell.y, cell.x) * (12.0 / UNITY_TWO_PI));
                    return groove < 0.35 || diagonal < -0.22 ? _Copper.rgb : _Gold.rgb;
                }

                float radiusSquared = dot(cell, cell);
                if (radiusSquared > 0.45 * 0.45)
                {
                    return _Outline.rgb;
                }
                if (radiusSquared > 0.34 * 0.34)
                {
                    return diagonal > -0.08 ? _Highlight.rgb : _Copper.rgb;
                }

                // Recessed rim and a four-point mint stamp.
                if (radiusSquared > 0.29 * 0.29)
                {
                    return diagonal > 0.08 ? _Copper.rgb : _Gold.rgb;
                }

                float2 stamp = abs(cell);
                float longAxis = max(stamp.x, stamp.y);
                float shortAxis = min(stamp.x, stamp.y);
                if (longAxis < 0.05)
                {
                    return _Highlight.rgb;
                }
                if (longAxis + shortAxis * 2.5 < 0.18)
                {
                    return _Copper.rgb;
                }

                return diagonal > 0.23 ? _Highlight.rgb : _Gold.rgb;
            }
            fixed4 Frag(Varyings input) : SV_Target
            {
                return fixed4(CoinColor(input), 1);
            }
            ENDCG
        }
    }
}
