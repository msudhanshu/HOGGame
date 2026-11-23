// Far sky plane. Vertex colour carries the theme gradient; on top a domain-warped nebula in three
// theme colours (strength 0 = plain gradient) and a fine star field.
Shader "HiddenCloud/SkyBackdrop"
{
    Properties
    {
        _NoiseTex ("Noise (tileable fbm)", 2D) = "gray" {}
        _ColorA ("Nebula A", Color) = (0.6, 0.2, 0.8, 1)
        _ColorB ("Nebula B", Color) = (0.1, 0.6, 0.8, 1)
        _ColorC ("Nebula C", Color) = (1.0, 0.5, 0.3, 1)
        _Strength ("Nebula strength", Range(0, 1)) = 0
        _Scale ("Nebula scale", Float) = 1.3
        _Stars ("Star density", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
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
                float4 _ColorA, _ColorB, _ColorC;
                float _Strength, _Scale, _Stars;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            // Blurred sample: gas, not marble.
            float Fbm(float2 uv) { return SAMPLE_TEXTURE2D_BIAS(_NoiseTex, sampler_NoiseTex, uv, 2.5).r; }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 col = i.color.rgb;
                float t = _Time.y * 0.004;
                float2 uv = i.uv * _Scale;

                if (_Strength > 0.001)
                {
                    float2 q = float2(Fbm(uv + float2(t, 0.0)), Fbm(uv + float2(5.2, 1.3) - t * 0.7));
                    float f = Fbm(uv + 0.9 * q + float2(-t * 0.5, t * 0.3));
                    float g = Fbm(uv * 1.7 - 0.6 * q);

                    // Wide, overlapping soft ranges: diffuse glowing gas with a few brighter knots.
                    float3 neb = col;
                    neb = lerp(neb, _ColorA.rgb, smoothstep(0.25, 0.85, f) * 0.75);
                    neb = lerp(neb, _ColorB.rgb, smoothstep(0.4, 0.95, q.x * 0.55 + g * 0.55) * 0.6);
                    neb = lerp(neb, _ColorC.rgb, smoothstep(0.5, 1.0, f * q.y * 1.6) * 0.7);
                    float knot = pow(saturate(1.0 - abs(f - g) * 3.0), 2.0) * smoothstep(0.4, 0.8, f);
                    neb += (_ColorB.rgb + _ColorC.rgb) * knot * 0.12;
                    // Soft dark dust lanes.
                    neb *= lerp(1.0, 0.6, smoothstep(0.6, 0.9, g) * smoothstep(0.3, 0.7, f));
                    col = lerp(col, neb, _Strength);
                }

                if (_Stars > 0.001)
                {
                    float2 cell = i.uv * 420.0;
                    float2 id = floor(cell);
                    float h = Hash(id);
                    float2 c = frac(cell) - 0.5 - (float2(Hash(id + 7.1), Hash(id + 3.7)) - 0.5) * 0.6;
                    float star = step(1.0 - _Stars * 0.22, h) * saturate(1.0 - length(c) * (3.0 + h * 6.0));
                    float twinkle = 0.65 + 0.35 * sin(_Time.y * (1.0 + h * 3.0) + h * 40.0);
                    float3 starCol = lerp(float3(0.8, 0.88, 1.0), float3(1.0, 0.9, 0.75), Hash(id + 1.3));
                    col += starCol * star * star * twinkle * 1.6;
                }

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
