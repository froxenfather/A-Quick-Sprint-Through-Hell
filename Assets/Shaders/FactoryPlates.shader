// riveted steel plates drawn from the world position, so no wall or floor ever repeats.
// there are no textures: every plate picks its own size, color, wear and feature (tread, ribs, vent, hatch) from where it is.
// walls, floors and ceilings are all handled, and nothing depends on UVs
Shader "Custom/Factory Plates"
{
    Properties
    {
        [Header(Plates)]
        _Color ("Steel Color", Color) = (0.55, 0.57, 0.6, 1)
        _PlateSize ("Plate Size", Float) = 1
        _Variation ("Color Variation", Float) = 0.5
        _Seed ("Seed", Float) = 0

        // square plates in a straight grid, all bolted the same way, like laid sheet metal
        [Toggle] _Even ("Even Square Grid", Float) = 0

        [Header(How often each feature appears)]
        _TreadChance ("Tread Chance", Range(0, 1)) = 0.08
        _RibChance ("Rib Chance", Range(0, 1)) = 0.08
        _VentChance ("Vent Chance", Range(0, 1)) = 0.05
        _HatchChance ("Hatch Chance", Range(0, 1)) = 0.05

        [Header(Wear)]
        _Rust ("Rust", Float) = 0.35
        _Grime ("Grime", Float) = 0.5
        _Drips ("Drips Under Seams (walls)", Float) = 0.6

        [Header(Surface)]
        _Metallic ("Metallic", Range(0, 1)) = 0.75
        _Smoothness ("Smoothness", Range(0, 1)) = 0.55
        _Bump ("Bump Strength", Range(0, 3)) = 1

        // tick this on a material for things that move, or the plates slide across them
        [Toggle] _StickToObject ("Stick To Object (for moving things)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _PlateSize;
            float _Variation;
            float _Seed;
            float _TreadChance;
            float _RibChance;
            float _VentChance;
            float _HatchChance;
            float _Rust;
            float _Grime;
            float _Drips;
            float _Metallic;
            float _Smoothness;
            float _Bump;
            float _StickToObject;
            float _Even;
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
                float3 originWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.originWS = TransformObjectToWorld(float3(0, 0, 0));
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

            // ---------------- one plate ----------------

            struct Plate
            {
                float2 size;
                float kind;     // 0 plain, 1 tread, 2 ribs, 3 vent, 4 hatch
                float bolted;
            };

            struct Detail
            {
                float height;   // meters (before Plate Size)
                float raised;   // bolts and tread bars, a bit brighter
                float hole;     // vent slots
                float groove;   // the line round a hatch
            };

            float RectDistance(float2 p, float2 halfSize)
            {
                float2 d = abs(p) - halfSize;
                return length(max(d, 0)) + min(max(d.x, d.y), 0);
            }

            Detail PlateDetail(float2 p, Plate plate)
            {
                Detail d = (Detail)0;
                float2 size = plate.size;
                float edge = min(min(p.x, size.x - p.x), min(p.y, size.y - p.y));

                d.height = 0.02 * smoothstep(0.008, 0.05, edge);

                if (plate.bolted > 0.5)
                {
                    float2 span = max(size - 0.2, 0.01);
                    float2 gap = span / max(floor(span / 0.55), 1);
                    float2 along = clamp(round((p - 0.1) / gap) * gap + 0.1, 0.1, size - 0.1);
                    float2 side = float2(p.x < size.x * 0.5 ? 0.1 : size.x - 0.1, p.y < size.y * 0.5 ? 0.1 : size.y - 0.1);

                    float dist = min(length(p - float2(along.x, side.y)), length(p - float2(side.x, along.y)));
                    float dome = sqrt(saturate(1 - dist * dist / (0.035 * 0.035)));
                    d.height += 0.016 * dome;
                    d.raised = dome;
                }

                if (plate.kind > 0.5 && plate.kind < 1.5)
                {
                    // diamond plate: short bars, turned every other cell, whole cells only
                    float cell = 0.2;
                    float2 count = max(floor((size - 0.36) / cell), 0);
                    float2 q = p - (size - count * cell) * 0.5;

                    if (all(q > 0) && all(q < count * cell))
                    {
                        float2 index = floor(q / cell);
                        float2 c = q - (index + 0.5) * cell;
                        float flip = fmod(index.x + index.y, 2) < 0.5 ? 1 : -1;
                        float a = (c.x + flip * c.y) * 0.7071;
                        float b = (c.y - flip * c.x) * 0.7071;
                        float dist = length(float2(max(abs(a) - 0.055, 0), b));
                        float bar = 1 - smoothstep(0.012, 0.025, dist);
                        d.height += 0.012 * bar;
                        d.raised = max(d.raised, bar * 0.7);
                    }
                }
                else if (plate.kind > 1.5 && plate.kind < 2.5)
                {
                    float inner = min(min(p.x - 0.2, size.x - 0.2 - p.x), min(p.y - 0.16, size.y - 0.16 - p.y));
                    d.height += 0.018 * sin(p.x * 6.28318 / 0.2) * saturate(inner / 0.05);
                }
                else if (plate.kind > 2.5 && plate.kind < 3.5)
                {
                    float2 halfSize = min(size * 0.5 - 0.28, float2(0.55, 0.42));
                    float2 c = p - size * 0.5;
                    float frame = RectDistance(c, halfSize + 0.07);
                    d.height += 0.014 * saturate(-frame / 0.025);

                    if (RectDistance(c, halfSize) < 0)
                    {
                        float slat = frac((c.y + halfSize.y) / 0.14);
                        float open = smoothstep(0.0, 0.08, slat) * (1 - smoothstep(0.55, 0.63, slat));
                        d.hole = open;
                        d.height -= open * 0.035 * (1 - slat);
                    }
                }
                else if (plate.kind > 3.5)
                {
                    float dist = RectDistance(p - size * 0.5, size * 0.5 - 0.26);
                    d.groove = 1 - smoothstep(0.008, 0.024, abs(dist));
                    d.height += dist < 0 ? 0.006 : 0;
                    d.height -= 0.014 * d.groove;
                }

                return d;
            }

            // ---------------- the surface ----------------

            // added by RoomChain as a run goes on (Experimental: factory wear), 0 otherwise.
            // set for every material at once, so they are not material properties
            float _FactoryRustAdded;
            float _FactoryGrimeAdded;
            float _FactoryDripsAdded;

            half4 Frag(Varyings input) : SV_Target
            {
                float rustAmount = _Rust + _FactoryRustAdded;
                float grimeAmount = _Grime + _FactoryGrimeAdded;
                float dripsAmount = _Drips + _FactoryDripsAdded;

                float3 N = normalize(input.normalWS);
                float3 world = input.positionWS - input.originWS * _StickToObject;

                // which way the surface faces decides how the plates are laid on it
                float3 facing = abs(N);
                float2 uv;
                float3 T, B;
                float depth, axis;
                bool isFlat = facing.y >= facing.x && facing.y >= facing.z;

                if (isFlat)
                {
                    uv = world.xz;
                    T = float3(1, 0, 0);
                    B = float3(0, 0, 1);
                    depth = world.y;
                    axis = N.y > 0 ? 1 : 2;
                }
                else if (facing.x >= facing.z)
                {
                    uv = world.zy;
                    T = float3(0, 0, 1);
                    B = float3(0, 1, 0);
                    depth = world.x;
                    axis = N.x > 0 ? 3 : 4;
                }
                else
                {
                    uv = world.xy;
                    T = float3(1, 0, 0);
                    B = float3(0, 1, 0);
                    depth = world.z;
                    axis = N.z > 0 ? 5 : 6;
                }

                // different walls get different plates, even when they face the same way
                float surface = axis + 7 * floor(depth / 4 + 0.37) + _Seed * 131;

                float2 p = uv / _PlateSize;
                float pixel = max(length(fwidth(input.positionWS)) / _PlateSize, 0.0001);

                // rows: some are one tall plate, some are split into two shorter ones
                const float rowHeight = 2.4;
                float row = floor(p.y / rowHeight);
                float low = row * rowHeight;
                float high = low + rowHeight;
                float rowId = row * 2;

                if (_Even < 0.5 && Hash(row, 1, surface) < 0.55)
                {
                    float split = low + rowHeight * lerp(0.35, 0.65, Hash(row, 2, surface));

                    if (p.y < split)
                    {
                        high = split;
                    }
                    else
                    {
                        low = split;
                        rowId += 1;
                    }
                }

                // along the row, every join is nudged by its own random amount
                float uneven = _Even < 0.5 ? 1 : 0;
                float plateWidth = _Even < 0.5 ? 2.2 : rowHeight;
                float jitter = 0.6 * uneven;
                float x = p.x + Hash(rowId, 3, surface) * plateWidth * uneven;
                float column = floor(x / plateWidth);

                if (x < (column + (Hash(column, rowId, surface) - 0.5) * jitter) * plateWidth)
                    column -= 1;
                else if (x >= (column + 1 + (Hash(column + 1, rowId, surface) - 0.5) * jitter) * plateWidth)
                    column += 1;

                float left = (column + (Hash(column, rowId, surface) - 0.5) * jitter) * plateWidth;
                float right = (column + 1 + (Hash(column + 1, rowId, surface) - 0.5) * jitter) * plateWidth;

                float2 local = float2(x - left, p.y - low);

                Plate plate;
                plate.size = float2(right - left, high - low);
                plate.bolted = _Even > 0.5 || Hash(column, rowId, surface + 11) < 0.8 ? 1 : 0;
                plate.kind = 0;

                float roll = Hash(column, rowId, surface + 23);
                bool roomy = plate.size.x > 1.2 && plate.size.y > 1.0;

                if (roll < _TreadChance)
                    plate.kind = 1;
                else if (roll < _TreadChance + _RibChance)
                    plate.kind = 2;
                else if (roll < _TreadChance + _RibChance + _VentChance)
                    plate.kind = roomy ? 3 : 0;
                else if (roll < _TreadChance + _RibChance + _VentChance + _HatchChance)
                    plate.kind = roomy ? 4 : 0;

                // the shape, and its slope for the lighting
                float offset = max(pixel, 0.004);
                Detail here = PlateDetail(local, plate);
                float slopeX = (PlateDetail(local + float2(offset, 0), plate).height - here.height) / offset;
                float slopeY = (PlateDetail(local + float2(0, offset), plate).height - here.height) / offset;

                // small shapes fade out far away, so they don't sparkle when running past
                float near = saturate(1.6 - pixel / 0.03);

                float3 tangent = T - N * dot(N, T);
                float3 bitangent = B - N * dot(N, B);
                float3 normalWS = normalize(N - (tangent * slopeX + bitangent * slopeY) * _Bump * near);

                // color of this plate
                float shade = Hash(column, rowId, surface + 37) - 0.5;
                float castRoll = Hash(column, rowId, surface + 41);
                float3 albedo = _Color.rgb * (1 + shade * _Variation);

                if (castRoll < 0.12)
                    albedo *= lerp(1, float3(0.85, 0.92, 1.05), _Variation * 2);
                else if (castRoll < 0.19)
                    albedo *= lerp(1, float3(0.95, 1.02, 0.82), _Variation * 2);

                // brushed streaks, across on some plates and up and down on others
                float2 brush = _Even < 0.5 && Hash(column, rowId, surface + 53) < 0.35 ? p.yx : p;
                float streak = Noise(float2(brush.x * 2.5, brush.y * 90), surface) - 0.5;
                streak *= saturate(1 - pixel * 60);

                float metallic = _Metallic;
                float smoothness = _Smoothness + streak * 0.12;
                albedo *= 1 + streak * 0.18;

                // big soft blotches that run across plates and never repeat
                float blotch = Noise(p * 0.23, surface + 3) * 0.65 + Noise(p * 0.9, surface + 5) * 0.35 - 0.5;
                albedo *= 1 + blotch * grimeAmount * 0.9;
                smoothness += blotch * grimeAmount * 0.5;

                float edge = min(min(local.x, plate.size.x - local.x), min(local.y, plate.size.y - local.y));

                // dark runs under the top of a plate, walls only
                if (!isFlat)
                {
                    float run = smoothstep(0.55, 0.85, Noise(float2(p.x * 11, rowId * 3.7), surface + 7));
                    float drip = run * saturate(1 - (plate.size.y - local.y) / 0.9) * dripsAmount;
                    albedo *= 1 - drip * 0.45;
                    smoothness -= drip * 0.2;
                }

                // rust, more of it near the joins
                float rustField = Noise(p * 0.55, surface + 13) * 0.6 + Noise(p * 2.7, surface + 17) * 0.3 + Noise(p * 11, surface + 19) * 0.1;
                rustField += saturate(1 - edge / 0.25) * 0.12;
                float rust = smoothstep(0.78 - rustAmount * 0.25, 0.92 - rustAmount * 0.2, rustField) * saturate(rustAmount * 4);
                float3 rustColor = float3(0.17, 0.075, 0.035) * (0.8 + 0.5 * Noise(p * 23, surface + 29) * near);
                albedo = lerp(albedo, rustColor, rust * 0.85);
                metallic = lerp(metallic, 0.2, rust);
                smoothness = lerp(smoothness, 0.15, rust);

                // bolts, vents, hatch lines and the join between plates
                albedo *= 1 + here.raised * 0.25 * near;
                float dark = max(here.hole, here.groove * 0.75);
                float join = saturate((0.014 - edge) / pixel + 0.5) * saturate(0.06 / pixel);
                dark = max(dark, join);
                albedo = lerp(albedo, 0.012, dark);
                metallic = lerp(metallic, 0.2, dark);
                smoothness = lerp(smoothness, 0.1, dark);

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
                material.occlusion = 1 - here.hole * 0.6;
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
