// Block material for Blastrunner: plain sandstone + carbon fibre, no textures at all.
// The pattern is calculated in 3D from the position on the model, so it needs no UVs and fits any shape.
// It is locked to the model, so it does not swim while a block falls.
//
// Sandstone or carbon is chosen per face, in one of two ways:
//   1. a second material slot that uses a material with "Surface" set to 1 (easiest in Blender)
//   2. vertex colour: white = sandstone, black = carbon (one material, one draw call)
// A model without vertex colours is plain sandstone.
Shader "Ossel/Block Stone Carbon"
{
    Properties
    {
        [Header(Sandstone)]
        _BaseColor ("Sandstone Color", Color) = (0.157, 0.345, 0.388, 1)
        _Smoothness ("Sandstone Smoothness", Range(0, 1)) = 0.15
        _Grain ("Fine Sand Grain (0 = none)", Range(0, 1)) = 0.12

        [Header(Carbon)]
        _CarbonColor ("Carbon Color", Color) = (0.15, 0.16, 0.175, 1)
        _CarbonSmoothness ("Carbon Smoothness", Range(0, 1)) = 0.62
        _WeaveSize ("Weave Size (metres)", Range(0.04, 0.6)) = 0.16
        _WeaveStrength ("Weave Strength", Range(0, 1)) = 0.6

        [Header(Which one)]
        _Surface ("Surface (0 = sandstone, 1 = carbon)", Range(0, 1)) = 0
    }

    SubShader
    {
        // the pattern is locked to the model, so batching must not merge the models into world space
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _CarbonColor;
            half _Smoothness;
            half _Grain;
            half _CarbonSmoothness;
            float _WeaveSize;
            half _WeaveStrength;
            half _Surface;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalOS : TEXCOORD2;
                half surface : TEXCOORD3; // 0 = sandstone, 1 = carbon
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                o.surface = saturate(max(_Surface, 1.0 - v.color.r));
                return o;
            }

            // whole-number hash: gives the same result on every graphics card, unlike sin()
            float Hash(int3 p)
            {
                uint3 u = asuint(p);
                uint n = u.x * 73856093u ^ u.y * 19349663u ^ u.z * 83492791u;
                n = (n ^ (n >> 13)) * 1274126177u;
                n ^= n >> 16;
                return (n & 0xFFFFu) / 65535.0;
            }

            // smooth 3D noise, 0..1
            float Noise(float3 x)
            {
                int3 i = (int3)floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float4 low = float4(Hash(i), Hash(i + int3(1, 0, 0)), Hash(i + int3(0, 1, 0)), Hash(i + int3(1, 1, 0)));
                float4 high = float4(Hash(i + int3(0, 0, 1)), Hash(i + int3(1, 0, 1)), Hash(i + int3(0, 1, 1)), Hash(i + int3(1, 1, 1)));
                float4 z = lerp(low, high, f.z);
                float2 y = lerp(z.xy, z.zw, f.y);
                return lerp(y.x, y.y, f.x);
            }

            // one clear matte colour with a very fine grain that only shows up close. No bumps, lines or cracks
            half3 Sandstone(float3 positionOS)
            {
                float3 p = positionOS * 30.0;
                // smaller than a pixel: fade out instead of flickering
                float fade = saturate(1.5 - length(fwidth(p)));
                return _BaseColor.rgb * (1.0 + (Noise(p) - 0.5) * 2.0 * _Grain * fade);
            }

            // twill weave: every thread goes over two and under two, shifted by one per row
            void Carbon(float3 positionOS, float3 normalOS, out half3 albedo, out float3 slopeOS)
            {
                float3 n = abs(normalOS);
                float3 axisU, axisV;
                if (n.y >= n.x && n.y >= n.z) { axisU = float3(1, 0, 0); axisV = float3(0, 0, 1); }
                else if (n.x >= n.z)          { axisU = float3(0, 0, 1); axisV = float3(0, 1, 0); }
                else                          { axisU = float3(1, 0, 0); axisV = float3(0, 1, 0); }

                float2 uv = float2(dot(positionOS, axisU), dot(positionOS, axisV)) / _WeaveSize;
                // measured on the 3D position, which has no jump where the projection changes
                float pixel = length(fwidth(positionOS)) / _WeaveSize;
                float fade = saturate(1.6 - pixel * 2.0);

                int2 cell = (int2)floor(uv);
                float2 across = frac(uv) - 0.5;
                bool over = ((cell.x + cell.y) & 3) < 2;

                float bend = over ? across.x : across.y;
                // -1..1 along the visible piece of thread, so it dips under at both ends
                float along = over ? frac((uv.y + cell.x) * 0.25) * 4.0 - 1.0 : frac((uv.x + cell.y) * 0.25) * 4.0 - 3.0;
                half shade = over ? 1.5 : 0.75;
                half gap = 1.0 - 0.7 * max(smoothstep(0.32, 0.5, abs(bend)), smoothstep(0.7, 1.0, abs(along)));
                albedo = _CarbonColor.rgb * lerp(1.0, shade * gap, _WeaveStrength * fade);
                slopeOS = -((over ? axisU : axisV) * bend * 0.7 + (over ? axisV : axisU) * along * 0.3) * _WeaveStrength * fade;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 normalOS = normalize(i.normalOS);

                half3 albedo;
                float3 slope;
                half smoothness;
                if (i.surface > 0.5)
                {
                    Carbon(i.positionOS, normalOS, albedo, slope);
                    smoothness = _CarbonSmoothness;
                }
                else
                {
                    albedo = Sandstone(i.positionOS);
                    slope = 0;
                    smoothness = _Smoothness;
                }

                slope -= dot(slope, normalOS) * normalOS;
                half3 normalWS = TransformObjectToWorldNormal(normalOS - slope);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = BlendDistanceFog(color.rgb, i.positionCS);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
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

            float4 vertShadow(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirection = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection)));
            }

            half4 fragShadow() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vertDepth(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformObjectToHClip(v.positionOS.xyz);
            }

            half4 fragDepth(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vertNormals
            #pragma fragment fragNormals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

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

            Varyings vertNormals(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 fragNormals(Varyings i) : SV_Target
            {
                return half4(PackNormalWSToTexture(normalize(i.normalWS)), 0);
            }
            ENDHLSL
        }
    }
}
