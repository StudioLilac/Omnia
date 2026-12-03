Shader "Omnia/Harpoon Pressure Gauge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Gauge Face", 2D) = "white" {}
        _Charge ("Charge", Range(0, 1.1)) = 0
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

            CBUFFER_START(UnityPerMaterial)
                float _Charge;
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
                float2 dialPoint : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                // The centered sprite is imported at 20 pixels per unit.
                output.dialPoint = input.positionOS.xy * 20.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                const float startAngle = 225.0 * PI / 180.0;
                const float faceRadius = 5.5;
                const float needleHalfWidth = 0.48;
                const half3 red = half3(1.0, 0.0, 0.0);

                half4 face = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float2 offset = input.dialPoint;
                float edgeWidth = max(fwidth(offset.x), fwidth(offset.y)) * 0.5;

                // A 270-degree clockwise sweep puts full charge at the lower-right mark.
                float sweep = _Charge * 0.75;
                float turn = frac((startAngle - atan2(offset.y, offset.x)) / TWO_PI);
                float insideFace = 1.0 - smoothstep(faceRadius - edgeWidth, faceRadius + edgeWidth, length(offset));
                float fill = step(turn, sweep) * step(0.0001, sweep) * insideFace;
                face.rgb = lerp(face.rgb, red, fill * 0.5);

                float angle = startAngle - sweep * TWO_PI;
                float2 direction = float2(cos(angle), sin(angle));
                float alongNeedle = clamp(dot(offset, direction), 0.0, faceRadius);
                float needleDistance = length(offset - direction * alongNeedle);
                float needle = 1.0 - smoothstep(needleHalfWidth - edgeWidth, needleHalfWidth + edgeWidth, needleDistance);
                face.rgb = lerp(face.rgb, red, needle);

                return face;
            }
            ENDHLSL
        }
    }
}
