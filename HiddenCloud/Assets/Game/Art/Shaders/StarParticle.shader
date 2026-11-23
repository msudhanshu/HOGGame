// Additive star sprite for particle systems (the streaming star field and constellation stars).
// Texture carries the core + diffraction spikes. Each star twinkles on its own rhythm, hashed from
// its centre (needs the Center vertex stream), and spikes only show on bright, large stars.
Shader "HiddenCloud/StarParticle"
{
    Properties
    {
        _BaseMap ("Star (core + spikes)", 2D) = "white" {}
        _Twinkle ("Twinkle amount", Range(0, 1)) = 0.35
        _SpikeMinSize ("Spike min size", Float) = 0.6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-5" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One One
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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Twinkle;
                float _SpikeMinSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float4 uvAndSize : TEXCOORD0;   // xy uv, z = size (Size.x stream)
                float3 center : TEXCOORD1;      // Center stream
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float2 info : TEXCOORD1;        // x twinkle factor, y size
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uvAndSize.xy;
                o.color = v.color;
                float h = Hash(v.center);
                float tw = sin(_Time.y * (1.5 + h * 4.0) + h * 61.0) * 0.5 + 0.5;
                tw = 1.0 - _Twinkle * tw * tw;
                o.info = float2(tw, v.uvAndSize.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                // R = soft core, G = spikes.
                float spikes = tex.g * smoothstep(_SpikeMinSize * 0.6, _SpikeMinSize * 1.6, i.info.y);
                float v = (tex.r + spikes * 0.7) * i.info.x;
                float3 col = i.color.rgb * v * i.color.a;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
