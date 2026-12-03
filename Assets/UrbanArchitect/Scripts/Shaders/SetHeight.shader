Shader "RickysSoftware/SetHeight"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _BrushTex ("Brush", 2D) = "white" {}
        _BrushParams ("Brush Params", Vector) = (0, 0, 0, 0)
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
                float2 brushUV : TEXCOORD1;
                float4 vertex : SV_POSITION;
            };

            Texture2D _MainTex;
            SamplerState sampler_MainTex;
            float4 _MainTex_TexelSize;

            sampler2D _BrushTex;
            float4 _BrushTex_TexelSize;
            float4x4 _BrushTransform;
            float4 _BrushParams;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.brushUV = mul((float3x3)_BrushTransform, float3(v.texcoord.xy, 1)).xy;
                return o;
            }

            float CleanBrush(float b)
            {
                const float cutoff = 0.025;
                return saturate((b - cutoff) / (1.0 - cutoff));
            }

            float4 frag(v2f i) : SV_Target
            {
                float currentHeight = _MainTex.Sample(sampler_MainTex, i.uv).r;

                float2 brushUV = i.brushUV;

                // Raw brush value at this pixel.
                // _BrushTransform maps terrain UV to brush UV in 0-1 brush texture space.
                // The brush texture has a circular falloff (white center, black edges),
                // so pixels outside the brush circle naturally get zero strength.
                float rawBrush = tex2D(_BrushTex, brushUV).a;

                if (rawBrush <= 0.025)
                {
                    return float4(currentHeight, 0.0, 0.0, 1.0);
                }

                rawBrush = CleanBrush(rawBrush);

                // Smooth the brush a little, but don't let it grow beyond the raw brush area.
                float smoothBrush = 0.0;
                float brushWeightTotal = 0.0;

                const int brushRadius = 3;
                const float brushRadiusF = 3.0;

                for (int bx = -brushRadius; bx <= brushRadius; bx++)
                {
                    for (int by = -brushRadius; by <= brushRadius; by++)
                    {
                        float2 offset = float2(bx, by);
                        float distSq = dot(offset, offset);

                        if (distSq > brushRadiusF * brushRadiusF)
                            continue;

                        float2 bUV = brushUV + offset * _BrushTex_TexelSize.xy;

                        if (bUV.x < 0.0 || bUV.x > 1.0 || bUV.y < 0.0 || bUV.y > 1.0)
                            continue;

                        float sampleBrush = tex2D(_BrushTex, bUV).a;
                        sampleBrush = CleanBrush(sampleBrush);

                        float weight = exp(-distSq * 0.35);

                        smoothBrush += sampleBrush * weight;
                        brushWeightTotal += weight;
                    }
                }

                smoothBrush /= max(brushWeightTotal, 0.0001);

                // Keep the edge from spreading outward.
                float strength = min(smoothBrush, rawBrush);

                // Apply strength as an opacity multiplier (0-1).
                // This preserves the brush texture's natural circular falloff.
                strength *= _BrushParams.x;

                if (strength <= 0.0001)
                {
                    return float4(currentHeight, 0.0, 0.0, 1.0);
                }

                float setHeight = _BrushParams.y;

                // True flattening:
                // blend directly toward the target height instead of averaging terrain.
                float result = lerp(currentHeight, setHeight, strength);

                return float4(result, 0.0, 0.0, 1.0);
            }

            ENDCG
        }
    }

    FallBack Off
}