// bunker wall tiles: even square steel panels with a bevelled rim, a line of rivets and a flat middle.
// the grid is laid out in the world, so tiles line up across separate objects and never depend on UVs
Shader "Custom/Factory Bunker"
{
    Properties
    {
        _Color ("Steel Color", Color) = (0.78, 0.8, 0.83, 1)

        [Header(Tiles)]
        _TileSize ("Tile Size (m)", Float) = 4
        _RivetsPerSide ("Rivet Gaps Per Side", Float) = 8

        [Header(Surface)]
        _Metallic ("Metallic", Range(0, 1)) = 0.48
        _Smoothness ("Smoothness", Range(0, 1)) = 0.65
        _Bump ("Bump Strength", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _TileSize;
            float _RivetsPerSide;
            float _Metallic;
            float _Smoothness;
            float _Bump;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // ---------------- random numbers ----------------

            float Hash(float x, float y, float salt)
            {
                uint3 v = uint3(int3(floor(x), floor(y), floor(salt)));
                v = v * 1664525u + 1013904223u;
                v.x += v.y * v.z;
                v.y += v.z * v.x;
                v.z += v.x * v.y;
                v ^= v >> 16u;
                v.x += v.y * v.z;
                return (v.x >> 8u) / 16777216.0;
            }

            float Noise(float2 p, float salt)
            {
                float2 i = floor(p);
                float2 f = p - i;
                f = f * f * (3.0 - 2.0 * f);

                float a = Hash(i.x, i.y, salt);
                float b = Hash(i.x + 1, i.y, salt);
                float c = Hash(i.x, i.y + 1, salt);
                float d = Hash(i.x + 1, i.y + 1, salt);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            struct Detail
            {
                float height;
                float rim;      // the border the rivets sit on
                float rivet;
                float dark;     // the join, the inner line and the shadow round each rivet
            };

            // one tile: p runs from 0 to 1 across it, pixel is how much of a tile one pixel covers
            Detail Tile(float2 p, float pixel)
            {
                Detail d = (Detail)0;
                float edge = min(min(p.x, 1 - p.x), min(p.y, 1 - p.y));
                float inner = edge - 0.062;

                d.rim = saturate(0.5 - inner / pixel);

                // heights are in tiles too: a bevel down at the join, and a small step down into the middle
                d.height = 0.008 * smoothstep(0.003, 0.022, edge) - 0.0025 * smoothstep(-0.003, 0.003, inner);
                d.dark = saturate(0.5 - (edge - 0.004) / pixel);
                d.dark = max(d.dark, saturate(0.5 - (abs(inner) - 0.0018) / pixel) * 0.6);

                // rivets, spread evenly from corner to corner
                float inset = 0.037;
                float radius = 0.012;
                float gap = (1 - inset * 2) / max(round(_RivetsPerSide), 1);
                float2 along = clamp(round((p - inset) / gap) * gap + inset, inset, 1 - inset);
                float2 side = float2(p.x < 0.5 ? inset : 1 - inset, p.y < 0.5 ? inset : 1 - inset);

                float distance = min(length(p - float2(along.x, side.y)), length(p - float2(side.x, along.y)));
                float dome = sqrt(saturate(1 - distance * distance / (radius * radius)));
                d.height += 0.007 * dome;
                d.rivet = saturate(0.5 - (distance - radius) / pixel);
                d.dark = max(d.dark, saturate(0.5 - (abs(distance - radius * 1.12) - radius * 0.14) / pixel) * 0.6);

                return d;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 facing = abs(N);
                float pixel = max(length(fwidth(input.positionWS)), 0.0001);

                // which way the surface faces decides how the grid is laid on it
                float2 uv;
                float3 T, B;

                if (facing.y >= facing.x && facing.y >= facing.z)
                {
                    uv = input.positionWS.xz;
                    T = float3(1, 0, 0);
                    B = float3(0, 0, 1);
                }
                else if (facing.x >= facing.z)
                {
                    uv = input.positionWS.zy;
                    T = float3(0, 0, 1);
                    B = float3(0, 1, 0);
                }
                else
                {
                    uv = input.positionWS.xy;
                    T = float3(1, 0, 0);
                    B = float3(0, 1, 0);
                }

                float tile = max(_TileSize, 0.1);
                float2 p = frac(uv / tile);
                float size = pixel / tile;

                // height and distance are both in tiles, so the slope needs no scaling
                float offset = max(size, 0.001);
                Detail here = Tile(p, size);
                float slopeX = (Tile(p + float2(offset, 0), size).height - here.height) / offset;
                float slopeY = (Tile(p + float2(0, offset), size).height - here.height) / offset;

                float near = saturate(1.6 - pixel / 0.04);
                float3 tangent = T - N * dot(N, T);
                float3 bitangent = B - N * dot(N, B);
                float3 normalWS = normalize(N - (tangent * slopeX + bitangent * slopeY) * _Bump * near);

                // fine brushing, and a soft cloudiness like the old bunker wall
                float streak = (Noise(float2(uv.x * 1.5, uv.y * 70), 1) - 0.5) * saturate(1 - pixel * 45);
                float cloud = Noise(uv * 0.7, 7) * 0.65 + Noise(uv * 2.1, 9) * 0.35 - 0.5;

                float3 albedo = _Color.rgb * (1 + streak * 0.1 + cloud * 0.16);
                albedo *= 1 + here.rim * 0.04 + here.rivet * 0.15;
                albedo = lerp(albedo, 0.015, here.dark);

                float metallic = lerp(_Metallic, 0.25, here.dark);
                float smoothness = _Smoothness + streak * 0.08 + cloud * 0.08;
                smoothness = lerp(smoothness, 0.15, here.dark);

                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS;
                lighting.positionCS = input.positionCS;
                lighting.normalWS = normalWS;
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                lighting.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1), input.fogFactor);
                lighting.bakedGI = SampleSH(normalWS);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowMask = half4(1, 1, 1, 1);

                SurfaceData material = (SurfaceData)0;
                material.albedo = saturate(albedo);
                material.metallic = saturate(metallic);
                material.smoothness = saturate(smoothness);
                material.occlusion = 1 - here.dark * 0.4;
                material.alpha = 1;

                half4 color = UniversalFragmentPBR(lighting, material);
                color.rgb = MixFog(color.rgb, lighting.fogCoord);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                return ApplyShadowClamping(positionCS);
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            float Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
