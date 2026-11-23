// Infinite-zoom kaleidoscopic fractal. The screen is mapped to a log-polar tunnel (u = log r, scrolled
// by _Flow, so structure is born at the centre and flows outward forever), the angle is folded into N
// mirrored segments, and the resulting plane is iterated with the Kali set z = |z|/|z|² − c, colouring
// by orbit traps through a cosine palette.
//
// Slot 0 is the background look, slot 1 the look it is morphing toward (full-screen, weight = morph
// fraction), slots 2..7 are target/decoy "lenses": soft screen regions where the parameters AND the
// folded coordinate are blended toward that lens's motif. Because the iteration runs once on the
// blended inputs, a lens has no hard edge: it is the same fractal smoothly turning into another style.
Shader "HiddenCloud/Fractal"
{
    Properties
    {
        _Flow ("Flow (accumulated zoom)", Float) = 0
        _Rot ("Rotation (accumulated)", Float) = 0
        _KU ("Radial scale", Float) = 1.5
        _Glow ("Glow", Float) = 1
        _Iters ("Iterations", Float) = 12
        _IconCenter ("Icon crop centre", Vector) = (0.3, 0.12, 0, 0)
        _IconScale ("Icon crop scale", Float) = 0.55
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Background+10" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Flow;
            float _Rot;
            float _KU;
            float _Glow;
            float _Iters;
            float4 _IconCenter;
            float _IconScale;
        CBUFFER_END

        // Per slot (0 bg, 1 morph partner, 2..7 lenses).
        float4 _LensPos[8];    // xy centre, z radius (p space), w weight
        float4 _LensExtra[8];  // x found pulse (0..1)
        float4 _M0[8];         // c.x, c.y, fold, scale
        float4 _M1[8];         // ring, freq, rotation, -
        float4 _M2[8];         // palette a
        float4 _M3[8];         // palette b
        float4 _M4[8];         // palette d

        // Screen point -> tunnel plane for one motif (folded angle, scrolled log radius).
        float2 PlaneCoord(float2 p, float4 m0, float4 m1)
        {
            float r = length(p) + 1e-4;
            float a = atan2(p.y, p.x) + _Rot * m1.z;
            float seg = 6.2831853 / max(m0.z, 1.0);
            float f = abs(frac(a / seg + 0.5) * 2.0 - 1.0);   // mirrored triangle wave, 0..1
            float ang = f * seg * 0.5;
            float u = log(r) * _KU - _Flow;
            return float2(u, ang * m0.z * 0.55) * m0.w;
        }

        half3 Pal(float t, float3 a, float3 b, float freq, float3 d)
        {
            return half3(a + b * cos(6.2831853 * (freq * t + d)));
        }

        // One complete look, from an already-mapped plane point and (blended) parameters. Returns rgb (HDR).
        half3 Look(float2 z, float4 m0, float4 m1, float3 pa, float3 pb, float3 pd)
        {
            float2 c = m0.xy;
            float acc = 0.0;
            float trap = 1e3;
            float pl = length(z);
            int iters = (int)_Iters;
            [loop]
            for (int k = 0; k < iters; k++)
            {
                z = abs(z) / (dot(z, z) + 1e-3) - c;
                float l = length(z);
                acc += abs(l - pl);
                pl = l;
                trap = min(trap, abs(l - m1.x));
            }

            // Smooth triangle wave of the orbit value (continuous, no seams) selects a point on a three-stop
            // gradient: pa = dark, pb = mid, pd = bright accent. Each look keeps one hue family.
            float t = 1.0 - abs(frac(acc * 0.03 * m1.y) * 2.0 - 1.0);
            t = pow(t, 1.8);                                   // most of the field sits in dark/mid
            half3 col = lerp(lerp(pa, pb, smoothstep(0.0, 0.5, t)), pd, smoothstep(0.6, 1.0, t) * 0.6);
            // The trap is a minimum over all iterations, so it is small almost everywhere: a sharp falloff
            // keeps the bright filaments thin instead of washing the whole field out.
            // Final iterate's distance to the trap ring (log scale), so filaments are thin and structured.
            float tr = abs(log(max(pl, 1e-3)) - log(max(m1.x, 1e-3)));
            float filament = exp(-tr * 5.0);
            col *= 0.5 + 0.7 * filament;
            col += pd * filament * filament * 0.5 * _Glow;
            return col;
        }

        // Background first: slot 0 morphing into slot 1 (parameters and plane blended, slow and full-screen).
        // A target "lens" then changes only the STRUCTURE of the pattern (symmetry, constant, scale) and
        // inherits the background's live palette, so it is the same material rendered a different way, not a
        // differently coloured object. Its influence is a wide, irregular, noise-warped falloff that also
        // follows the tunnel's own flow, so there is no outline to find: you notice the pattern's structure.
        half3 Fractal(float2 p)
        {
            float4 m0 = _M0[0], m1 = _M1[0];
            float3 pa = _M2[0].rgb, pb = _M3[0].rgb, pd = _M4[0].rgb;
            float2 z = PlaneCoord(p, m0, m1);
            {
                float w = _LensPos[1].w;
                if (w > 0.002)
                {
                    float4 n0 = _M0[1], n1 = _M1[1];
                    z = lerp(z, PlaneCoord(p, n0, n1), w);
                    m0 = lerp(m0, n0, w);
                    m1 = lerp(m1, n1, w);
                    pa = lerp(pa, _M2[1].rgb, w);
                    pb = lerp(pb, _M3[1].rgb, w);
                    pd = lerp(pd, _M4[1].rgb, w);
                }
            }
            half3 col = Look(z, m0, m1, pa, pb, pd);

            float pulse = 0.0;
            [loop]
            for (int i = 2; i < 8; i++)
            {
                float w = _LensPos[i].w;
                if (w < 0.002) continue;
                float2 dv = p - _LensPos[i].xy;
                float rad = max(_LensPos[i].z, 1e-4);
                // Domain-warped distance: the edge wobbles along the angle and drifts with time, so the
                // region is never a clean disc.
                float ang = atan2(dv.y, dv.x);
                float wob = 1.0 + 0.28 * sin(ang * 3.0 + _Time.y * 0.35 + float(i))
                                + 0.16 * sin(ang * 5.0 - _Time.y * 0.27 + 1.7 * float(i));
                float d = length(dv) / (rad * wob);
                float f = 1.0 - smoothstep(0.0, 1.0, d);
                float ww = w * f * f * (3.0 - 2.0 * f);
                if (ww < 0.002) continue;
                // Same palette (the live background one), the motif's own structure.
                float4 q0 = _M0[i];
                float4 q1 = float4(_M1[i].x, m1.y, _M1[i].z, 0.0);   // keep the background's colour frequency
                float2 zq = PlaneCoord(p, q0, q1);
                half3 other = Look(zq, q0, q1, pa, pb, pd);
                col = lerp(col, other, ww);
                pulse += _LensExtra[i].x * ww;
            }
            col *= 1.0 + pulse * 0.5;
            // Fade the exact centre of the tunnel, where log(r) diverges, into darkness.
            col *= smoothstep(0.0, 0.05, length(p));
            return col;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionHCS : SV_POSITION; float4 screenPos : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionHCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.screenPos.xy / max(i.screenPos.w, 1e-4);
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = (uv - 0.5) * float2(aspect, 1.0);
                return half4(Fractal(p), 1.0);
            }
            ENDHLSL
        }

        // Used with Graphics.Blit to bake target icons: a fixed crop of the tunnel, clipped to a disc.
        Pass
        {
            Name "Icon"
            HLSLPROGRAM
            #pragma vertex vertIcon
            #pragma fragment fragIcon
            #pragma target 3.5

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vertIcon(Attributes v)
            {
                Varyings o;
                o.positionHCS = float4(v.positionOS.xy * 2.0 - 1.0, 0.0, 1.0);
                o.uv = v.uv;
                return o;
            }

            half4 fragIcon(Varyings i) : SV_Target
            {
                float2 q = i.uv - 0.5;
                float disc = 1.0 - smoothstep(0.44, 0.5, length(q));
                float2 p = _IconCenter.xy + q * 2.0 * _IconScale;
                return half4(Fractal(p) * disc, disc);
            }
            ENDHLSL
        }
    }
}
