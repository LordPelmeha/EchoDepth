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
                float _WallCount;
                float _WallData[256];
                float _EditMode;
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

                // In Edit Mode, show the sprite normally (no wave logic).
                if (_EditMode > 0.5)
                {
                    return half4(_ContourColor.rgb * tex.rgb, tex.a);
                }

                float2 worldPosXY = input.worldPos.xy;
                float dist = distance(worldPosXY, _EchoCenter.xy);
                float waveDelta = _EchoRadius - dist;
                half brightness = 0;

                if (waveDelta >= 0 && waveDelta <= _WaveThickness)
                {
                    brightness = 1.0 - (waveDelta / _WaveThickness);
                    brightness = pow(brightness, 2.0);
                }

                if (brightness <= 0)
                    discard;

                // Occlusion: if any wall is strictly between center and this pixel, discard.
                // A wall blocks only if it exits before reaching the pixel (tmax < 0.99),
                // so the wall's own surface (tmax >= 0.99) is not self-occluded.
                float2 O = _EchoCenter.xy;
                float2 D = worldPosXY - O;
                float invDx = abs(D.x) > 0.0001 ? 1.0 / D.x : 1e10;
                float invDy = abs(D.y) > 0.0001 ? 1.0 / D.y : 1e10;

                int wallCount = (int)_WallCount;
                for (int w = 0; w < wallCount && w < 64; w++)
                {
                    float cx = _WallData[w * 4];
                    float cy = _WallData[w * 4 + 1];
                    float hx = _WallData[w * 4 + 2];
                    float hy = _WallData[w * 4 + 3];

                    float2 mn = float2(cx - hx, cy - hy);
                    float2 mx = float2(cx + hx, cy + hy);

                    float2 t1 = (mn - O) * float2(invDx, invDy);
                    float2 t2 = (mx - O) * float2(invDx, invDy);
                    float2 tmin2 = min(t1, t2);
                    float2 tmax2 = max(t1, t2);
                    float tmin = max(tmin2.x, tmin2.y);
                    float tmax = min(tmax2.x, tmax2.y);

                    if (tmax >= 0.0 && tmin < tmax && tmin > 0.001 && tmax < 0.99)
                    {
                        discard;
                    }
                }

                half3 color = _ContourColor.rgb * brightness * tex.rgb;

                return half4(color, tex.a);
            }
            ENDHLSL
        }
    }
}