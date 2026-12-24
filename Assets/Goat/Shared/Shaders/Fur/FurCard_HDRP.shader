Shader "Realistic Farm Animals Goat Demo/Fur/Fur Card HDRP"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base / Albedo (inherited)", 2D) = "white" {}
        [MainColor]   _BaseColor ("Base Color", Color) = (1,1,1,1)
        [Toggle(_SMOOTHNESSMAP)] _UseSmoothnessMap ("Use Smoothness Map", Float) = 0
        _SmoothnessMap ("Smoothness / Roughness", 2D) = "white" {}
        [Toggle(_ROUGHNESS_INPUT)] _RoughnessInput ("Map is Roughness", Float) = 0
        _SmoothnessChannel ("Smoothness Channel (0R 1G 2B 3A)", Float) = 3
        [Toggle(_ALPHATEX)] _UseAlphaTex ("Use Alpha Texture", Float) = 0
        [Toggle(_ALPHALUM)] _AlphaFromLuminance ("Alpha from Grayscale (Luminance)", Float) = 1
        _FurAlpha ("Fur Alpha (strands)", 2D) = "white" {}
        [Toggle] _AlphaFlipY ("Flip Alpha Vertically", Float) = 1
        _AlphaMipBias ("Alpha Mip Bias", Range(-3,0)) = -2
        _AlphaShading ("Alpha Detail Shading", Range(0,1)) = 0.15
        [HideInInspector] _FurBrushFeatherSetup ("FurBrush Feather Setup", Float) = 0

        _RootColor ("Root Shade", Color) = (1,1,1,1)
        _TipColor ("Tip Shade", Color) = (1,1,1,1)
        _AlbedoInfluence ("Albedo Influence", Range(0,1)) = 1
        _RootAO ("Root AO", Range(0,2)) = 0.5

        _Smoothness ("Smoothness", Range(0,1)) = 0.469
        _AnisoSpecular ("Aniso Specular", Range(0,2)) = 0.062
        _PigmentedSpecular ("Pigment absorption", Range(0,1)) = 0
        _Rim ("Rim / Transmission", Range(0,1)) = 0.495
        _DiffuseWrap ("Diffuse Wrap (1 = fur look, 0 = match Lit)", Range(0,1)) = 1
        _ShadowOpacity ("Fur Cast Shadow Opacity", Range(0,1)) = 0.45

        _CardStrands ("Strands per Card", Range(1,40)) = 12
        _Thinness ("Tip Thinness", Range(0,1)) = 0.6
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.35
        _AlphaDither ("Alpha Dither Strength", Range(0,1)) = 0.5

        _ColorVar ("Color Variation", Range(0,1)) = 0.25

        _FurControlMap ("Control Map (R:len, G:mask, B:comb)", 2D) = "white" {}
        _CombStrength ("Card Comb Response", Range(0,5)) = 2.19
        _CombSurfaceAdherence ("Card Lay Flatness", Range(0,1)) = 1.0
        _CombTipBend ("Card Bend", Range(0,1)) = 0.5
        _CombJitter ("Micro Flow Noise", Range(0,0.35)) = 0.0
        [Toggle] _CurlEnabled ("Curly", Float) = 1
        _Curl ("Curl / Wave", Range(0,1)) = 0
        _CurlAmountRandomness ("Curl Amount Randomness", Range(0,1)) = 0
        [Enum(Horizontal,0,Vertical,1)] _CurlDirection ("Curl Direction", Float) = 0
        _CurlFrequency ("Curl Frequency", Range(0,6)) = 2
        _CurlFrequencyRandomness ("Curl Frequency Randomness", Range(0,1)) = 0
        _CurlShape ("Curl Shape (Wavy to Curly)", Range(0,1)) = 1
        _CurlShapeRandomness ("Curl Shape Randomness", Range(0,1)) = 0
        [HideInInspector] _CardSegments ("Card Bend Segments (written by FurCardSet)", Float) = 1
        _Gravity ("Gravity", Vector) = (0,-1,0,0)
        _GravityStrength ("Gravity Strength", Range(0,1)) = 0.0
        [HideInInspector] _DynamicMotion ("Dynamic Motion (runtime)", Vector) = (0,0,0,0)
        [HideInInspector] _Wind ("Wind (runtime)", Vector) = (0,0,0,0)
        _MaxLength ("Max Length", Float) = 0.1
        _LengthScale ("Length Scale", Float) = 1
        _WoolCardWidth ("Wool Width Scale", Range(0.1, 2)) = 1
        [HideInInspector] _CardOffsetScale ("Card Skinning Offset Scale", Float) = 1
        _AlbedoProjection ("Albedo Projection", Float) = 1
        _HasControlMap ("Has Control Map", Float) = 0
        _FurWidthMap("Width Map", 2D) = "white" {}
        _HasWidthMap("Has Width Map", Float) = 0
    }

    SubShader
    {
        PackageRequirements { "com.unity.render-pipelines.high-definition" }
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="HDRenderPipeline" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="ForwardOnly" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex CardVert
            #pragma fragment CardFrag

            #pragma shader_feature_local _ALPHATEX
            #pragma shader_feature_local _ALPHALUM
            #pragma shader_feature_local _SMOOTHNESSMAP
            #pragma shader_feature_local _ROUGHNESS_INPUT
            // Match HDRP's native forward-pass shadow quality variants. Direct lights are read
            // from HDRP's global light buffers, so URP's _ADDITIONAL_LIGHTS keywords do not apply.
            #if UNITY_VERSION >= 600000
                #pragma multi_compile_fragment PUNCTUAL_SHADOW_LOW PUNCTUAL_SHADOW_MEDIUM PUNCTUAL_SHADOW_HIGH
                #pragma multi_compile_fragment DIRECTIONAL_SHADOW_LOW DIRECTIONAL_SHADOW_MEDIUM DIRECTIONAL_SHADOW_HIGH
            #else
                #pragma multi_compile_fragment SHADOW_LOW SHADOW_MEDIUM SHADOW_HIGH
            #endif
            #pragma multi_compile_fragment AREA_SHADOW_MEDIUM AREA_SHADOW_HIGH
            #pragma multi_compile_fog

            #define FURBRUSH_FORWARD_LIGHTING
            #define FURBRUSH_HDRP_COMPAT
            #define FURBRUSH_HDRP_AVAILABLE
            #include "FurCard.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma shader_feature_local _ALPHATEX
            #pragma shader_feature_local _ALPHALUM
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #define FURBRUSH_HDRP_COMPAT
            #define FURBRUSH_HDRP_AVAILABLE
            #include "FurCard.hlsl"
#ifdef FURBRUSH_URP_NATIVE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#endif

            float3 _LightDirection;
            float3 _LightPosition;

            CardDepthVaryings ShadowVert(CardAttributes IN)
            {
                CardDepthVaryings o = (CardDepthVaryings)0;
                float3 posOS = CardScaleAndApplyCombAndGravity(IN.positionOS.xyz, IN.normalOS, IN.tangentOS, IN.uv1, IN.uv, IN.controlUV.xy, IN.baseUV);
                float3 positionWS = TransformObjectToWorld(posOS);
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
                o.positionCS = positionCS;
                o.uv = IN.uv;
                o.normalWS = normalWS;
                o.controlUV = IN.controlUV;
                return o;
            }

            half4 ShadowFrag(CardDepthVaryings IN) : SV_Target { CardClip(IN.uv, IN.controlUV, IN.positionCS); CardClipShadowOpacity(IN.controlUV); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthForwardOnly"
            Tags { "LightMode"="DepthForwardOnly" }
            Cull Off
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma shader_feature_local _ALPHATEX
            #pragma shader_feature_local _ALPHALUM

            #define FURBRUSH_HDRP_COMPAT
            #define FURBRUSH_HDRP_AVAILABLE
            #include "FurCard.hlsl"

            CardDepthVaryings DepthVert(CardAttributes IN)
            {
                CardDepthVaryings o = (CardDepthVaryings)0;
                float3 posOS = CardScaleAndApplyCombAndGravity(IN.positionOS.xyz, IN.normalOS, IN.tangentOS, IN.uv1, IN.uv, IN.controlUV.xy, IN.baseUV);
                float3 positionWS = TransformObjectToWorld(posOS);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = IN.uv;
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.controlUV = IN.controlUV;
                return o;
            }

            half4 DepthFrag(CardDepthVaryings IN) : SV_Target { CardClip(IN.uv, IN.controlUV, IN.positionCS); return 0; }
            ENDHLSL
        }

        // Editor selection outline mask — see FurShell_HDRP: the outline system needs a clip
        // WITHOUT the alpha dither, or every stipple hole reads as a mask edge and the whole
        // coat speckles while selected.
        Pass
        {
            Name "SceneSelectionPass"
            Tags { "LightMode"="SceneSelectionPass" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex SelectionVert
            #pragma fragment SelectionFrag
            #pragma editor_sync_compilation
            #pragma shader_feature_local _ALPHATEX
            #pragma shader_feature_local _ALPHALUM

            #define FURBRUSH_HDRP_COMPAT
            #define FURBRUSH_HDRP_AVAILABLE
            #include "FurCard.hlsl"

            int _ObjectId;
            int _PassValue;

            CardDepthVaryings SelectionVert(CardAttributes IN)
            {
                CardDepthVaryings o = (CardDepthVaryings)0;
                float3 posOS = CardScaleAndApplyCombAndGravity(IN.positionOS.xyz, IN.normalOS, IN.tangentOS, IN.uv1, IN.uv, IN.controlUV.xy, IN.baseUV);
                float3 positionWS = TransformObjectToWorld(posOS);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = IN.uv;
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.controlUV = IN.controlUV;
                return o;
            }

            float4 SelectionFrag(CardDepthVaryings IN) : SV_Target
            {
                clip(CardAlpha(IN.uv, IN.controlUV) - _Cutoff);   // no dither — clean mask
                return float4(_ObjectId, _PassValue, 1.0, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma shader_feature_local _ALPHATEX
            #pragma shader_feature_local _ALPHALUM

            #define FURBRUSH_HDRP_COMPAT
            #define FURBRUSH_HDRP_AVAILABLE
            #include "FurCard.hlsl"

            CardDepthVaryings DepthNormalsVert(CardAttributes IN)
            {
                CardDepthVaryings o = (CardDepthVaryings)0;
                float3 posOS = CardScaleAndApplyCombAndGravity(IN.positionOS.xyz, IN.normalOS, IN.tangentOS, IN.uv1, IN.uv, IN.controlUV.xy, IN.baseUV);
                float3 positionWS = TransformObjectToWorld(posOS);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = IN.uv;
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.controlUV = IN.controlUV;
                return o;
            }

            half4 DepthNormalsFrag(CardDepthVaryings IN) : SV_Target
            {
                CardClip(IN.uv, IN.controlUV, IN.positionCS);
                return half4(normalize(IN.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
