Shader "HiddenCloud/PcbBoard"
{
    // Fully procedural circuit-board surface for the PCB Dive corridor (no textures, no tiling seams).
    // UV is in metres: u across the face, v along the tunnel (chunk-local; _ZBase adds the chunk's world offset so
    // traces run unbroken from chunk to chunk). Draws: dark solder mask, copper bus traces with solder-pad end caps and
    // vias, sparse cross-links, a beveled "height" fake (analytic edge slope, no normal map) and scrolling data pulses.
    Properties
    {
        _Mask ("Solder Mask", Color) = (0.03, 0.12, 0.08, 1)
        _Copper ("Copper", Color) = (0.85, 0.5, 0.25, 1)
        [HDR] _Glow ("Data Pulse (HDR)", Color) = (0.2, 1.6, 2.2, 1)
        _FadeColor ("Distance Fade Color", Color) = (0.01, 0.03, 0.03, 1)
        _FadeStart ("Fade Start", Float) = 10
        _FadeEnd ("Fade End", Float) = 95
        _Pitch ("Lane Pitch (m)", Float) = 0.24
        _TraceW ("Trace Width (m)", Float) = 0.1
        _PulseSpeed ("Pulse Speed", Float) = 0.9
        _Bevel ("Bevel Strength", Float) = 1.4
        _ZBase ("Chunk Z Base", Float) = 0
        _Salt ("Surface Salt", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Board"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Mask, _Copper, _Glow, _FadeColor;
                float _FadeStart, _FadeEnd, _Pitch, _TraceW, _PulseSpeed, _Bevel, _ZBase, _Salt;
            CBUFFER_END

            struct A { float4 pos : POSITION; float3 nrm : NORMAL; float4 tan : TANGENT; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 cs : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wp : TEXCOORD1;
                float3 n : TEXCOORD2;
                float3 t : TEXCOORD3;
                float3 b : TEXCOORD4;
            };

            V vert(A i)
            {
                V o;
                o.wp = TransformObjectToWorld(i.pos.xyz);
                o.cs = TransformWorldToHClip(o.wp);
                o.uv = float2(i.uv.x, i.uv.y + _ZBase);
                o.n = TransformObjectToWorldNormal(i.nrm);
                o.t = TransformObjectToWorldDir(i.tan.xyz);
                o.b = cross(o.n, o.t) * i.tan.w;
                return o;
            }

            float h11(float n) { return frac(sin(n * 127.1 + 1.7) * 43758.5453); }
            float h21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            half4 frag(V i) : SV_Target
            {
                float2 p = i.uv;
                float fw = max(fwidth(p.x), fwidth(p.y)) + 1e-5;
                float aa = fw * 0.75;
                float halfW = _TraceW * 0.5;

                // ---- longitudinal data bus: parallel lanes running down the tunnel ------------------------
                float lanef = p.x / _Pitch;
                float lane = floor(lanef);
                float lx = (lanef - lane - 0.5) * _Pitch;           // metres from lane centre
                float hl = h21(float2(lane, _Salt));
                float segLen = lerp(2.5, 9.0, hl);
                float sy = (p.y + hl * 37.0) / segLen;
                float seg = floor(sy);
                float fy = frac(sy) * segLen;                       // metres into the segment
                float hs = h21(float2(lane + seg * 0.37, _Salt + 3.1));
                float on = step(0.42, hs);

                float dLine = abs(lx) - halfW;
                float line1 = on * (1.0 - smoothstep(-aa, aa, dLine));

                // solder pads at both ends of each segment, with a via hole
                float padR = _TraceW * 1.25;
                float2 e0 = float2(lx, fy);
                float2 e1 = float2(lx, fy - segLen);
                float2 eNear = dot(e0, e0) < dot(e1, e1) ? e0 : e1;
                float dPad = length(eNear) - padR;
                float pad = on * (1.0 - smoothstep(-aa, aa, dPad));
                float hole = on * (1.0 - smoothstep(-aa, aa, length(eNear) - padR * 0.38));

                // ---- cross links: short transverse traces ----------------------------------------------------
                float rowPitch = _Pitch * 3.0;
                float rowf = p.y / rowPitch;
                float row = floor(rowf);
                float ly = (rowf - row - 0.5) * rowPitch;
                float cw = 1.2;
                float cxf = (p.x + h21(float2(row, _Salt)) * 5.0) / cw;
                float cx = floor(cxf);
                float on2 = step(0.9, h21(float2(row * 1.31 + cx, _Salt + 9.0)));
                float dCross = abs(ly) - halfW * 0.85;
                float line2 = on2 * (1.0 - smoothstep(-aa, aa, dCross));

                float copperMask = saturate(max(max(line1, pad), line2));
                // thin sub-pixel detail turns into noise at distance, so let it melt into the mask colour
                float detail = saturate(1.0 - fw / _Pitch * 1.6);
                copperMask *= detail;

                // ---- fake height: analytic bevel slope in (u,v) ----------------------------------------------
                float2 grad = float2(0, 0);
                float bw = max(halfW * 0.5, aa * 1.5);
                float edge1 = exp(-pow(dLine / bw, 2.0)) * on;
                float edgeP = exp(-pow(dPad / bw, 2.0)) * on;
                float edge2 = exp(-pow(dCross / bw, 2.0)) * on2;
                grad += float2(sign(lx) * edge1, 0);
                grad += normalize(eNear + 1e-5) * edgeP * 1.2;
                grad += float2(0, sign(ly) * edge2);
                grad *= detail * _Bevel;
                grad -= normalize(eNear + 1e-5) * hole * 0.9 * detail;

                float3 N = normalize(i.n);
                float3 T = normalize(i.t);
                float3 B = normalize(i.b);
                float3 n = normalize(N - (T * grad.x + B * grad.y) * 0.6);

                float3 toCam = _WorldSpaceCameraPos - i.wp;
                float dist = length(toCam);
                float3 V = toCam / max(dist, 1e-3);
                float att = 1.0 / (1.0 + dist * dist * 0.0035);     // headlight on the probe
                float ndv = saturate(dot(n, V));
                float3 Lfix = normalize(float3(0.35, 0.8, -0.25));
                float ndl = saturate(dot(n, Lfix));
                float3 H = normalize(V + Lfix);
                float spec = pow(saturate(dot(n, H)), 40.0);
                float specHead = pow(ndv, 24.0) * att;

                // solder mask with a little grain
                float grain = h21(floor(p * 90.0)) * 0.06;
                float3 mask = _Mask.rgb * (0.55 + grain) * (0.35 + 0.65 * ndv * att + 0.25 * ndl);
                mask += _Mask.rgb * 0.8 * spec * 0.3;

                float3 copper = _Copper.rgb * 0.7 * (0.25 + 1.0 * ndv * att + 0.45 * ndl);
                copper += lerp(_Copper.rgb, float3(1, 0.9, 0.75), 0.5) * (spec * 1.1 + specHead * 0.9);
                copper = lerp(copper, copper * 0.12, hole);

                float3 col = lerp(mask, copper, copperMask);

                // ---- data pulses: bright dashes racing along "live" lanes ------------------------------------
                float live = step(0.55, h21(float2(lane + 11.0, _Salt)));
                float spd = _PulseSpeed * (0.6 + hl);
                float pf = frac((p.y + hl * 53.0) / 14.0 - _Time.y * spd * 0.35);
                float pulse = smoothstep(0.86, 0.98, pf) * (1.0 - smoothstep(0.98, 1.0, pf));
                float glow = on * live * pulse * (1.0 - smoothstep(-aa, aa, abs(lx) - halfW * 0.55)) * detail;
                col += _Glow.rgb * glow;

                float f = saturate((dist - _FadeStart) / max(0.01, _FadeEnd - _FadeStart));
                col = lerp(col, _FadeColor.rgb, f * f);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
