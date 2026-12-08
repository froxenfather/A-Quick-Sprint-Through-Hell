// smooth brushed sheet metal with a riveted frame round the edges of whatever it is put on.
// the edges come from the object's bounding box, which Unity gives every shader, so there is nothing to set up per object.
// that means it is right for boxes lined up with the world (turned by 90 degrees is fine).
// tilted objects, stairs and L shapes get the frame round their bounding box instead of their real edges
Shader "Custom/Factory Frame"
{
    Properties
    {
        _Color ("Sheet Color", Color) = (0.36, 0.38, 0.41, 1)
        _FrameColor ("Frame Color", Color) = (0.5, 0.52, 0.55, 1)

        [Header(Frame in meters)]
        _BorderWidth ("Border Width", Float) = 0.35
        _RivetSpacing ("Rivet Spacing", Float) = 1
        _RivetSize ("Rivet Radius", Float) = 0.07

        [Header(Surface)]
        _Metallic ("Metallic", Range(0, 1)) = 0.7
        _Smoothness ("Smoothness", Range(0, 1)) = 0.6
        _Bump ("Bump Strength", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float4 _FrameColor;
            float _BorderWidth;
            float _RivetSpacing;
            float _RivetSize;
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
                float3 boundsMin : TEXCOORD2;
                float3 boundsMax : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.boundsMin = unity_RendererBounds_Min.xyz;
                output.boundsMax = unity_RendererBounds_Max.xyz;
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
                float frame;    // 1 on the raised border
                float rivet;
                float dark;     // the line inside the border and round each rivet
            };

            // one face: p is measured from its corner, size is the whole face
            Detail Face(float2 p, float2 size, float pixel)
            {
                Detail d = (Detail)0;

                // a small face gets a thinner border, so it is never all frame
                float border = min(max(_BorderWidth, 0.001), min(size.x, size.y) * 0.22);
                float edge = min(min(p.x, size.x - p.x), min(p.y, size.y - p.y));
                float inner = edge - border;

                d.frame = saturate(0.5 - inner / pixel);
                d.height = 0.04 * (1 - smoothstep(-0.03, 0.0, inner)) * smoothstep(0.0, 0.04, edge);
                d.dark = saturate(0.5 - (abs(inner) - 0.012) / pixel) * 0.65;

                // rivets in the middle of the border, spread evenly from corner to corner
                float middle = border * 0.5;
                float radius = min(_RivetSize, border * 0.32);
                float2 span = max(size - border, 0.001);
                float2 gap = span / max(round(span / max(_RivetSpacing, 0.1)), 1);
                float2 along = clamp(round((p - middle) / gap) * gap + middle, middle, size - middle);
                float2 side = float2(p.x < size.x * 0.5 ? middle : size.x - middle, p.y < size.y * 0.5 ? middle : size.y - middle);

                float distance = min(length(p - float2(along.x, side.y)), length(p - float2(side.x, along.y)));
                float dome = sqrt(saturate(1 - distance * distance / (radius * radius)));
                d.height += 0.6 * radius * dome;
                d.rivet = saturate(0.5 - (distance - radius) / pixel);
                d.dark = max(d.dark, saturate(0.5 - (abs(distance - radius * 1.15) - radius * 0.15) / pixel) * 0.5);

                return d;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 facing = abs(N);
                float pixel = max(length(fwidth(input.positionWS)), 0.0001);

                // which side of the box this is
                float2 uv, low, high;
                float3 T, B;

                if (facing.y >= facing.x && facing.y >= facing.z)
                {
                    uv = input.positionWS.xz;
                    low = input.boundsMin.xz;
                    high = input.boundsMax.xz;
                    T = float3(1, 0, 0);
                    B = float3(0, 0, 1);
                }
                else if (facing.x >= facing.z)
                {
                    uv = input.positionWS.zy;
                    low = input.boundsMin.zy;
                    high = input.boundsMax.zy;
                    T = float3(0, 0, 1);
                    B = float3(0, 1, 0);
                }
                else
                {
                    uv = input.positionWS.xy;
                    low = input.boundsMin.xy;
                    high = input.boundsMax.xy;
                    T = float3(1, 0, 0);
                    B = float3(0, 1, 0);
                }

                float2 size = max(high - low, 0.01);
                float2 p = uv - low;

                float offset = max(pixel, 0.004);
                Detail here = Face(p, size, pixel);
                float slopeX = (Face(p + float2(offset, 0), size, pixel).height - here.height) / offset;
                float slopeY = (Face(p + float2(0, offset), size, pixel).height - here.height) / offset;

                float near = saturate(1.6 - pixel / 0.04);
                float3 tangent = T - N * dot(N, T);
                float3 bitangent = B - N * dot(N, B);
                float3 normalWS = normalize(N - (tangent * slopeX + bitangent * slopeY) * _Bump * near);

                // brushed streaks along the face, and a slow unevenness that gives the sheen some life
                float streak = (Noise(float2(p.x * 1.5, p.y * 70), 1) - 0.5) * saturate(1 - pixel * 45);
                float soft = Noise(p * 0.3, 7) - 0.5;

                float3 albedo = lerp(_Color.rgb, _FrameColor.rgb, max(here.frame, here.rivet));
                albedo *= 1 + streak * 0.16 + soft * 0.08 + here.rivet * 0.15;
                albedo = lerp(albedo, 0.015, here.dark);

                float metallic = lerp(_Metallic, 0.25, here.dark);
                float smoothness = _Smoothness + streak * 0.1 + soft * 0.08;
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
