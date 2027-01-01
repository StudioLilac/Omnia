Shader "Omnia/Harpoon Pressure Gauge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Gauge Face", 2D) = "white" {}
        _Charge ("Charge", Range(0, 1.1)) = 0
        _NeedleColor ("Needle Color", Color) = (0, 1, 0, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "DisableBatching" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float _Charge;
                half4 _NeedleColor;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;

                if (unity_OrthoParams.w > 0.5)
                {
                    const float texelWorldSize = 1.0 / 32.0;
                    float2 halfScreenSize = GetScaledScreenParams().xy * 0.5;
                    float4 centerCS = TransformObjectToHClip(float3(0.0, 0.0, 0.0));
                    float4 nextTexelCS = TransformObjectToHClip(float3(texelWorldSize, texelWorldSize, 0.0));
                    float2 centerNDC = centerCS.xy / centerCS.w;
                    float2 texelSize = abs(nextTexelCS.xy / nextTexelCS.w - centerNDC) * halfScreenSize;
                    float pixelsPerTexel = max(1.0, round(texelSize.y));

                    // Snap the dial's outer edge so each texel covers a whole block of screen pixels.
                    float2 halfDialSize = _MainTex_TexelSize.zw * (pixelsPerTexel * 0.5);
                    float2 center = (centerNDC + 1.0) * halfScreenSize;
                    float2 snappedCenter = round(center - halfDialSize) + halfDialSize;
                    float2 vertexOffset = (output.positionCS.xy / output.positionCS.w - centerNDC) * halfScreenSize;
                    float2 screenPosition = snappedCenter + vertexOffset * (pixelsPerTexel / max(texelSize, 0.0001));
                    output.positionCS.xy = (screenPosition / halfScreenSize - 1.0) * output.positionCS.w;
                }

                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                const float startAngle = atan2(-4.0, -3.0); // First lower-left tick at texel (-3, -4).
                const float endAngle = -0.25 * PI - TWO_PI;
                const float faceRadius = 5.5;
                const float needleHalfWidth = 0.5;

                float2 texelCenter = floor(input.uv * _MainTex_TexelSize.zw) + 0.5;
                half4 face = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, texelCenter * _MainTex_TexelSize.xy);
                float2 offset = texelCenter - _MainTex_TexelSize.zw * 0.5;

                // Sweep clockwise from the first lower-left tick to the lower-right mark.
                float sweep = _Charge * ((startAngle - endAngle) / TWO_PI);
                float turn = all(offset == 0.0) ? 0.0 : frac((startAngle - atan2(offset.y, offset.x)) / TWO_PI);
                float insideFace = step(length(offset), faceRadius);
                // Mask out the dark-blue linework using its stronger blue channel.
                float fillableFace = step(face.b * 0.75, face.g);
                float fill = step(turn, sweep) * step(0.0001, sweep) * insideFace * fillableFace;
                face.rgb = lerp(face.rgb, _NeedleColor.rgb, fill * 0.4);

                float angle = startAngle - sweep * TWO_PI;
                float2 direction = float2(cos(angle), sin(angle));
                float alongNeedle = clamp(dot(offset, direction), 0.0, faceRadius);
                float needleDistance = length(offset - direction * alongNeedle);
                float needle = step(needleDistance, needleHalfWidth);
                face.rgb = lerp(face.rgb, _NeedleColor.rgb, needle);

                return face;
            }
            ENDHLSL
        }
    }
}
