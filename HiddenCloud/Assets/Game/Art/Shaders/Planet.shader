// A lit planet on a quad: sphere normal from the disc, banded surface from tileable noise, a thin
// atmosphere rim, and the terminator from the theme sun. Cheap enough for a couple per scene.
Shader "HiddenCloud/Planet"
{
    Properties
    {
        _NoiseTex ("Noise (tileable fbm)", 2D) = "gray" {}
        _ColorA ("Surface A", Color) = (0.85, 0.6, 0.4, 1)
        _ColorB ("Surface B", Color) = (0.45, 0.3, 0.25, 1)
        _Atmo ("Atmosphere", Color) = (0.6, 0.75, 1.0, 1)
        _Bands ("Band frequency", Float) = 6
        _Night ("Night side", Range(0, 0.3)) = 0.1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-40" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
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
                float4 _ColorA, _ColorB, _Atmo;
                float _Bands, _Night;
            CBUFFER_END
            float4 _HC_SunWorldDir;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; float3 sunL : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                // View space: the disc faces the camera, and this ignores the quad's non-uniform scale.
                o.sunL = normalize(mul((float3x3)UNITY_MATRIX_V, _HC_SunWorldDir.xyz));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r2 = dot(p, p);
                float disc = 1.0 - smoothstep(0.92, 1.0, r2);
                if (disc <= 0.0) discard;
                // View space: +Z points toward the camera, so the visible hemisphere's normals are +Z.
                // The quad's uv x runs with view x; y with view y.
                float3 n = float3(p, sqrt(saturate(1.0 - r2)));
                float3 l = normalize(i.sunL);

                // Surface: soft latitude bands wobbled by noise, plus faint spots.
                float t = _Time.y * 0.01;
                float lat = n.y;
                float wob = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(n.x * 0.5 + t, n.y * 0.5)).r - 0.5;
                float band = sin((lat + wob * 0.25) * _Bands * 3.14159) * 0.5 + 0.5;
                float spots = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(n.x * 1.3 + t * 2.0, n.y * 1.3 + 0.3)).g;
                float3 surf = lerp(_ColorB.rgb, _ColorA.rgb, saturate(0.35 + band * 0.45 + spots * 0.3));

                float ndl = dot(n, l);
                float day = smoothstep(-0.1, 0.45, ndl);
                // Soft terminator and a little scattered light on the night side.
                float3 col = surf * (day * 1.1 + _Night) + _Atmo.rgb * 0.04;
                // Atmosphere: thin rim, brighter on the sunlit limb.
                float rim = pow(saturate(r2), 5.0);
                col += _Atmo.rgb * rim * (0.2 + 0.8 * saturate(ndl + 0.2)) * 0.8;
                float alpha = disc;
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
