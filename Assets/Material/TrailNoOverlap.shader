// Blastrunner: soft trail that draws every pixel only once.
// A trail ribbon that crosses itself (Ginny running a curve) normally shows
// brighter, hard-edged bands where the transparent parts overlap.
// Pass 1 writes depth only, with older parts of the trail pushed a tiny bit
// further away. Pass 2 then draws colour only where it is the frontmost (=newest)
// part of the trail, so each pixel gets the trail exactly once.
// Works with TrailRenderer (Texture Mode: Stretch, uv.x = 0 at the head, 1 at the tail).
Shader "Blastrunner/TrailNoOverlap"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor]   _BaseColor ("Color", Color) = (1, 0.25, 0, 1)
        _AgeOffset ("Age depth offset (world units)", Range(0, 0.5)) = 0.05
        _DepthCutoff ("Soft edge that may hide older trail", Range(0, 1)) = 0.2
        _AlphaBoost ("Strength", Range(0.5, 4)) = 2
        [Enum(Glow,1,Normal,10)] _DstBlend ("Look (Glow = additive)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+4" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            float  _AgeOffset;
            float  _DepthCutoff;
            float  _AlphaBoost;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
        struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

        Varyings vert (Attributes v)
        {
            Varyings o;
            float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
            // push older parts of the trail (uv.x towards 1) slightly away from the camera
            float3 toCam = normalize(GetCameraPositionWS() - posWS);
            posWS -= toCam * saturate(v.uv.x) * _AgeOffset;
            o.positionCS = TransformWorldToHClip(posWS);
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            o.color = v.color;
            return o;
        }

        half4 Shade (Varyings i)
        {
            half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor * i.color;
            c.a = saturate(c.a * _AlphaBoost);
            return c;
        }
        ENDHLSL

        // Pass 1: depth only (URP draws SRPDefaultUnlit before UniversalForward)
        Pass
        {
            Name "TrailDepth"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (Varyings i) : SV_Target
            {
                clip(Shade(i).a - _DepthCutoff);
                return 0;
            }
            ENDHLSL
        }

        // Pass 2: colour, only where this is the frontmost trail pixel
        Pass
        {
            Name "TrailColor"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha [_DstBlend]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (Varyings i) : SV_Target { return Shade(i); }
            ENDHLSL
        }
    }
}
