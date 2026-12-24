// FurBrush alpha fur cards for the Built-in Render Pipeline. Same cards and material properties
// as the URP/HDRP variants - only the pass structure differs, because Built-in shades one light
// per pass instead of looping over them.
Shader "Realistic Farm Animals Goat Demo/Fur/Fur Card Built-in"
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
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        LOD 300

        // ------------------------------------------------------------------
        // Built-in shades one light per pass: main directional (plus ambient, fog and the
        // environment probe) here, one punctual light per ForwardAdd below.
        Pass
        {
            Name "ForwardBase"
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CardVert
            #pragma fragment CardFrag

            #pragma shader_feature_local _ALPHATEX
            #pragma shader_feature_local _ALPHALUM
            #pragma shader_feature_local _SMOOTHNESSMAP
            #pragma shader_feature_local _ROUGHNESS_INPUT

            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            // Cards are never lightmapped and have no vertex-light path - same variant diet the
            // URP shader takes.
            #pragma skip_variants LIGHTMAP_ON DIRLIGHTMAP_COMBINED DYNAMICLIGHTMAP_ON LIGHTMAP_SHADOW_MIXING SHADOWS_SHADOWMASK VERTEXLIGHT_ON

            #define FURBRUSH_BIRP_COMPAT
            #define FURBRUSH_FORWARD_LIGHTING
            #include "FurCard.hlsl"
            ENDHLSL
        }

        // ------------------------------------------------------------------
        Pass
        {
            Name "ForwardAdd"
            Tags { "LightMode"="ForwardAdd" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One One

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CardVert
            #pragma fragment CardFrag

            #pragma shader_feature_local _ALPHATEX
            #pragma shader_feature_local _ALPHALUM
            #pragma shader_feature_local _SMOOTHNESSMAP
            #pragma shader_feature_local _ROUGHNESS_INPUT

            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_fog

            #define FURBRUSH_BIRP_COMPAT
            #define FURBRUSH_FORWARD_LIGHTING
            #include "FurCard.hlsl"
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // Built-in has no separate depth pass: this one also fills _CameraDepthTexture.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma shader_feature_local _ALPHATEX
            #pragma shader_feature_local _ALPHALUM
            #pragma multi_compile_shadowcaster

            #define FURBRUSH_BIRP_COMPAT
            #include "FurCard.hlsl"

            struct CardShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 controlUV  : TEXCOORD1;
                float3 lightVec   : TEXCOORD2;   // to the point light, for cube shadow depth
            };

            CardShadowVaryings ShadowVert(CardAttributes IN)
            {
                CardShadowVaryings o = (CardShadowVaryings)0;
                float3 posOS = CardScaleAndApplyCombAndGravity(IN.positionOS.xyz, IN.normalOS, IN.tangentOS, IN.uv1, IN.uv, IN.controlUV.xy, IN.baseUV);
                float3 positionWS = TransformObjectToWorld(posOS);
                float3 normalWS   = TransformObjectToWorldNormal(IN.normalOS);

                o.positionCS = FurBuiltInShadowCasterClipPos(positionWS, normalWS);
                o.uv         = IN.uv;
                o.controlUV  = IN.controlUV;
                o.lightVec   = positionWS - _LightPositionRange.xyz;
                return o;
            }

            float4 ShadowFrag(CardShadowVaryings IN) : SV_Target
            {
                CardClip(IN.uv, IN.controlUV, IN.positionCS);
                CardClipShadowOpacity(IN.controlUV);

                #if defined(SHADOWS_CUBE) && !defined(SHADOWS_CUBE_IN_DEPTH_TEX)
                    return UnityEncodeCubeShadowDepth((length(IN.lightVec) + unity_LightShadowBias.x) * _LightPositionRange.w);
                #else
                    return 0;
                #endif
            }
            ENDHLSL
        }
    }

    FallBack "Diffuse"
}
