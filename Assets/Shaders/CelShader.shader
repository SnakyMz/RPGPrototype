Shader "Custom/CelShader"
{
    Properties
    {
        [Header(Base)]
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)

        [Header(Normal)]
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1

        [Header(Emission)]
        _EmissionMap ("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0,0,0,1)

        [Header(Cel Shading)]
        [IntRange] _Shades ("Shades (number of tones)", Range(2, 4)) = 2
        _ShadowDarkness ("Shadow Darkness", Range(0, 1)) = 0.7
        _AdditionalLightStrength ("Additional Lights Strength", Range(0, 2)) = 1

        [Header(Rim Light)]
        [Toggle(_RIM_ON)] _RimEnabled ("Enable Rim Light", Float) = 0
        [HDR] _RimColor ("Rim Color", Color) = (1,1,1,1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3

        [Header(Outline)]
        _OutlineColor ("Outline Color", Color) = (0.02,0.02,0.03,1)
        _OutlineWidth ("Outline Width (world units)", Range(0, 0.01)) = 0.005
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        // Shared by all passes so the SRP Batcher stays happy
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _NormalStrength;
            half4  _EmissionColor;
            half   _Shades;
            half   _ShadowDarkness;
            half   _AdditionalLightStrength;
            half   _RimEnabled;
            half4  _RimColor;
            half   _RimPower;
            half4  _OutlineColor;
            half   _OutlineWidth;
        CBUFFER_END
        ENDHLSL

        // ---------------------------------------------------------------
        // Pass 1: Outline (inverted hull, back faces only)
        // ---------------------------------------------------------------
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                positionWS += normalWS * _OutlineWidth;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                return half4(_OutlineColor.rgb, 1);
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------
        // Pass 2: Cel lit pass
        // ---------------------------------------------------------------
        Pass
        {
            Name "CelForward"
            Tags { "LightMode"="UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            // Main light shadows
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            // Additional lights (works with Forward and Forward+)
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS

            // Rim light toggle
            #pragma shader_feature_local_fragment _RIM_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3; // w = bitangent sign
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs   nrm = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS   = nrm.normalWS;
                OUT.tangentWS  = float4(nrm.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            // Contribution of one additional light: banded, hard shadowed.
            // Uses ceil so any light that reaches the surface gives at least the first band.
            half3 CelAdditionalLight(Light light, float3 normalWS, half3 albedo, float n)
            {
                float x = saturate(dot(normalWS, light.direction))
                        * saturate(light.distanceAttenuation)
                        * step(0.5, light.shadowAttenuation);
                float band = ceil(saturate(x) * n) / n;
                return albedo * light.color * band * _AdditionalLightStrength;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // --- Textures ---
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo  = baseTex.rgb * _BaseColor.rgb;

                // --- Normal map (tangent space -> world space) ---
                half3 normalTS = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _NormalStrength);
                float3 N = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = cross(N, T) * IN.tangentWS.w;
                float3 normalWS = normalize(mul(normalTS, float3x3(T, B, N)));

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float  n = max(_Shades, 2);

                // --- Main light + received shadows ---
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                float ndl  = dot(normalWS, mainLight.direction) * 0.5 + 0.5;
                float band = min(floor(saturate(ndl) * n), n - 1) / (n - 1);
                float shadow = step(0.5, mainLight.shadowAttenuation);
                float light  = band * shadow;

                // Shadow = the same base color, just darker
                half shade = lerp(1.0 - _ShadowDarkness, 1.0, light);
                half3 color = albedo * shade * mainLight.color;

                // --- Additional lights ---
                #if defined(_ADDITIONAL_LIGHTS) || defined(USE_FORWARD_PLUS) || defined(USE_CLUSTER_LIGHT_LOOP)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = IN.positionWS;
                    inputData.normalWS = normalWS;
                    inputData.viewDirectionWS = viewDirWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                    half4 shadowMask = half4(1, 1, 1, 1);

                    // Forward+/cluster: directional lights beyond the main one
                    #if defined(USE_CLUSTER_LIGHT_LOOP) || defined(USE_FORWARD_PLUS)
                    for (uint dirIndex = 0; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
                    {
                        Light dirLight = GetAdditionalLight(dirIndex, IN.positionWS, shadowMask);
                        color += CelAdditionalLight(dirLight, normalWS, albedo, n);
                    }
                    #endif

                    // Point and spot lights
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light addLight = GetAdditionalLight(lightIndex, IN.positionWS, shadowMask);
                        color += CelAdditionalLight(addLight, normalWS, albedo, n);
                    LIGHT_LOOP_END
                #endif

                // --- Rim light (toggle) ---
                #if defined(_RIM_ON)
                    float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower);
                    float rimMask = smoothstep(0.5, 0.52, fresnel);
                    float litSide = lerp(1.0, saturate(dot(normalWS, mainLight.direction)), 0.5);
                    color += rimMask * litSide * _RimColor.rgb;
                #endif

                // --- Emission ---
                color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb
                         * _EmissionColor.rgb;

                return half4(color, 1);
            }
            ENDHLSL
        }

        // Shadow casting and depth passes borrowed from URP Lit
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }

    Fallback "Universal Render Pipeline/Lit"
}