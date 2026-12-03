Shader "RickysSoftware/TerrainStamp"
{
    Properties
    {
        _MainTex ("Terrain", 2D) = "white" {}
        _BrushTex ("Brush", 2D) = "white" {}

        _StampParams ("Stamp Params", Vector) = (1, 0, 0, 0)
        _InvertBrush ("Invert Brush", Float) = 1
        _BlurRadius ("Blur Radius", Range(0, 4)) = 2
        _EdgePower ("Edge Power", Range(0.25, 8)) = 2
        _DetailPower ("Detail Power", Range(0.25, 8)) = 2
    }

    SubShader
    {
        Pass
        {
            ZTest Always
            Cull Off
            ZWrite Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            sampler2D _BrushTex;
            float4 _BrushTex_TexelSize;

            float4 _StampParams;
            float _InvertBrush;
            float _BlurRadius;
            float _EdgePower;
            float _DetailPower;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            float CleanBrush(float value)
            {
                const float cutoff = 0.025;
                return saturate((value - cutoff) / (1.0 - cutoff));
            }

            float SampleBrushBlur(float2 uv)
            {
                float2 texel = _BrushTex_TexelSize.xy * max(1.0, _BlurRadius);

                float sum = 0.0;
                float weightSum = 0.0;

                for (int y = -2; y <= 2; y++)
                {
                    for (int x = -2; x <= 2; x++)
                    {
                        float2 offset = float2(x, y);
                        float distSq = dot(offset, offset);

                        float weight = exp(-distSq * 0.55);

                        float2 sampleUV = uv + offset * texel;
                        float sample = tex2D(_BrushTex, sampleUV).r;

                        sum += sample * weight;
                        weightSum += weight;
                    }
                }

                return sum / max(weightSum, 0.0001);
            }

            float4 frag(v2f i) : SV_Target
            {
                float currentHeight = tex2D(_MainTex, i.uv).r;

                float brush = SampleBrushBlur(i.uv);

                if (_InvertBrush > 0.5)
                {
                    brush = 1.0 - brush;
                }

                brush = CleanBrush(brush);
                brush = smoothstep(0.0, 1.0, brush);
                brush = pow(brush, _DetailPower);

                float2 centered = (i.uv - 0.5) * 2.0;
                float radial = saturate(1.0 - dot(centered, centered));
                radial = pow(radial, _EdgePower);

                float mask = saturate(brush * radial);
                mask = smoothstep(0.0, 1.0, mask);

                float globalStrength = saturate(_StampParams.x);
                float targetHeight = saturate(_StampParams.y);

                float strength = mask * globalStrength;

                float result = lerp(currentHeight, targetHeight, strength);

                return float4(result, 0.0, 0.0, 1.0);
            }
            ENDCG
        }
    }

    FallBack Off
}