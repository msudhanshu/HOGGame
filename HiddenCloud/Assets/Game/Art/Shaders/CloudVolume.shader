// One raymarched cloud volume per cloud, drawn on a camera-facing quad. The cloud is an ellipsoid
// of 3D-noise density (a pattern cloud extrudes its silhouette instead); the ray marches through it
// with Beer-Lambert transmittance, a short march toward the sun per sample for self-shadowing,
// a powder term for the dark-edge-in-light look, and Henyey-Greenstein forward scattering so a
// cloud in front of the sun glows from within.
Shader "HiddenCloud/CloudVolume"
{
    Properties
    {
        _NoiseTex3D ("Noise 3D (R shape, G worley mid, B worley fine)", 3D) = "" {}
        _Silhouette ("Silhouette", 2D) = "black" {}
        _Steps ("Ray steps", Float) = 12
        _LightSteps ("Light steps", Float) = 3
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            #pragma multi_compile_instancing
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE3D(_NoiseTex3D); SAMPLER(sampler_NoiseTex3D);
            TEXTURE2D(_Silhouette); SAMPLER(sampler_Silhouette);

            CBUFFER_START(UnityPerMaterial)
                float _Steps;
                float _LightSteps;
            CBUFFER_END

            // Set by SkyBackdrop every frame.
            float4 _HC_SunDir;       // xy screen-space dir to sun, z sun present
            float4 _HC_SunScreen;    // xy sun viewport pos, z aspect, w in front
            float4 _HC_SunColor;     // rgb * strength
            float4 _HC_SunWorldDir;  // xyz world direction toward the sun

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Shade)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Glow)    // rgb glow, a amount
                UNITY_DEFINE_INSTANCED_PROP(float4, _Params)  // x coherence, y alpha, z hasShape, w dissolve
                UNITY_DEFINE_INSTANCED_PROP(float4, _Seed)    // xyz noise offset, w density scale
                UNITY_DEFINE_INSTANCED_PROP(float4, _Radii)   // xyz ellipsoid half-sizes (world units), w scatter
                UNITY_DEFINE_INSTANCED_PROP(float4, _Quad)    // x quad half-size (world units)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Shape)   // x blend 0 (patchy shape) .. 1 (barely a shape)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float half = UNITY_ACCESS_INSTANCED_PROP(Props, _Quad).x;
                float3 pos = float3(v.positionOS.xy * 2.0 * half, 0.0);
                o.positionWS = TransformObjectToWorld(pos);
                o.positionHCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionHCS);
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float4 Noise(float3 uvw) { return SAMPLE_TEXTURE3D_LOD(_NoiseTex3D, sampler_NoiseTex3D, uvw, 0); }

            float Sil(float2 uv, float lod) { return SAMPLE_TEXTURE2D_LOD(_Silhouette, sampler_Silhouette, uv, lod).r; }

            // Cloud density at a local point. 'lo' skips the fine detail sample (light march).
            float Density(float3 p, float3 r, float3 seed, float coh, float hasShape, float blend, float dissolve, float t, bool lo)
            {
                float3 q = p / r;
                float base = saturate(1.0 - dot(q, q));
                float width = r.x * 2.0;
                if (hasShape > 0.5)
                {
                    // A cloud that only partly agrees to be the shape. The silhouette gates the
                    // density (never saturated, so noise carves it), a coarse noise mask punches
                    // patches out of it and breaks the boundary, and some of the plain ellipsoid
                    // blob survives outside the shape (spill). Blend pushes all three toward
                    // "just a cloud". Light-march samples use a blurrier silhouette so self-shadow
                    // has no hard outline copies.
                    float lod = 0.5 + (1.0 - coh) * 4.0 + blend * 2.0 + (lo ? 2.5 : 0.0);
                    float sil = smoothstep(0.12 + 0.2 * blend, 0.85, Sil(q.xy * 0.5 + 0.5, lod));
                    float thick = saturate(1.0 - q.z * q.z);
                    thick *= thick * (3.0 - 2.0 * thick);
                    float4 n0 = Noise(p / (width * 0.7) + seed.yzx * 1.3);
                    float patch = saturate((n0.r - (0.28 + 0.27 * blend)) * (3.5 - 1.5 * blend));
                    float silBase = sil * thick * (0.55 + 0.35 * sil) * (0.45 + 0.55 * patch) * (1.0 - 0.25 * blend);
                    float spill = base * saturate((n0.g - (0.75 - 0.35 * blend)) * 4.0) * (0.5 + 0.4 * blend);
                    base = lerp(base, max(silBase, spill), smoothstep(0.1, 0.8, coh));
                }
                if (base <= 0.0) return 0.0;

                float3 drift = float3(t * 0.004, -t * 0.002, t * 0.003);
                float4 n = Noise(p / (width * 0.42) + seed + drift);
                float shape = saturate(base * 1.3 + (n.r - 0.55) * 1.0);
                // Worley erosion carves cauliflower lobes; absolute term bites into the interior too.
                shape = saturate(shape - (1.0 - n.g) * (0.28 + 0.3 * (1.0 - shape)));
                if (!lo)
                {
                    float fine = Noise(p / (width * 0.12) + seed.zxy - drift * 1.5).b;
                    shape = saturate(shape - fine * (0.08 + 0.22 * (1.0 - shape)));
                }
                if (dissolve > 0.0)
                    shape *= 1.0 - smoothstep(dissolve - 0.08, dissolve + 0.02, n.g * 0.8 + 0.1);
                return shape;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
                float4 shade = UNITY_ACCESS_INSTANCED_PROP(Props, _Shade);
                float4 glow = UNITY_ACCESS_INSTANCED_PROP(Props, _Glow);
                float4 prm = UNITY_ACCESS_INSTANCED_PROP(Props, _Params);
                float4 seed = UNITY_ACCESS_INSTANCED_PROP(Props, _Seed);
                float4 radii = UNITY_ACCESS_INSTANCED_PROP(Props, _Radii);
                float blend = saturate(UNITY_ACCESS_INSTANCED_PROP(Props, _Shape).x);

                float coh = saturate(prm.x);
                float hasShape = prm.z;
                float dissolve = prm.w;
                float3 r = max(radii.xyz, 0.01);
                float scatter = radii.w;
                float densScale = seed.w;

                // Ray in cloud space (the quad's object space; the renderer keeps it unscaled).
                float3 camWS = GetCameraPositionWS();
                float3 dirWS = normalize(i.positionWS - camWS);
                float3 o = mul(UNITY_MATRIX_I_M, float4(camWS, 1.0)).xyz;
                float3 d = normalize(mul((float3x3)UNITY_MATRIX_I_M, dirWS));
                float3 sunL = normalize(mul((float3x3)UNITY_MATRIX_I_M, _HC_SunWorldDir.xyz));

                // Ellipsoid intersection in scaled space.
                float3 os = o / r;
                float3 ds = d / r;
                float a = dot(ds, ds);
                float b = 2.0 * dot(os, ds);
                float c = dot(os, os) - 1.0;
                float disc = b * b - 4.0 * a * c;
                if (disc <= 0.0) discard;
                float sq = sqrt(disc);
                float t0 = max((-b - sq) / (2.0 * a), 0.0);
                float t1 = (-b + sq) / (2.0 * a);
                if (t1 <= t0) discard;

                int steps = (int)_Steps;
                int lightSteps = (int)_LightSteps;
                float dt = (t1 - t0) / steps;
                float2 sp = i.screenPos.xy / max(i.screenPos.w, 1e-4);
                float jitter = Hash(sp * 1024.0) * dt;   // static dither: no temporal shimmer

                float time = _Time.y;
                float sigma = 0.9 * densScale;          // extinction per unit length at density 1
                float lightLen = r.x * 0.3;             // light march step length
                float cosT = dot(d, sunL);
                float g = 0.45;
                float phase = (1.0 - g * g) / pow(1.0 + g * g - 2.0 * g * cosT, 1.5);
                phase = lerp(1.0, phase, 0.75) * _HC_SunDir.z + (1.0 - _HC_SunDir.z);
                float3 sunCol = _HC_SunColor.rgb * scatter;

                float3 col = 0.0;
                float T = 1.0;
                float t = t0 + jitter;
                float lightT = 1.0;
                [loop]
                for (int s = 0; s < steps && t < t1; s++, t += dt)
                {
                    float3 p = o + d * t;
                    float dens = Density(p, r, seed.xyz, coh, hasShape, blend, dissolve, time, false);
                    if (dens > 0.004)
                    {
                        // Self-shadow: short march toward the sun (every other sample reuses the last).
                        if ((s & 1) == 0 || lightT == 1.0)
                        {
                            // Growing steps: fine near the sample, coarse farther out.
                            float od = 0.0;
                            float dist = 0.0;
                            float len = lightLen * 0.45;
                            [loop]
                            for (int l = 0; l < lightSteps; l++)
                            {
                                dist += len;
                                od += Density(p + sunL * dist, r, seed.xyz, coh, hasShape, blend, dissolve, time, true) * len;
                                len *= 1.8;
                            }
                            od *= sigma * 0.8;
                            lightT = exp(-od) * (1.0 - exp(-od * 2.0 - 0.3)) * 1.35;   // Beer + powder
                        }
                        float h = saturate(p.y / r.y * 0.5 + 0.6);
                        float3 amb = lerp(shade.rgb, tint.rgb, h) * (0.6 + 0.4 * lightT);
                        float3 c3 = amb + sunCol * lightT * phase * 0.9;
                        c3 = lerp(c3, glow.rgb * 1.8, glow.a);
                        float aStep = 1.0 - exp(-dens * dt * sigma);
                        col += T * aStep * c3;
                        T *= 1.0 - aStep;
                        if (T < 0.02) break;
                    }
                }

                float alpha = (1.0 - T) * prm.y;
                if (alpha <= 0.002) discard;
                return half4(col / max(1.0 - T, 1e-4), alpha);
            }
            ENDHLSL
        }
    }
}
