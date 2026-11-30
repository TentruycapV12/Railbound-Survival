Shader "Railbound/UI_LiquidWave"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}

        [Header(Palette)]
        _Color ("Liquid Body Color", Color) = (0.541, 0.043, 0.125, 1)         // #8A0B20 Deep Blood Crimson
        _SurfaceColor ("Surface Meniscus / Foam", Color) = (0.835, 0.388, 0.486, 1) // #D5637C Rose Meniscus
        _BackWaveColor ("Back Wave Color", Color) = (0.275, 0.016, 0.063, 1)   // #460410 Dark Venous Back Wave

        [Header(Liquid Wave Settings)]
        _FillAmount ("Fill Amount", Range(0, 1)) = 0.68
        _WaveAmplitude ("Wave Amplitude", Range(0, 0.15)) = 0.032
        _WaveFrequency ("Wave Frequency", Range(1, 24)) = 6.5
        _WaveSpeed ("Wave Speed", Range(0, 12)) = 2.8
        _SurfaceThickness ("Surface Highlight Thickness", Range(0.0, 0.1)) = 0.032

        [Header(Inertia Wobble)]
        _Wobble ("Wobble Tilt", Range(-0.35, 0.35)) = 0.0

        [Header(Bio Horror Depth and Shimmer)]
        _DepthDarkening ("Bottom Depth Darkening", Range(0, 0.85)) = 0.42
        _InnerGlow ("Surface Subsurface Glow", Range(0, 1)) = 0.25

        // Required Unity UI Stencil & Masking properties
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "UI_LiquidWave"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                half4 color        : COLOR;
                float2 uv          : TEXCOORD0;
                float4 worldPos    : TEXCOORD1;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // Set automatically by CanvasRenderer for RectMask2D and alpha-only sprites
            float4 _ClipRect;
            float4 _TextureSampleAdd;
            float _UIMaskSoftnessX;
            float _UIMaskSoftnessY;

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _SurfaceColor;
                half4 _BackWaveColor;
                float _FillAmount;
                float _WaveAmplitude;
                float _WaveFrequency;
                float _WaveSpeed;
                float _SurfaceThickness;
                float _Wobble;
                float _DepthDarkening;
                float _InnerGlow;
                float _UseUIAlphaClip;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.worldPos = IN.positionOS;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) + (half4)_TextureSampleAdd;
                float2 uv = IN.uv;

                // Flatten waves smoothly near empty (0) and full (1) to avoid edge artifacts
                float fill = saturate(_FillAmount);
                float edgeDamp = sin(fill * PI);
                float amp = _WaveAmplitude * edgeDamp;

                // Inertial liquid tilt driven by LiquidWobbleDriver
                float tilt = (uv.x - 0.5) * _Wobble * edgeDamp;

                // Front wave (primary sine + subtle harmonic for organic bio-fluid motion)
                float t = _Time.y * _WaveSpeed;
                float frontWave = (sin(uv.x * _WaveFrequency + t) * 0.78
                                + sin(uv.x * (_WaveFrequency * 1.9) - t * 1.35) * 0.22) * amp;
                float frontLevel = fill + frontWave + tilt;

                // Counter-phase back wave for 2.5D parallax depth inside glass vessel
                float backWave = (sin(uv.x * (_WaveFrequency * 1.22) - t * 0.85 + 1.57) * 0.82
                               + sin(uv.x * (_WaveFrequency * 0.7) + t * 0.65) * 0.18) * (amp * 0.85);
                float backLevel = fill + backWave - tilt * 0.55;

                // Screen-space derivative anti-aliasing for crisp meniscus at any Canvas scale
                float aa = max(fwidth(uv.y) * 1.5, 0.0025);

                float frontMask = 1.0 - smoothstep(frontLevel - aa, frontLevel + aa, uv.y);
                float backMask  = 1.0 - smoothstep(backLevel - aa, backLevel + aa, uv.y);

                // Meniscus / glowing foam ribbon clinging just below the front wave crest
                float surfaceBottom = frontLevel - _SurfaceThickness;
                float surfaceBand = smoothstep(surfaceBottom - aa, surfaceBottom + aa, uv.y) * frontMask;

                // Depth gradient: darker toward bottom of vessel, softly luminous near surface & center
                float heightRatio = saturate(uv.y / max(frontLevel, 0.001));
                float radialCenter = 1.0 - saturate(abs(uv.x - 0.5) * 1.6);
                half depthShade = (half)lerp(1.0 - _DepthDarkening, 1.0, heightRatio);
                half glowBoost = (half)(_InnerGlow * pow(heightRatio, 2.2) * (0.55 + 0.45 * radialCenter));

                half3 shadedBody = _Color.rgb * depthShade + _SurfaceColor.rgb * glowBoost;
                half3 frontRgb = lerp(shadedBody, _SurfaceColor.rgb, (half)surfaceBand);

                // Back wave sits darker behind the front wave; blend front over back
                half3 backRgb = _BackWaveColor.rgb * (half)lerp(0.75, 1.0, heightRatio);
                half3 finalRgb = lerp(backRgb, frontRgb, (half)frontMask);

                // Combine liquid alpha with sprite shape alpha and vertex/CanvasGroup color
                float liquidAlpha = max(frontMask, backMask);
                half4 col;
                col.rgb = finalRgb * texCol.rgb * IN.color.rgb;
                col.a = (half)liquidAlpha * texCol.a * _Color.a * IN.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                    float2 clipInside = step(_ClipRect.xy, IN.worldPos.xy) * step(IN.worldPos.xy, _ClipRect.zw);
                    col.a *= (half)(clipInside.x * clipInside.y);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                    clip(col.a - 0.001);
                #endif

                return col;
            }
            ENDHLSL
        }
    }
}
