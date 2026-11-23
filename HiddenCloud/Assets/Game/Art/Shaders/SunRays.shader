// Additive god rays and glow around the sun, on a quad centred on it. Rays are noise sampled in
// polar coordinates (the texture tiles, so the angle seam is invisible) and drift slowly.
Shader "HiddenCloud/SunRays"
{
    Properties
    {
        _NoiseTex ("Noise (tileable fbm)", 2D) = "gray" {}
        _Color ("Colour", Color) = (1, 0.9, 0.7, 1)
        _Intensity ("Ray intensity", Range(0, 3)) = 1
        _Core ("Core glow", Range(0, 4)) = 1.5
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" }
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

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity, _Core;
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

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                float ang = atan2(p.y, p.x) / 6.2831853 + 0.5;
                float t = _Time.y;

                float r1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(ang * 3.0 + t * 0.004, r * 0.08 + t * 0.01)).g;
                float r2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(ang * 7.0 - t * 0.006, r * 0.05 + 0.37)).b;
                float rays = pow(saturate(r1 * 0.7 + r2 * 0.6 - 0.3), 1.7);
                float fall = pow(saturate(1.0 - r), 1.4) * smoothstep(0.0, 0.08, r);
                float core = exp(-r * r * 18.0);
                float halo = exp(-r * r * 3.5) * 0.3;

                float3 col = _Color.rgb * (rays * fall * _Intensity + (core * _Core) + halo * _Intensity);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
