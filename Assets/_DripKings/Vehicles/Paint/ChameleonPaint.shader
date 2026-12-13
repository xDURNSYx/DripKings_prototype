// DripKings - Chameleon / flip-flop pearlescent car paint
// URP 17.3 (Unity 6000.3). Hand-written Lit shader: the colour shift is a
// view-angle effect, so it has to be computed per-pixel. A baked texture
// cannot do this.
Shader "DripKings/Chameleon Paint"
{
    Properties
    {
        [Header(Flip Flop)]
        [MainColor] _FaceColor      ("Face Colour (head-on)", Color) = (0.90, 0.16, 0.03, 1)
        _MidColor                   ("Mid Colour", Color)            = (0.48, 0.04, 0.09, 1)
        _FlopColor                  ("Flop Colour (grazing)", Color) = (0.015, 0.015, 0.02, 1)
        _ShiftPower                 ("Shift Falloff", Range(0.25, 8))  = 2.2
        _MidPoint                   ("Mid Point", Range(0.05, 0.95))   = 0.45
        _ShiftSharpness             ("Shift Sharpness", Range(0, 1))   = 0.35

        [Header(Surface)]
        _Metallic                   ("Metallic", Range(0,1))   = 0.85
        _Smoothness                 ("Smoothness", Range(0,1)) = 0.78
        _Occlusion                  ("Occlusion", Range(0,1))  = 1.0

        [Header(Clear Coat)]
        [Toggle(_CLEARCOAT)] _ClearCoatToggle ("Enable Clear Coat", Float) = 1
        _ClearCoatMask              ("Clear Coat Strength", Range(0,1))   = 1.0
        _ClearCoatSmoothness        ("Clear Coat Smoothness", Range(0,1)) = 0.95

        [Header(Metallic Flake)]
        [Toggle(_FLAKES_ON)] _FlakesToggle ("Enable Flake", Float) = 1
        _FlakeColor                 ("Flake Colour", Color)            = (1,1,1,1)
        _FlakeDensity               ("Flake Density", Range(20, 600))  = 180
        _FlakeCoverage              ("Flake Coverage", Range(0,1))     = 0.12
        _FlakeStrength              ("Flake Strength", Range(0,1))     = 0.5
        _FlakeFadeStart             ("Flake Fade Start (m)", Float)    = 5
        _FlakeFadeEnd               ("Flake Fade End (m)", Float)      = 22

        // Kept so the material inspector + depth/shadow passes behave.
        [HideInInspector] _Cull    ("__cull", Float)    = 2.0
        [HideInInspector] _Surface ("__surface", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType"            = "Opaque"
            "RenderPipeline"        = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "Queue"                 = "Geometry"
            "IgnoreProjector"       = "True"
        }
        LOD 300

        // ------------------------------------------------------------------
        // Shared material block. Identical in every pass so the SRP Batcher
        // stays happy - that is what keeps a car park full of cars cheap.
        // ------------------------------------------------------------------
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4  _FaceColor;
            half4  _MidColor;
            half4  _FlopColor;
            half4  _FlakeColor;
            half   _ShiftPower;
            half   _MidPoint;
            half   _ShiftSharpness;
            half   _Metallic;
            half   _Smoothness;
            half   _Occlusion;
            half   _ClearCoatToggle;
            half   _ClearCoatMask;
            half   _ClearCoatSmoothness;
            half   _FlakesToggle;
            half   _FlakeDensity;
            half   _FlakeCoverage;
            half   _FlakeStrength;
            float  _FlakeFadeStart;
            float  _FlakeFadeEnd;
            float  _Cull;
            float  _Surface;
        CBUFFER_END
        ENDHLSL

        // ==================================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex   ChameleonVertex
            #pragma fragment ChameleonFragment

            // Material keywords
            #pragma shader_feature_local_fragment _CLEARCOAT
            #pragma shader_feature_local_fragment _FLAKES_ON

            // URP keywords (mirrors URP 17.3 Lit.shader ForwardLit)
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            // Unity keywords
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes
            {
                float4 positionOS        : POSITION;
                float3 normalOS          : NORMAL;
                float2 staticLightmapUV  : TEXCOORD1;
                float2 dynamicLightmapUV : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;   // flakes must stick to the car, not the world
                half3  normalWS   : TEXCOORD2;

            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4 fogFactorAndVertexLight : TEXCOORD3;
            #else
                half  fogFactor               : TEXCOORD3;
            #endif

            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD4;
            #endif

                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);
            #ifdef DYNAMICLIGHTMAP_ON
                float2 dynamicLightmapUV : TEXCOORD6;
            #endif
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion : TEXCOORD7;
            #endif

                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // ----------------------------------------------------------
            // The actual flip-flop. Three stops, because real chameleon
            // paint travels through a mid hue rather than cross-fading
            // straight from face colour to flop colour.
            // ----------------------------------------------------------
            half3 FlipFlopColour(half3 N, half3 V)
            {
                half NdotV  = saturate(dot(N, V));
                half facing = 1.0h - NdotV;                       // 0 head-on, 1 grazing
                half t      = PositivePow(facing, _ShiftPower);

                half soft = lerp(0.35h, 0.02h, _ShiftSharpness);
                half wA   = smoothstep(0.0h, _MidPoint + soft, t);
                half wB   = smoothstep(max(_MidPoint - soft, 0.0h), 1.0h, t);

                half3 c = lerp(_FaceColor.rgb, _MidColor.rgb, wA);
                c       = lerp(c, _FlopColor.rgb, wB);
                return c;
            }

            Varyings ChameleonVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs   vn = GetVertexNormalInputs(input.normalOS);

                output.positionWS = vp.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS   = vn.normalWS;
                output.positionCS = vp.positionCS;

                half fogFactor = 0;
                #if !defined(_FOG_FRAGMENT)
                    fogFactor = ComputeFogFactor(vp.positionCS.z);
                #endif
                half3 vertexLight = VertexLighting(vp.positionWS, vn.normalWS);
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
                #else
                    output.fogFactor = fogFactor;
                #endif

                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                #ifdef DYNAMICLIGHTMAP_ON
                    output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
                #endif
                OUTPUT_SH4(vp.positionWS, output.normalWS.xyz,
                           GetWorldSpaceNormalizeViewDir(vp.positionWS),
                           output.vertexSH, output.probeOcclusion);

                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    output.shadowCoord = GetShadowCoord(vp);
                #endif

                return output;
            }

            void InitializeInputData(Varyings input, out InputData inputData)
            {
                inputData = (InputData)0;
                inputData.positionWS      = input.positionWS;
                inputData.normalWS        = NormalizeNormalPerPixel(input.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                #if defined(DEBUG_DISPLAY)
                    inputData.positionCS = input.positionCS;
                #endif

                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    inputData.shadowCoord = input.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
                #else
                    inputData.shadowCoord = float4(0, 0, 0, 0);
                #endif

                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    inputData.fogCoord       = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
                    inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
                #else
                    inputData.fogCoord       = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                #endif

                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                #if defined(DEBUG_DISPLAY)
                    #if defined(DYNAMICLIGHTMAP_ON)
                        inputData.dynamicLightmapUV = input.dynamicLightmapUV;
                    #endif
                    #if defined(LIGHTMAP_ON)
                        inputData.staticLightmapUV = input.staticLightmapUV;
                    #else
                        inputData.vertexSH = input.vertexSH;
                    #endif
                    #if defined(USE_APV_PROBE_OCCLUSION)
                        inputData.probeOcclusion = input.probeOcclusion;
                    #endif
                #endif
            }

            void InitializeBakedGIData(Varyings input, inout InputData inputData)
            {
                #if defined(_SCREEN_SPACE_IRRADIANCE)
                    inputData.bakedGI = SAMPLE_GI(_ScreenSpaceIrradiance, input.positionCS.xy);
                #elif defined(DYNAMICLIGHTMAP_ON)
                    inputData.bakedGI   = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
                    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                #elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                    inputData.bakedGI = SAMPLE_GI(input.vertexSH,
                        GetAbsolutePositionWS(inputData.positionWS),
                        inputData.normalWS,
                        inputData.viewDirectionWS,
                        input.positionCS.xy,
                        input.probeOcclusion,
                        inputData.shadowMask);
                #else
                    inputData.bakedGI    = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                #endif
            }

            half4 ChameleonFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                #ifdef LOD_FADE_CROSSFADE
                    LODFadeCrossFade(input.positionCS);
                #endif

                InputData inputData;
                InitializeInputData(input, inputData);

                half smoothness = _Smoothness;
                half3 flakeTint = 0.0h;

                // ---- metallic flake -----------------------------------
                #ifdef _FLAKES_ON
                {
                    float3 cell = floor(input.positionOS * _FlakeDensity);
                    float  h    = frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                    half   isFlake = step(1.0h - _FlakeCoverage, (half)h);

                    float d    = distance(GetCameraPositionWS(), input.positionWS);
                    half  fade = 1.0h - saturate((half)((d - _FlakeFadeStart) / max(_FlakeFadeEnd - _FlakeFadeStart, 0.001)));
                    half  amt  = isFlake * fade * _FlakeStrength;

                    float3 rnd = frac(sin(float3(
                        dot(cell, float3(127.1, 311.7,  74.7)),
                        dot(cell, float3(269.5, 183.3, 246.1)),
                        dot(cell, float3(113.5, 271.9, 124.6)))) * 43758.5453) * 2.0 - 1.0;

                    inputData.normalWS = NormalizeNormalPerPixel(inputData.normalWS + (half3)rnd * amt * 0.25h);
                    smoothness = saturate(smoothness + amt * 0.15h);
                    flakeTint  = _FlakeColor.rgb * amt * 0.06h;
                }
                #endif

                // ---- the paint ----------------------------------------
                half3 paint = FlipFlopColour(inputData.normalWS, inputData.viewDirectionWS) + flakeTint;

                SurfaceData surfaceData      = (SurfaceData)0;
                surfaceData.albedo           = saturate(paint);
                surfaceData.metallic         = _Metallic;
                surfaceData.smoothness       = smoothness;
                surfaceData.occlusion        = _Occlusion;
                surfaceData.alpha            = 1.0h;
                surfaceData.normalTS         = half3(0, 0, 1);
                surfaceData.emission         = 0;
                surfaceData.specular         = 0;
                #ifdef _CLEARCOAT
                    surfaceData.clearCoatMask       = _ClearCoatMask;
                    surfaceData.clearCoatSmoothness = _ClearCoatSmoothness;
                #else
                    surfaceData.clearCoatMask       = 0.0h;
                    surfaceData.clearCoatSmoothness = 1.0h;
                #endif

                InitializeBakedGIData(input, inputData);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a   = 1.0h;
                return color;
            }
            ENDHLSL
        }

        // ==================================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex   ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS   = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif

                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                #ifdef LOD_FADE_CROSSFADE
                    LODFadeCrossFade(input.positionCS);
                #endif
                return 0;
            }
            ENDHLSL
        }

        // ==================================================================
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex   DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                #ifdef LOD_FADE_CROSSFADE
                    LODFadeCrossFade(input.positionCS);
                #endif
                return 0;
            }
            ENDHLSL
        }

        // ==================================================================
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex   DepthNormalsVertexDK
            #pragma fragment DepthNormalsFragmentDK
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVertexDK(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFragmentDK(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                #ifdef LOD_FADE_CROSSFADE
                    LODFadeCrossFade(input.positionCS);
                #endif
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
