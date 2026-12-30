// Stylized grass clumps (from Ossel's Odyssey), ported to URP for Blast Runner.
// Root-to-tip colour gradient, per-clump colour variation, wind sway and bending around characters.
// Vertex colour alpha holds the blade height (0 = root, 1 = tip). Built for GPU instancing (works on WebGL 2).
Shader "Ossel/Stylized Grass"
{
    Properties
    {
        _RootColor ("Root Color", Color) = (0.17, 0.40, 0.21, 1)
        _TipColor ("Tip Color", Color) = (0.55, 0.85, 0.42, 1)
        _TipColorVariation ("Tip Color Variation", Color) = (0.74, 0.90, 0.40, 1)
        _VariationAmount ("Variation Amount", Range(0, 1)) = 0.7
        _GradientPower ("Gradient Power", Range(0.3, 3)) = 1.3
        _WindStrength ("Wind Strength", Float) = 0.18
        _WindSpeed ("Wind Speed", Float) = 1.4
        _WindScale ("Wind Scale", Float) = 0.12
        _LightInfluence ("Light Influence", Range(0, 1)) = 0.55
        _Grow ("Grow (0 = hidden, 1 = full size)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RootColor;
                half4 _TipColor;
                half4 _TipColorVariation;
                half _VariationAmount;
                half _GradientPower;
                float _WindStrength;
                float _WindSpeed;
                float _WindScale;
                half _LightInfluence;
                float _Grow;
            CBUFFER_END

            // set globally by GrassBender components: xyz = foot position, w = radius
            float4 _GrassBenders[4];
            float _GrassBenderCount;
            float _GrassBendStrength;

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 color : COLOR0;
                half fogFactor : TEXCOORD1;
            };

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;

                float height = v.color.a;
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float3 worldPos = TransformObjectToWorld(v.positionOS.xyz);
                float random = Hash(origin.xz);

                // grow in from the root: each clump starts a bit later, with a small overshoot
                float growT = saturate(_Grow * 2.0 - random);
                float grow = growT + sin(growT * 3.14159) * 0.15;
                worldPos = origin + (worldPos - origin) * grow;

                // two overlapping waves so neighbouring clumps don't sway in sync
                float time = _Time.y * _WindSpeed;
                float wave = sin(time + origin.x * _WindScale + origin.z * _WindScale * 0.7)
                    + 0.5 * sin(time * 1.7 + origin.x * _WindScale * 2.3 + random * 6.28);
                float bend = wave * _WindStrength * height * height;
                worldPos.x += bend;
                worldPos.z += bend * 0.35;

                // characters walking through push the blades aside and down a little
                for (int b = 0; b < 4; b++)
                {
                    if (b >= (int)_GrassBenderCount)
                    {
                        break;
                    }

                    float4 bender = _GrassBenders[b];
                    float3 away = worldPos - bender.xyz;
                    // squash the vertical distance so the blades react to the feet, not the head
                    float distance = length(float3(away.x, away.y * 0.5, away.z));
                    float push = saturate(1.0 - distance / max(bender.w, 0.001));
                    push = push * push * _GrassBendStrength * height;
                    float2 direction = normalize(away.xz + float2(0.0001, 0.0));
                    worldPos.xz += direction * push;
                    worldPos.y -= push * 0.6;
                }

                o.positionCS = TransformWorldToHClip(worldPos);

                half3 tip = lerp(_TipColor.rgb, _TipColorVariation.rgb, random * _VariationAmount);
                half3 color = lerp(_RootColor.rgb, tip, pow(abs(height), _GradientPower));

                // cheap lighting: ambient from above plus the main directional light
                Light mainLight = GetMainLight();
                half3 ambient = SampleSH(half3(0, 1, 0));
                half lightAmount = saturate(mainLight.direction.y) * 0.5 + 0.5;
                half3 lighting = lerp(half3(1, 1, 1), ambient + mainLight.color * lightAmount, _LightInfluence);
                o.color = color * lighting;

                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 color = MixFog(i.color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
