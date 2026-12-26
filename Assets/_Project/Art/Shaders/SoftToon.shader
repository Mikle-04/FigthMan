// Путь мастера — мягкий тун (этап 10Е): 2–3 мягкие ступени света вместо жёсткого «мультяшного» перехода,
// без жирного контура. Принимает тени URP (каскады, мягкие), атмосферный свет неба (SH), лёгкий блик, тонкий
// ободок по силуэту для читаемости с боевой камеры. Имена свойств — как у URP Lit (_BaseMap, _BaseColor, _Cutoff,
// _AlphaClip, _Cull, _Smoothness): материал переводится сменой шейдера, текстуры и цвета сохраняются.
Shader "PutMastera/SoftToon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Текстура", 2D) = "white" {}
        [MainColor] _BaseColor ("Цвет", Color) = (1, 1, 1, 1)
        _Smoothness ("Гладкость (блик)", Range(0, 1)) = 0.3

        [Header(Light steps)]
        _ShadowTint ("Тень: оттенок", Color) = (0.62, 0.58, 0.66, 1)
        _MidTint ("Полутень: оттенок", Color) = (0.86, 0.82, 0.82, 1)
        _Step1 ("Порог полутени", Range(-1, 1)) = 0.02
        _Step2 ("Порог света", Range(-1, 1)) = 0.42
        _StepSoftness ("Мягкость ступеней", Range(0.001, 0.5)) = 0.12
        _AmbientStrength ("Свет неба", Range(0, 2)) = 1

        [Header(Highlight and rim)]
        _SpecStrength ("Блик", Range(0, 1)) = 0.15
        _RimColor ("Ободок: цвет", Color) = (1, 0.96, 0.9, 1)
        _RimStrength ("Ободок: сила", Range(0, 1)) = 0.18
        _RimPower ("Ободок: ширина", Range(0.5, 8)) = 3.5

        [Header(Alpha)]
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha clip (волосы, ресницы, глаза)", Float) = 0
        _Cutoff ("Порог альфы", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Отсечение сторон", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Smoothness;
            half4 _ShadowTint;
            half4 _MidTint;
            half _Step1;
            half _Step2;
            half _StepSoftness;
            half _AmbientStrength;
            half _SpecStrength;
            half4 _RimColor;
            half _RimStrength;
            half _RimPower;
            half _Cutoff;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        half4 SampleBase(float2 uv)
        {
            half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
            #if defined(_ALPHATEST_ON)
                clip(c.a - _Cutoff);
            #endif
            return c;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fog = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            // Мягкие ступени: тень → полутень → свет, переходы шириной _StepSoftness.
            half3 Ramp(half shade)
            {
                half r1 = smoothstep(_Step1 - _StepSoftness, _Step1 + _StepSoftness, shade);
                half r2 = smoothstep(_Step2 - _StepSoftness, _Step2 + _StepSoftness, shade);
                half3 band = lerp(_ShadowTint.rgb, _MidTint.rgb, r1);
                return lerp(band, half3(1, 1, 1), r2);
            }

            half3 Shade(Light light, half3 albedo, half3 normalWS, half3 viewWS, out half lit)
            {
                half ndotl = dot(normalWS, light.direction);
                half atten = light.shadowAttenuation * light.distanceAttenuation;
                // Тень от предметов опускает освещённость «в тень», не обрезая форму.
                half shade = lerp(min(ndotl, _Step1 - _StepSoftness), ndotl, atten);
                lit = smoothstep(_Step2 - _StepSoftness, _Step2 + _StepSoftness, shade);
                half3 halfDir = SafeNormalize(light.direction + viewWS);
                half spec = smoothstep(0.55, 0.62, pow(saturate(dot(normalWS, halfDir)), exp2(_Smoothness * 9 + 2))) * _SpecStrength * lit;
                return (albedo * Ramp(shade) + spec) * light.color;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 baseColor = SampleBase(input.uv);
                half3 normalWS = normalize(input.normalWS) * (facing < 0 ? -1 : 1);
                half3 viewWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));
                half lit;
                half3 color = Shade(mainLight, baseColor.rgb, normalWS, viewWS, lit);

                #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    #if USE_FORWARD_PLUS || USE_CLUSTER_LIGHT_LOOP
                        InputData inputData = (InputData)0;
                        inputData.positionWS = input.positionWS;
                        inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    #endif
                    LIGHT_LOOP_BEGIN(count)
                        Light extra = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                        half extraLit;
                        color += Shade(extra, baseColor.rgb, normalWS, viewWS, extraLit) * 0.6;
                    LIGHT_LOOP_END
                #endif

                // Свет неба (сферические гармоники URP) и ободок по силуэту — со стороны света сильнее.
                color += baseColor.rgb * SampleSH(normalWS) * _AmbientStrength * 0.6;
                half rim = pow(saturate(1 - dot(normalWS, viewWS)), _RimPower) * _RimStrength * (0.35 + 0.65 * lit);
                color += _RimColor.rgb * rim * mainLight.color;

                color = MixFog(color, input.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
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
                o.positionCS = positionCS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                SampleBase(input.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                SampleBase(input.uv);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                SampleBase(input.uv);
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
