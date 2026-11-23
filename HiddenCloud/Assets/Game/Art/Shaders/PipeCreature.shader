Shader "HiddenCloud/PipeCreature"
{
    // Flat vertex-coloured critter/prop for Pipe Dive. Vertex colour picks the role:
    // r = body tint, g = accent tint, b = white, all zero = black (pupil). uv.x = wave weight (0 rigid .. 1 floppy).
    Properties
    {
        _Body ("Body", Color) = (1, 0.5, 0.2, 1)
        _Accent ("Accent", Color) = (1, 0.9, 0.3, 1)
        _FadeColor ("Distance Fade Color", Color) = (0.02, 0.12, 0.2, 1)
        _FadeStart ("Fade Start", Float) = 8
        _FadeEnd ("Fade End", Float) = 60
        _WaveAmp ("Wave Amplitude", Float) = 0.12
        _WaveSpeed ("Wave Speed", Float) = 6
        _WaveAxis ("Wave Axis (local)", Vector) = (0, 1, 0, 0)
        _Phase ("Phase", Float) = 0
        _Flash ("Flash", Range(0, 1)) = 0
        _FlashColor ("Flash Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Body, _Accent, _FadeColor, _FlashColor;
                float _FadeStart, _FadeEnd, _WaveAmp, _WaveSpeed, _Phase;
                float4 _WaveAxis;
                half _Flash;
            CBUFFER_END

            struct A { float4 pos : POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; half4 col : COLOR; float dist : TEXCOORD0; };

            V vert(A i)
            {
                V o;
                float3 p = i.pos.xyz;
                float w = i.uv.x;
                p += _WaveAxis.xyz * sin(_Time.y * _WaveSpeed + _Phase + i.pos.x * 3.0 + i.pos.y * 2.0) * _WaveAmp * w;
                float3 wp = TransformObjectToWorld(p);
                o.cs = TransformWorldToHClip(wp);
                o.col = i.col;
                o.dist = distance(wp, _WorldSpaceCameraPos);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half3 c = _Body.rgb * i.col.r + _Accent.rgb * i.col.g + half3(1, 1, 1) * i.col.b;
                c = lerp(c, _FlashColor.rgb, _Flash);
                float f = saturate((i.dist - _FadeStart) / max(0.01, _FadeEnd - _FadeStart));
                c = lerp(c, _FadeColor.rgb, f * f);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
