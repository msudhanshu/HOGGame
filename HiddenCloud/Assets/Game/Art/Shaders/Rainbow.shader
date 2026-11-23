// Soft rainbow arc centred on the bottom-middle of the quad. Additive, faint, slightly uneven.
Shader "HiddenCloud/Rainbow"
{
    Properties
    {
        _NoiseTex ("Noise (tileable fbm)", 2D) = "gray" {}
        _Alpha ("Alpha", Range(0, 1)) = 0.35
        _Inner ("Inner radius", Range(0, 1)) = 0.62
        _Width ("Band width", Range(0.01, 0.4)) = 0.1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-30" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float _Alpha, _Inner, _Width;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float3 Hue(float h)
            {
                float3 k = frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0;
                return saturate(min(k, 4.0 - k) - 1.0) * 0.5 + 0.5 * saturate(2.0 - abs(k - 3.0));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = float2(i.uv.x * 2.0 - 1.0, i.uv.y);
                float r = length(p);
                float k = (r - _Inner) / _Width;          // 0 inner (violet) .. 1 outer (red)
                float band = smoothstep(0.0, 0.15, k) * (1.0 - smoothstep(0.85, 1.0, k));
                float3 col = Hue(lerp(0.78, 0.0, saturate(k)));
                float n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(atan2(p.y, p.x) * 0.5, r * 0.4)).r;
                float fade = smoothstep(0.0, 0.25, i.uv.y) * (0.6 + 0.4 * n);
                return half4(col, band * fade * _Alpha);
            }
            ENDHLSL
        }
    }
}
