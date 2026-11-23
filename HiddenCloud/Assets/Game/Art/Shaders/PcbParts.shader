Shader "HiddenCloud/PcbParts"
{
    // Vertex-coloured, normal-lit electronic parts (resistors, chips...). Colour is baked into the mesh so a whole
    // chunk of scenery batches into one draw call. _Glow pulses interactive parts so they read as "live".
    Properties
    {
        _FadeColor ("Distance Fade Color", Color) = (0.01, 0.03, 0.03, 1)
        _FadeStart ("Fade Start", Float) = 10
        _FadeEnd ("Fade End", Float) = 95
        _Glow ("Pulse Glow", Range(0, 1)) = 0
        _Phase ("Phase", Float) = 0
        _Flash ("Flash", Range(0, 1)) = 0
        _FlashColor ("Flash Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Parts"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FadeColor, _FlashColor;
                float _FadeStart, _FadeEnd, _Glow, _Phase;
                half _Flash;
            CBUFFER_END

            struct A { float4 pos : POSITION; float3 nrm : NORMAL; float4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; half4 col : COLOR; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; };

            V vert(A i)
            {
                V o;
                o.wp = TransformObjectToWorld(i.pos.xyz);
                o.cs = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(i.nrm);
                o.col = i.col;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 toCam = _WorldSpaceCameraPos - i.wp;
                float dist = length(toCam);
                float3 V = toCam / max(dist, 1e-3);
                float att = 1.0 / (1.0 + dist * dist * 0.003);
                float3 Lfix = normalize(float3(0.35, 0.8, -0.25));
                float3 H = normalize(V + Lfix);
                float diff = 0.3 + 0.55 * saturate(dot(n, V)) * att + 0.35 * saturate(dot(n, Lfix));
                float spec = pow(saturate(dot(n, H)), 36.0) * (0.25 + i.col.a);   // alpha = shininess (metal parts)
                float3 c = i.col.rgb * diff + spec * 0.8;
                c += i.col.rgb * _Glow * (0.25 + 0.25 * sin(_Time.y * 3.2 + _Phase));
                c = lerp(c, _FlashColor.rgb, _Flash);
                float f = saturate((dist - _FadeStart) / max(0.01, _FadeEnd - _FadeStart));
                c = lerp(c, _FadeColor.rgb, f * f);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
