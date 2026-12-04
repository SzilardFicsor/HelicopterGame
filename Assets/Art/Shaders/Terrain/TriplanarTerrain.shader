Shader "Custom/Triplanar Terrain (URP)"
{
    Properties
    {
        [Header(Top Surface (flat faces))]
        [NoScaleOffset] _TopAlbedo ("Albedo", 2D) = "white" {}
        _TopTint ("Tint", Color) = (1,1,1,1)
        [NoScaleOffset][Normal] _TopNormal ("Normal Map", 2D) = "bump" {}
        _TopNormalStrength ("Normal Strength", Range(0, 3)) = 1
        _TopSmoothness ("Smoothness", Range(0, 1)) = 0.1
        _TopTiling ("Tiling (per world unit)", Float) = 0.25

        [Header(Side Surface (steep faces))]
        [NoScaleOffset] _SideAlbedo ("Albedo", 2D) = "white" {}
        _SideTint ("Tint", Color) = (1,1,1,1)
        [NoScaleOffset][Normal] _SideNormal ("Normal Map", 2D) = "bump" {}
        _SideNormalStrength ("Normal Strength", Range(0, 3)) = 1
        _SideSmoothness ("Smoothness", Range(0, 1)) = 0.1
        _SideTiling ("Tiling (per world unit)", Float) = 0.25

        [Header(Slope Blending)]
        _SlopeThreshold ("Slope Threshold (1 = only flat is top)", Range(0, 1)) = 0.6
        _SlopeBlend ("Slope Blend Softness", Range(0.001, 1)) = 0.2
        _SlopeNoiseStrength ("Slope Edge Noise Strength", Range(0, 0.5)) = 0.1
        _SlopeNoiseScale ("Slope Edge Noise Scale", Float) = 0.3

        [Header(Triplanar)]
        _TriplanarSharpness ("Projection Blend Sharpness", Range(1, 16)) = 4

        [Header(Anti Tiling)]
        [Toggle(_STOCHASTIC)] _Stochastic ("Stochastic Hex Tiling (3x texture cost)", Float) = 1
        _StochasticBlend ("Cell Blend Sharpness", Range(1, 8)) = 3
        _RotationStrength ("Random Rotation Amount", Range(0, 1)) = 1
        _ContrastRestore ("Restore Contrast", Range(0, 1)) = 0.5
        _MacroStrength ("Macro Variation Strength", Range(0, 1)) = 0.3
        _MacroScale ("Macro Variation Scale (per world unit)", Float) = 0.02

        [Header(Surface)]
        _Metallic ("Metallic", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_TopAlbedo);  SAMPLER(sampler_TopAlbedo);
        TEXTURE2D(_TopNormal);  SAMPLER(sampler_TopNormal);
        TEXTURE2D(_SideAlbedo); SAMPLER(sampler_SideAlbedo);
        TEXTURE2D(_SideNormal); SAMPLER(sampler_SideNormal);

        // Identical in every pass so the SRP Batcher stays happy
        CBUFFER_START(UnityPerMaterial)
            half4  _TopTint;
            half4  _SideTint;
            half   _TopNormalStrength;
            half   _SideNormalStrength;
            half   _TopSmoothness;
            half   _SideSmoothness;
            float  _TopTiling;
            float  _SideTiling;
            half   _SlopeThreshold;
            half   _SlopeBlend;
            half   _SlopeNoiseStrength;
            float  _SlopeNoiseScale;
            half   _TriplanarSharpness;
            half   _StochasticBlend;
            half   _RotationStrength;
            half   _ContrastRestore;
            half   _MacroStrength;
            float  _MacroScale;
            half   _Metallic;
        CBUFFER_END
        ENDHLSL

        // ------------------------------------------------------------------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local_fragment _STOCHASTIC

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half   fogFactor  : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = p.positionCS;
                OUT.positionWS = p.positionWS;
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogFactor  = ComputeFogFactor(p.positionCS.z);
                return OUT;
            }

            // ==============================================================
            //  Noise helpers
            // ==============================================================
            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float2 Hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float ValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                float n000 = Hash13(i);
                float n100 = Hash13(i + float3(1, 0, 0));
                float n010 = Hash13(i + float3(0, 1, 0));
                float n110 = Hash13(i + float3(1, 1, 0));
                float n001 = Hash13(i + float3(0, 0, 1));
                float n101 = Hash13(i + float3(1, 0, 1));
                float n011 = Hash13(i + float3(0, 1, 1));
                float n111 = Hash13(i + float3(1, 1, 1));

                return lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y),
                            lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
            }

            // ==============================================================
            //  Stochastic hex-grid tiling
            //  (based on Mikkelsen, "Practical Real-Time Hex-Tiling").
            //  The UV plane is split into a triangle grid. Every pixel is
            //  covered by 3 hex cells, each with its own random offset and
            //  rotation of the texture. The 3 results are blended smoothly.
            // ==============================================================
            struct HexTile
            {
                float3   w;
                float2   uv[3];
                float2x2 rot[3];
            };

            HexTile MakeHexTile(float2 uv)
            {
                HexTile t;
            #if defined(_STOCHASTIC)
                float2 g    = uv * 3.4641016;   // 2 * sqrt(3)
                float2 skew = float2(g.x, -0.57735027 * g.x + 1.15470054 * g.y);

                int2   baseId = (int2)floor(skew);
                float3 tmp    = float3(frac(skew), 0.0);
                tmp.z = 1.0 - tmp.x - tmp.y;

                float s  = step(0.0, -tmp.z);
                float s2 = 2.0 * s - 1.0;
                float3 w = float3(-tmp.z * s2, s - tmp.y * s2, s - tmp.x * s2);

                int si = (int)s;
                int2 v[3];
                v[0] = baseId + int2(si, si);
                v[1] = baseId + int2(si, 1 - si);
                v[2] = baseId + int2(1 - si, si);

                // Sharpen the blend so less of each cell is washed out
                w = pow(max(w, 0.0), _StochasticBlend);
                t.w = w / (w.x + w.y + w.z);

                [unroll]
                for (int i = 0; i < 3; i++)
                {
                    float2 vf  = float2(v[i]);
                    float2 cen = float2(vf.x, 0.5 * vf.x + 0.8660254 * vf.y) / 3.4641016;
                    float2 h   = Hash22(vf);
                    float2 h2  = Hash22(vf + 41.7);

                    float angle = (h2.x * 2.0 - 1.0) * PI * _RotationStrength;
                    float cs = cos(angle);
                    float sn = sin(angle);
                    float2x2 R = float2x2(cs, -sn, sn, cs);

                    t.rot[i] = R;
                    t.uv[i]  = mul(uv - cen, R) + cen + h;
                }
            #else
                t.w = float3(1, 0, 0);
                t.uv[0] = uv;   t.uv[1] = uv;   t.uv[2] = uv;
                t.rot[0] = float2x2(1, 0, 0, 1);
                t.rot[1] = t.rot[0];
                t.rot[2] = t.rot[0];
            #endif
                return t;
            }

            half3 HexAlbedo(TEXTURE2D_PARAM(tex, samp), HexTile t, float2 dx, float2 dy, half3 mean)
            {
            #if defined(_STOCHASTIC)
                half3 c = 0;
                [unroll]
                for (int i = 0; i < 3; i++)
                {
                    c += SAMPLE_TEXTURE2D_GRAD(tex, samp, t.uv[i], mul(dx, t.rot[i]), mul(dy, t.rot[i])).rgb * t.w[i];
                }
                // Blending averages colours together, which flattens contrast.
                // Push the result back away from the texture's mean colour.
                half k = lerp(1.0h, rsqrt(dot(t.w, t.w)), _ContrastRestore);
                return max(0, mean + (c - mean) * k);
            #else
                return SAMPLE_TEXTURE2D_GRAD(tex, samp, t.uv[0], dx, dy).rgb;
            #endif
            }

            // Returns a tangent space normal (z = up)
            half3 HexNormal(TEXTURE2D_PARAM(tex, samp), HexTile t, float2 dx, float2 dy, half strength)
            {
            #if defined(_STOCHASTIC)
                float2 xy = 0;
                half   z  = 0;
                [unroll]
                for (int i = 0; i < 3; i++)
                {
                    half3 n = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(tex, samp, t.uv[i], mul(dx, t.rot[i]), mul(dy, t.rot[i])));
                    // Rotate the normal's XY back into the un-rotated UV frame
                    xy += mul(t.rot[i], float2(n.xy)) * t.w[i];
                    z  += n.z * t.w[i];
                }
                half k = lerp(1.0h, rsqrt(dot(t.w, t.w)), _ContrastRestore);
                return half3(half2(xy) * k * strength, lerp(1.0h, z, saturate(strength)));
            #else
                half3 n = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(tex, samp, t.uv[0], dx, dy));
                return half3(n.xy * strength, lerp(1.0h, n.z, saturate(strength)));
            #endif
            }

            void SampleProjection(TEXTURE2D_PARAM(aTex, aSamp), TEXTURE2D_PARAM(nTex, nSamp),
                                  float2 uv, float2 dx, float2 dy, half3 mean, half nStrength,
                                  out half3 albedo, out half3 tn)
            {
                HexTile t = MakeHexTile(uv);
                albedo = HexAlbedo(TEXTURE2D_ARGS(aTex, aSamp), t, dx, dy, mean);
                tn     = HexNormal(TEXTURE2D_ARGS(nTex, nSamp), t, dx, dy, nStrength);
            }

            // ==============================================================
            //  Triplanar evaluation of one layer (albedo + world normal)
            //  Projections with ~zero weight are skipped entirely.
            // ==============================================================
            void EvalLayer(TEXTURE2D_PARAM(aTex, aSamp), TEXTURE2D_PARAM(nTex, nSamp),
                           float3 pos, float3 dpdx, float3 dpdy, half3 w, half3 n,
                           float tiling, half nStrength,
                           out half3 albedo, out half3 normalWS)
            {
                albedo   = 0;
                normalWS = 0;

                half3 mean = 0;
            #if defined(_STOCHASTIC)
                mean = SAMPLE_TEXTURE2D_LOD(aTex, aSamp, float2(0.5, 0.5), 12).rgb;
            #endif

                half3 a, tn;

                // X projection (YZ plane)
                [branch] if (w.x > 0.0h)
                {
                    SampleProjection(TEXTURE2D_ARGS(aTex, aSamp), TEXTURE2D_ARGS(nTex, nSamp),
                                     pos.zy * tiling, dpdx.zy * tiling, dpdy.zy * tiling, mean, nStrength, a, tn);
                    tn = half3(tn.xy + n.zy, abs(tn.z) * n.x);
                    albedo   += a * w.x;
                    normalWS += tn.zyx * w.x;
                }

                // Y projection (XZ plane)
                [branch] if (w.y > 0.0h)
                {
                    SampleProjection(TEXTURE2D_ARGS(aTex, aSamp), TEXTURE2D_ARGS(nTex, nSamp),
                                     pos.xz * tiling, dpdx.xz * tiling, dpdy.xz * tiling, mean, nStrength, a, tn);
                    tn = half3(tn.xy + n.xz, abs(tn.z) * n.y);
                    albedo   += a * w.y;
                    normalWS += tn.xzy * w.y;
                }

                // Z projection (XY plane)
                [branch] if (w.z > 0.0h)
                {
                    SampleProjection(TEXTURE2D_ARGS(aTex, aSamp), TEXTURE2D_ARGS(nTex, nSamp),
                                     pos.xy * tiling, dpdx.xy * tiling, dpdy.xy * tiling, mean, nStrength, a, tn);
                    tn = half3(tn.xy + n.xy, abs(tn.z) * n.z);
                    albedo   += a * w.z;
                    normalWS += tn.xyz * w.z;
                }

                normalWS = normalize(normalWS);
            }

            // ==============================================================
            half4 frag(Varyings IN) : SV_Target
            {
                float3 pos  = IN.positionWS;
                float3 dpdx = ddx(pos);
                float3 dpdy = ddy(pos);
                half3  geoN = normalize(IN.normalWS);

                // Triplanar weights. Tiny weights are dropped so those
                // projections can be skipped (saves a lot of texture reads).
                half3 w = pow(abs(geoN), _TriplanarSharpness);
                w /= (w.x + w.y + w.z);
                w = max(w - 0.02h, 0.0h);
                w /= (w.x + w.y + w.z);

                // Slope mask (1 = top layer, 0 = side layer), with noisy edge
                float slopeNoise = (ValueNoise3D(pos * _SlopeNoiseScale) - 0.5) * 2.0 * _SlopeNoiseStrength;
                half  threshold  = _SlopeThreshold + slopeNoise;
                half  halfBlend  = max(_SlopeBlend * 0.5h, 0.0001h);
                half  topMask    = smoothstep(threshold - halfBlend, threshold + halfBlend, geoN.y);

                // Evaluate only the layers that are actually visible here
                half3 topA = 0,  sideA = 0;
                half3 topN = geoN, sideN = geoN;

                [branch] if (topMask > 0.0h)
                {
                    EvalLayer(TEXTURE2D_ARGS(_TopAlbedo, sampler_TopAlbedo), TEXTURE2D_ARGS(_TopNormal, sampler_TopNormal),
                              pos, dpdx, dpdy, w, geoN, _TopTiling, _TopNormalStrength, topA, topN);
                    topA *= _TopTint.rgb;
                }
                [branch] if (topMask < 1.0h)
                {
                    EvalLayer(TEXTURE2D_ARGS(_SideAlbedo, sampler_SideAlbedo), TEXTURE2D_ARGS(_SideNormal, sampler_SideNormal),
                              pos, dpdx, dpdy, w, geoN, _SideTiling, _SideNormalStrength, sideA, sideN);
                    sideA *= _SideTint.rgb;
                }

                half3 albedo   = lerp(sideA, topA, topMask);
                half3 normalWS = normalize(lerp(sideN, topN, topMask));

                // Macro variation: very low frequency brightness noise that
                // breaks up repetition visible from far away
                float macroN = ValueNoise3D(pos * _MacroScale) * 0.65
                             + ValueNoise3D(pos * _MacroScale * 3.1 + 17.0) * 0.35;
                albedo *= max(0.0, 1.0 + (macroN - 0.5) * 3.0 * _MacroStrength);

                half smoothness = lerp(_SideSmoothness, _TopSmoothness, topMask);

                // Surface + lighting inputs
                SurfaceData surf = (SurfaceData)0;
                surf.albedo     = albedo;
                surf.metallic   = _Metallic;
                surf.smoothness = smoothness;
                surf.normalTS   = half3(0, 0, 1);
                surf.occlusion  = 1;
                surf.alpha      = 1;

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.positionCS = IN.positionCS;
                inputData.normalWS   = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                inputData.shadowCoord = ComputeScreenPos(IN.positionCS);
            #else
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
            #endif
                inputData.fogCoord = IN.fogFactor;
                inputData.vertexLighting = half3(0, 0, 0);
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(inputData, surf);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1;
                return color;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings   { float4 positionCS : SV_POSITION; };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS   = TransformObjectToWorldNormal(IN.normalOS);

            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirWS = _LightDirection;
            #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirWS));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                OUT.positionCS = positionCS;
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings   { float4 positionCS : SV_POSITION; };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half DepthFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // Needed when URP builds the camera depth texture from a
        // DepthNormals prepass (SSAO in Depth Normals mode, decals, etc.).
        // Without it this material is missing from the depth texture, which
        // breaks soft particles, SSAO, depth fade and so on.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }

            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings   { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };

            Varyings DepthNormalsVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormalsFrag(Varyings IN) : SV_Target
            {
            #if defined(_GBUFFER_NORMALS_OCT)
                float3 n = normalize(IN.normalWS);
                float2 oct = PackNormalOctQuadEncode(n);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                return half4(PackFloat2To888(remapped), 0.0);
            #else
                return half4(NormalizeNormalPerPixel(IN.normalWS), 0.0);
            #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
