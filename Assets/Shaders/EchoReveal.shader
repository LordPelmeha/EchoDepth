Shader "Echo Depth/EchoReveal"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _ContourColor ("Contour Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma require 2d

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _ContourColor;
                float4 _MainTex_ST;
            CBUFFER_END

            CBUFFER_START(GlobalEchoData)
                float4 _EchoCenter;   // x, y
                float _EchoRadius;
                float _EchoSpeed;
                float _FadeDuration;
                float _WaveThickness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 texcoord : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vertexInput.positionCS;
                output.texcoord = TRANSFORM_TEX(input.texcoord, _MainTex);
                output.worldPos = vertexInput.positionWS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.texcoord);
                if (tex.a <= 0) discard;

                float dist = distance(input.worldPos.xy, _EchoCenter.xy);
                float waveDelta = _EchoRadius - dist;
                half brightness = 0;

                if (waveDelta >= 0 && waveDelta <= _WaveThickness)
                {
                    brightness = 1.0 - (waveDelta / _WaveThickness);
                    brightness = pow(brightness, 2.0);
                }

                half3 color = _ContourColor.rgb * brightness * tex.rgb;

                return half4(color, tex.a);
            }
            ENDHLSL
        }
    }
}