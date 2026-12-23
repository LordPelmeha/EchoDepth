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
            #pragma target 3.0
            #pragma require 2d

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _ContourColor;
                float4 _MainTex_ST;
                float _SelfId;
            CBUFFER_END

            CBUFFER_START(GlobalEchoData)
                int _WaveCount;
                float _WaveCenters[32];
                float _WaveRadii[16];
                float _WaveEnergies[16];
                float4 _WaveColors[16];
                float _WaveOwnerIds[16];
                int _HighlightCount;
                float _HighlightCenters[32];
                float _HighlightRadii[16];
                float _HighlightDurations[16];
                float _HighlightAges[16];
                float _HighlightPowers[16];
                float4 _HighlightColors[16];
                float _HighlightOwnerIds[16];
                float _EchoSpeed;
                float _OccluderCount;
                float _OccluderData[256];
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
                half brightness = 0;
                float4 bestColor = float4(0,0,0,0);
                float totalWeight = 0;
                float4 colorAccum = float4(0,0,0,0);

                int waveCount = _WaveCount;
                if (waveCount < 0) waveCount = 0;
                if (waveCount > 16) waveCount = 16;

                int occluderCount = (int)_OccluderCount;
                if (occluderCount < 0) occluderCount = 0;
                if (occluderCount > 64) occluderCount = 64;

                for (int wi = 0; wi < waveCount; wi++)
                {
                    float2 origin = float2(_WaveCenters[wi * 2], _WaveCenters[wi * 2 + 1]);
                    float radius = _WaveRadii[wi];
                    float energy = _WaveEnergies[wi];
                    float ownerId = _WaveOwnerIds[wi];

                    if (ownerId != 0.0 && ownerId == _SelfId) continue;

                    float dist = distance(worldPosXY, origin);
                    float waveDelta = radius - dist;

                    // Only the inside of the wave lights up; brightness equals remaining energy.
                    if (waveDelta < 0) continue;

                    half b = (half)sqrt(max(energy, 0.0));

                    // Occlusion: if any occluder is strictly between origin and this pixel, skip this wave.
                    // tmax < 0.99 excludes self-AABB so a pixel inside its own object still lights up.
                    float2 O = origin;
                    float2 D = worldPosXY - O;
                    float invDx = abs(D.x) > 0.0001 ? 1.0 / D.x : 1e10;
                    float invDy = abs(D.y) > 0.0001 ? 1.0 / D.y : 1e10;

                    bool occluded = false;
                    for (int w = 0; w < occluderCount; w++)
                    {
                        float cx = _OccluderData[w * 4];
                        float cy = _OccluderData[w * 4 + 1];
                        float hx = _OccluderData[w * 4 + 2];
                        float hy = _OccluderData[w * 4 + 3];

                        float2 mn = float2(cx - hx, cy - hy);
                        float2 mx = float2(cx + hx, cy + hy);

                        // An object must never occlude itself: if this pixel lies
                        // inside the occluder's own bounds, skip it.
                        if (worldPosXY.x >= mn.x && worldPosXY.x <= mx.x &&
                            worldPosXY.y >= mn.y && worldPosXY.y <= mx.y)
                        {
                            continue;
                        }

                        float2 t1 = (mn - O) * float2(invDx, invDy);
                        float2 t2 = (mx - O) * float2(invDx, invDy);
                        float2 tmin2 = min(t1, t2);
                        float2 tmax2 = max(t1, t2);
                        float tmin = max(tmin2.x, tmin2.y);
                        float tmax = min(tmax2.x, tmax2.y);

                        if (tmax >= 0.0 && tmin < tmax && tmin > 0.001 && tmax < 1.0)
                        {
                            occluded = true;
                            break;
                        }
                    }

                    if (!occluded && b > brightness)
                    {
                        brightness = b;
                    }
                    if (!occluded)
                    {
                        totalWeight += (float)b;
                        colorAccum += _WaveColors[wi] * (float)b;
                    }
                }

                int highlightCount = _HighlightCount;
                if (highlightCount < 0) highlightCount = 0;
                if (highlightCount > 16) highlightCount = 16;

                for (int hi = 0; hi < highlightCount; hi++)
                {
                    float2 origin = float2(_HighlightCenters[hi * 2], _HighlightCenters[hi * 2 + 1]);
                    float radius = _HighlightRadii[hi];
                    float duration = _HighlightDurations[hi];
                    float age = _HighlightAges[hi];
                    float power = _HighlightPowers[hi];
                    float4 color = _HighlightColors[hi];
                    float ownerId = _HighlightOwnerIds[hi];

                    if (ownerId != 0.0 && ownerId == _SelfId) continue;

                    float dist = distance(worldPosXY, origin);
                    if (dist > radius) continue;
                    if (_EchoSpeed <= 0.0) continue;
                    float hitTime = dist / _EchoSpeed;
                    if (age < hitTime) continue;
                    if (age >= duration) continue;
                    if (duration <= 0.0) continue;
                    half b = (half)sqrt(max(power * (1.0 - age / duration), 0.0));

                    float2 O = origin;
                    float2 D = worldPosXY - O;
                    float invDx = abs(D.x) > 0.0001 ? 1.0 / D.x : 1e10;
                    float invDy = abs(D.y) > 0.0001 ? 1.0 / D.y : 1e10;

                    bool occluded = false;
                    for (int w = 0; w < occluderCount; w++)
                    {
                        float cx = _OccluderData[w * 4];
                        float cy = _OccluderData[w * 4 + 1];
                        float hx = _OccluderData[w * 4 + 2];
                        float hy = _OccluderData[w * 4 + 3];

                        float2 mn = float2(cx - hx, cy - hy);
                        float2 mx = float2(cx + hx, cy + hy);

                        if (worldPosXY.x >= mn.x && worldPosXY.x <= mx.x &&
                            worldPosXY.y >= mn.y && worldPosXY.y <= mx.y)
                        {
                            continue;
                        }

                        float2 t1 = (mn - O) * float2(invDx, invDy);
                        float2 t2 = (mx - O) * float2(invDx, invDy);
                        float2 tmin2 = min(t1, t2);
                        float2 tmax2 = max(t1, t2);
                        float tmin = max(tmin2.x, tmin2.y);
                        float tmax = min(tmax2.x, tmax2.y);

                        if (tmax >= 0.0 && tmin < tmax && tmin > 0.001 && tmax < 1.0)
                        {
                            occluded = true;
                            break;
                        }
                    }

                    if (!occluded && b > brightness)
                    {
                        brightness = b;
                    }
                    if (!occluded)
                    {
                        totalWeight += (float)b;
                        colorAccum += color * (float)b;
                    }
                }

                if (totalWeight > 0.0)
                    bestColor = colorAccum / totalWeight;

                if (brightness <= 0)
                    discard;

                half3 color;
                if (bestColor.a > 0.5)
                    color = bestColor.rgb * brightness * tex.rgb;
                else
                    color = _ContourColor.rgb * brightness * tex.rgb;

                return half4(color, tex.a);
            }
            ENDHLSL
        }
    }
}
