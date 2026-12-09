// smooth factory machinery and pipes, drawn in code (no textures), to go with Factory Plates.
// Machine: square modules with a bolted frame, a round hub and vent slots, the same on all four sides, centred on the object.
// Pipe (tick Is A Pipe): smooth metal with bolted collars at even spacing along the pipe's own axis.
// both use the object's own space, so they stay put on moving and rotated things
Shader "Custom/Factory Parts"
{
    Properties
    {
        [Toggle] _IsPipe ("Is A Pipe", Float) = 0
        _Color ("Main Color", Color) = (0.13, 0.28, 0.27, 1)
        _TrimColor ("Frame And Bolt Color", Color) = (0.55, 0.57, 0.6, 1)
        _AccentColor ("Accent Color", Color) = (0.75, 0.7, 0.55, 1)

        [Header(Machine)]
        _ModuleSize ("Module Size (m)", Float) = 3

        [Header(Pipe)]
        _BandSpacing ("Collar Spacing (m)", Float) = 8
        // which of the object's own axes the pipe runs along: 0 is X, 1 is Y, 2 is Z
        _Axis ("Pipe Axis (0 X, 1 Y, 2 Z)", Float) = 1

        [Header(Surface)]
        _Metallic ("Metallic", Range(0, 1)) = 0.55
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
            float4 _TrimColor;
            float4 _AccentColor;
            float _IsPipe;
            float _ModuleSize;
            float _BandSpacing;
            float _Axis;
            float _Metallic;
            float _Smoothness;
            float _Bump;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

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
                float3 meters : TEXCOORD2;      // position on the object, in meters
                float3 normalOS : TEXCOORD3;
                float3 axisX : TEXCOORD4;       // the object's axes in the world
                float3 axisY : TEXCOORD5;
                float3 axisZ : TEXCOORD6;
                float fogFactor : TEXCOORD7;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                float3 x = TransformObjectToWorldDir(float3(1, 0, 0), false);
                float3 y = TransformObjectToWorldDir(float3(0, 1, 0), false);
                float3 z = TransformObjectToWorldDir(float3(0, 0, 1), false);

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.meters = input.positionOS.xyz * float3(length(x), length(y), length(z));
                output.normalOS = input.normalOS;
                output.axisX = normalize(x);
                output.axisY = normalize(y);
                output.axisZ = normalize(z);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            struct Detail
            {
                float height;
                float trim;     // bare frame and bolts
                float accent;
                float dark;     // slots and joins
            };

            float Dome(float distance, float radius)
            {
                return sqrt(saturate(1 - distance * distance / (radius * radius)));
            }

            // 1 inside, 0 outside, with an edge one pixel wide
            float Inside(float distance, float pixel)
            {
                return saturate(0.5 - distance / pixel);
            }

            // one machine module, 2.4 units wide, p measured from its middle
            Detail Machine(float2 p, float pixel)
            {
                Detail d = (Detail)0;

                // folded into one eighth, so all four sides come out the same
                float2 s = abs(p);
                if (s.y > s.x)
                    s = s.yx;

                float join = 1.2 - s.x;
                float frame = Inside(1.0 - s.x, pixel);
                d.height = 0.035 * smoothstep(0.99, 1.03, s.x) * smoothstep(0.004, 0.05, join);
                d.trim = frame;
                d.dark = Inside(join - 0.012, pixel);

                // corner bolts
                float corner = length(abs(p) - 1.09);
                d.height += 0.025 * Dome(corner, 0.055);
                d.trim = max(d.trim, Inside(corner - 0.055, pixel));

                // a shallow line round the inside panel
                float2 inner = s - 0.72;
                float panel = length(max(inner, 0)) + min(max(inner.x, inner.y), 0) - 0.18;
                d.height -= 0.012 * (1 - smoothstep(0.01, 0.03, abs(panel)));

                // the hub: a raised ring with eight bolts and a cap
                float radius = length(p);
                float ring = abs(radius - 0.38) - 0.085;
                d.height += 0.03 * saturate(-ring / 0.025);
                d.trim = max(d.trim, Inside(ring, pixel));

                float angle = atan2(p.y, p.x);
                float turn = 6.28318 / 8;
                float nearest = round(angle / turn) * turn;
                float bolt = length(p - 0.38 * float2(cos(nearest), sin(nearest)));
                d.height += 0.02 * Dome(bolt, 0.045);
                d.dark = max(d.dark, Inside(abs(bolt - 0.05) - 0.008, pixel) * 0.6);

                d.height += 0.045 * Dome(radius, 0.17);
                d.accent = Inside(radius - 0.17, pixel);

                // three vent slots on each side
                float slot = frac((s.x - 0.585) / 0.085);
                if (s.x > 0.585 && s.x < 0.84 && s.y < 0.3)
                {
                    float open = smoothstep(0.1, 0.2, slot) * (1 - smoothstep(0.6, 0.7, slot));
                    d.height -= 0.02 * open;
                    d.dark = max(d.dark, open * Inside(s.y - 0.29, pixel));
                }

                return d;
            }

            // a pipe: u is the distance round it, v the distance along it
            Detail Pipe(float2 p, float round_, float pixel)
            {
                Detail d = (Detail)0;

                float spacing = max(_BandSpacing, 1);
                float away = abs(frac(p.y / spacing + 0.5) - 0.5) * spacing;   // from the middle of the nearest collar

                // the collar
                d.height = 0.07 * (1 - smoothstep(0.36, 0.42, away));
                d.trim = Inside(away - 0.4, pixel);

                // bolts round it, a whole number of them so they meet up
                float count = max(round(round_ / 0.9), 6);
                float gap = round_ / count;
                float along = (frac(p.x / gap) - 0.5) * gap;
                float bolt = length(float2(along, away));
                d.height += 0.045 * Dome(bolt, 0.11);
                d.dark = Inside(abs(bolt - 0.125) - 0.015, pixel) * 0.7;

                // a painted ring either side of the collar, and the joins at its edges
                d.accent = Inside(abs(away - 0.75) - 0.1, pixel);
                d.dark = max(d.dark, Inside(abs(away - 0.42) - 0.015, pixel));

                // a weld halfway between collars
                float weld = abs(away - spacing * 0.5);
                d.height += 0.015 * Dome(weld, 0.06);

                return d;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 n = abs(normalize(input.normalOS));
                float pixel = max(length(fwidth(input.positionWS)), 0.0001);

                float2 uv;
                float3 T, B;
                float scale = 1;
                float round_ = 0;
                bool isPipe = _IsPipe > 0.5;
                bool plain = false;

                if (isPipe)
                {
                    int axis = (int)clamp(round(_Axis), 0, 2);
                    float3 m = input.meters;

                    // the two directions across the pipe, then the one along it
                    float3 first = axis == 0 ? input.axisY : input.axisX;
                    float3 second = axis == 2 ? input.axisY : input.axisZ;
                    float3 third = axis == 0 ? input.axisX : (axis == 1 ? input.axisY : input.axisZ);
                    float2 across = axis == 0 ? m.yz : (axis == 1 ? m.xz : m.xy);
                    float along = axis == 0 ? m.x : (axis == 1 ? m.y : m.z);

                    float radius = max(length(across), 0.01);
                    float angle = atan2(across.y, across.x);

                    round_ = 6.28318 * radius;
                    uv = float2(angle * radius, along);
                    T = -sin(angle) * first + cos(angle) * second;
                    B = third;

                    // the cut ends are left smooth
                    plain = (axis == 0 ? n.x : (axis == 1 ? n.y : n.z)) > 0.7;
                }
                else
                {
                    scale = max(_ModuleSize, 0.1) / 2.4;

                    if (n.y >= n.x && n.y >= n.z)
                    {
                        uv = input.meters.xz;
                        T = input.axisX;
                        B = input.axisZ;
                    }
                    else if (n.x >= n.z)
                    {
                        uv = input.meters.zy;
                        T = input.axisZ;
                        B = input.axisY;
                    }
                    else
                    {
                        uv = input.meters.xy;
                        T = input.axisX;
                        B = input.axisY;
                    }

                    // modules are counted from the object's middle, so each face is symmetrical
                    uv /= scale;
                    uv = (frac(uv / 2.4 + 0.5) - 0.5) * 2.4;
                }

                Detail here = (Detail)0;
                float slopeX = 0;
                float slopeY = 0;
                float size = pixel / scale;
                float offset = max(size, 0.005);

                if (!plain)
                {
                    if (isPipe)
                    {
                        here = Pipe(uv, round_, size);
                        slopeX = (Pipe(uv + float2(offset, 0), round_, size).height - here.height) / offset;
                        slopeY = (Pipe(uv + float2(0, offset), round_, size).height - here.height) / offset;
                    }
                    else
                    {
                        here = Machine(uv, size);
                        slopeX = (Machine(uv + float2(offset, 0), size).height - here.height) / offset;
                        slopeY = (Machine(uv + float2(0, offset), size).height - here.height) / offset;
                    }
                }

                // small shapes fade far away, so they don't sparkle
                float near = saturate(1.6 - size / 0.04);
                float3 tangent = T - N * dot(N, T);
                float3 bitangent = B - N * dot(N, B);
                float3 normalWS = normalize(N - (tangent * slopeX + bitangent * slopeY) * _Bump * near);

                float3 albedo = _Color.rgb;
                albedo = lerp(albedo, _TrimColor.rgb, here.trim);
                albedo = lerp(albedo, _AccentColor.rgb, here.accent);
                albedo = lerp(albedo, 0.012, here.dark);

                float metallic = lerp(_Metallic, 0.9, here.trim);
                float smoothness = lerp(_Smoothness, 0.15, here.dark);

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
                material.occlusion = 1 - here.dark * 0.5;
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
