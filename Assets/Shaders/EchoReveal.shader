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
                float4 _EchoCenter;
                float _EchoRadius;
                float _EchoSpeed;
                float _FadeDuration;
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

                float2 worldPosXY = input.worldPos.xy;
                float2 echoCenterXY = _EchoCenter.xy;

                float dist = distance(worldPosXY, echoCenterXY);
                float timeSinceWavePassed = (_EchoRadius - dist) / _EchoSpeed;

                half3 color = half3(0, 0, 0);

                if (_EchoRadius >= 0)
                {
                    if (timeSinceWavePassed >= 0 && timeSinceWavePassed <= _FadeDuration)
                    {
                        float brightness = 1 - timeSinceWavePassed / _FadeDuration;
                        color = _ContourColor.rgb * brightness;
                    }
                }

                return half4(color * tex.rgb, tex.a);
            }
            ENDHLSL
        }
    }
}
