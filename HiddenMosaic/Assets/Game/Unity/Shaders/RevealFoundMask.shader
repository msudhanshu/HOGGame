Shader "HiddenMosaic/RevealFoundMask"
{
    // Found reveal object: keep the cutout shape, show a soft B&W (desaturated) version with a light
    // grey wash and a tiny blur — not a flat grey fill.
    Properties
    {
        [PerRendererData] _MainTex("Sprite Texture", 2D) = "white" {}
        _Color("Tint", Color) = (1, 1, 1, 1)
        _Desaturate("Desaturate", Range(0, 1)) = 1
        _GreyWash("Grey Wash", Range(0, 1)) = 0.35
        _BlurPx("Blur Pixels", Range(0, 4)) = 1.25
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "RevealFoundMask"
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            half4 _Color;
            half _Desaturate;
            half _GreyWash;
            half _BlurPx;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return o;
            }

            half4 SampleSoft(float2 uv)
            {
                float2 texel = _MainTex_TexelSize.xy * _BlurPx;
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(texel.x, 0));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(texel.x, 0));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(0, texel.y));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(0, texel.y));
                return c * (1.0h / 5.0h);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 c = SampleSoft(input.uv) * _Color;
                half lum = dot(c.rgb, half3(0.299, 0.587, 0.114));
                half3 bw = half3(lum, lum, lum);
                c.rgb = lerp(c.rgb, bw, saturate(_Desaturate));
                c.rgb = lerp(c.rgb, half3(0.62, 0.62, 0.64), saturate(_GreyWash));
                return c;
            }
            ENDHLSL
        }

        Pass
        {
            Name "RevealFoundMaskFallback"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            half4 _Color;
            half _Desaturate;
            half _GreyWash;
            half _BlurPx;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return o;
            }

            half4 SampleSoft(float2 uv)
            {
                float2 texel = _MainTex_TexelSize.xy * _BlurPx;
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(texel.x, 0));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(texel.x, 0));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(0, texel.y));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(0, texel.y));
                return c * (1.0h / 5.0h);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 c = SampleSoft(input.uv) * _Color;
                half lum = dot(c.rgb, half3(0.299, 0.587, 0.114));
                half3 bw = half3(lum, lum, lum);
                c.rgb = lerp(c.rgb, bw, saturate(_Desaturate));
                c.rgb = lerp(c.rgb, half3(0.62, 0.62, 0.64), saturate(_GreyWash));
                return c;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
