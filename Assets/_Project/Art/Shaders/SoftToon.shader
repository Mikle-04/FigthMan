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

        [Normal] _BumpMap ("Карта нормалей", 2D) = "bump" {}
        _BumpScale ("Сила рельефа", Range(0, 2)) = 1
        [Toggle(_TRIPLANAR)] _Triplanar ("Мировая проекция (окружение без развёртки)", Float) = 0
        _TriplanarScale ("Повторов текстуры на метр", Range(0.05, 4)) = 0.5
        [Toggle(_DETAIL)] _Detail ("Рельеф сверху (грабли по песку)", Float) = 0
        [Normal] _DetailBumpMap ("Рельеф сверху: нормали", 2D) = "bump" {}
        _DetailBumpScale ("Рельеф сверху: сила", Range(0, 3)) = 1
        _DetailScale ("Рельеф сверху: повторов на метр", Range(0.1, 8)) = 2

        [Header(Wind and variation)]
        [Toggle(_WIND)] _Wind ("Ветер (ветви, листва, трава)", Float) = 0
        _WindStrength ("Ветер: размах, м", Range(0, 0.5)) = 0.08
        _WindSpeed ("Ветер: скорость", Range(0, 4)) = 1.2
        _WindFlutter ("Ветер: дрожь листьев, м", Range(0, 0.1)) = 0.015
        _WindHeight ("Ветер: высота полного размаха, м", Range(0.1, 10)) = 4
        [Enum(Tree,0,Grass,1)] _WindMode ("Ветер: режим (дерево — по высоте, трава — по развёртке)", Float) = 0
        [Toggle(_MACRO)] _Macro ("Крупные вариации цвета и износ", Float) = 0
        [NoScaleOffset] _MacroMap ("Маска вариаций", 2D) = "gray" {}
        _MacroScale ("Маска: повторов на метр", Range(0.01, 1)) = 0.08
        _MacroStrength ("Маска: сила", Range(0, 1)) = 0.3
        _EnvReflection ("Отражение неба (по краям)", Range(0, 1)) = 0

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
        [Toggle(_FOLIAGE)] _Foliage ("Листва (нормали кроны, без разворота на изнанке)", Float) = 0
        [Toggle(_VERTEX_AO)] _VertexAO ("Затенение кроны из цвета вершин", Float) = 0
        [Toggle(_ALPHA_TO_MASK)] _AlphaToMaskOn ("Сглаживание краёв (alpha-to-coverage, нужен MSAA)", Float) = 0
        [HideInInspector] _AlphaToMask ("", Float) = 0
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
            float4 _BumpMap_ST;
            half _BumpScale;
            float _TriplanarScale;
            half _DetailBumpScale;
            float _DetailScale;
            half _WindStrength;
            half _WindSpeed;
            half _WindFlutter;
            half _WindHeight;
            half _WindMode;
            float _MacroScale;
            half _MacroStrength;
            half _EnvReflection;
        CBUFFER_END

        // Общий множитель ветра (0 — выключен), задаёт компонент ArenaAtmosphere.
        float _PM_WindGlobal;

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        SAMPLER(sampler_BumpMap);
        TEXTURE2D(_DetailBumpMap);
        SAMPLER(sampler_DetailBumpMap);
        TEXTURE2D(_MacroMap);
        SAMPLER(sampler_MacroMap);

        // Ветер: покачивание по порывам и мелкая дрожь листьев. Дерево — размах растёт с высотой над основанием модели,
        // трава — по развёртке (верх травинки качается, низ стоит). Одинаково во всех проходах — тени качаются вместе.
        float3 ApplyWind(float3 positionWS, float2 uv)
        {
            #if defined(_WIND)
                float3 origin = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float weight = _WindMode > 0.5 ? uv.y : saturate((positionWS.y - origin.y) / _WindHeight);
                weight *= weight * _PM_WindGlobal;
                float t = _Time.y * _WindSpeed;
                float phase = dot(positionWS.xz, float2(0.11, 0.07)) + dot(origin.xz, float2(0.37, 0.23));
                float gust = sin(t + phase) * 0.6 + sin(t * 0.37 + phase * 1.7) * 0.4;
                float flutter = sin(t * 4.1 + dot(positionWS, float3(3.1, 2.3, 2.7))) * _WindFlutter;
                positionWS.xz += normalize(float2(1, 0.35)) * (gust * 0.7 + 0.3) * _WindStrength * weight;
                positionWS += float3(flutter, flutter * 0.6, flutter * 0.8) * weight;
            #endif
            return positionWS;
        }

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
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_vertex _WIND
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _TRIPLANAR
            #pragma shader_feature_local _DETAIL
            #pragma shader_feature_local _FOLIAGE
            #pragma shader_feature_local_fragment _MACRO
            #pragma shader_feature_local _VERTEX_AO
            #pragma shader_feature_local _ALPHA_TO_MASK
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
                float4 tangentWS : TEXCOORD4;
                half4 color : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.positionWS = positionWS;
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.normalWS = nrm.normalWS;
                o.tangentWS = float4(nrm.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.color = input.color;
                return o;
            }

            // Мировая проекция с трёх сторон: стены-ящики и процедурные модели без развёртки не растягивают текстуру.
            // Нормали — смешивание «whiteout» (рельеф каждой проекции поверх нормали поверхности).
            void Triplanar(float3 positionWS, half3 n, out half4 albedo, out half3 normalWS)
            {
                half3 w = pow(abs(n), 4);
                w /= (w.x + w.y + w.z);
                float3 p = positionWS * _TriplanarScale;
                float2 uvX = p.zy, uvY = p.xz, uvZ = p.xy;
                albedo = (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX) * w.x
                        + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY) * w.y
                        + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ) * w.z) * _BaseColor;
                #if defined(_NORMALMAP)
                    half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), _BumpScale);
                    half3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), _BumpScale);
                    half3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), _BumpScale);
                    #if defined(_DETAIL)
                        // Деталь только на верхней проекции (песок), в мировых метрах, независимо от основной фактуры.
                        half3 d = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailBumpMap, sampler_DetailBumpMap, positionWS.xz * _DetailScale), _DetailBumpScale);
                        tY = half3(tY.xy + d.xy, tY.z * d.z);
                    #endif
                    tX = half3(tX.xy + n.zy, abs(tX.z) * n.x);
                    tY = half3(tY.xy + n.xz, abs(tY.z) * n.y);
                    tZ = half3(tZ.xy + n.xy, abs(tZ.z) * n.z);
                    normalWS = normalize(tX.zyx * w.x + tY.xzy * w.y + tZ.xyz * w.z);
                #else
                    normalWS = n;
                #endif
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
                #if defined(_FOLIAGE)
                    half3 geomNormal = normalize(input.normalWS); // нормаль кроны одинакова с обеих сторон карточки
                #else
                    half3 geomNormal = normalize(input.normalWS) * (facing < 0 ? -1 : 1);
                #endif
                half4 baseColor;
                half3 normalWS;
                #if defined(_TRIPLANAR)
                    Triplanar(input.positionWS, geomNormal, baseColor, normalWS);
                #else
                    #if defined(_ALPHA_TO_MASK) && defined(_ALPHATEST_ON)
                        // Край листа — по покрытию MSAA: альфа «заостряется» до ширины пикселя вместо жёсткого отсечения.
                        baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                        baseColor.a = saturate((baseColor.a - _Cutoff) / max(fwidth(baseColor.a), 0.0001) + 0.5);
                    #else
                        baseColor = SampleBase(input.uv);
                    #endif
                    normalWS = geomNormal;
                    #if defined(_NORMALMAP)
                        half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                        half3 bitangent = input.tangentWS.w * cross(geomNormal, input.tangentWS.xyz);
                        normalWS = normalize(mul(tn, half3x3(input.tangentWS.xyz, bitangent, geomNormal)));
                    #endif
                #endif
                half3 viewWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                #if defined(_VERTEX_AO)
                    baseColor.rgb *= input.color.rgb; // самозатенение кроны (к центру и снизу темнее)
                #endif
                half variation = 1;
                #if defined(_MACRO)
                    // Крупные пятна цвета и «износ» (мировая проекция с трёх сторон): плитка, камень, дерево не повторяются узором,
                    // блик меняется вместе с цветом — поверхность не выглядит пластиковой.
                    half3 mw = pow(abs(geomNormal), 4);
                    mw /= (mw.x + mw.y + mw.z);
                    float3 mp = input.positionWS * _MacroScale;
                    half macro = SAMPLE_TEXTURE2D(_MacroMap, sampler_MacroMap, mp.zy).r * mw.x
                               + SAMPLE_TEXTURE2D(_MacroMap, sampler_MacroMap, mp.xz).r * mw.y
                               + SAMPLE_TEXTURE2D(_MacroMap, sampler_MacroMap, mp.xy).r * mw.z;
                    baseColor.rgb *= lerp(1, 0.62 + 0.76 * macro, _MacroStrength);
                    variation = lerp(1, 0.3 + 1.4 * macro, _MacroStrength);
                #endif
                #if defined(_FOLIAGE) && defined(_ALPHA_TO_MASK) && defined(_ALPHATEST_ON)
                    // Нормаль кроны подменена, поэтому плоскость карточки — из производных позиции.
                    // Карточка, повёрнутая к камере ребром, плавно исчезает: нет острых полос-«лезвий».
                    float3 cardNormal = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                    baseColor.a *= smoothstep(0.12, 0.38, abs(dot(cardNormal, viewWS)));
                #endif

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));
                half indirectAO = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    // Мягкое затенение в углах и под предметами (SSAO рендерера URP).
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
                    mainLight.color *= ao.directAmbientOcclusion;
                    indirectAO = ao.indirectAmbientOcclusion;
                #endif
                half lit;
                half3 color = Shade(mainLight, baseColor.rgb, normalWS, viewWS, lit) * lerp(1, variation, 0.15);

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
                color += baseColor.rgb * SampleSH(normalWS) * _AmbientStrength * 0.6 * indirectAO;
                // Отражение неба по краям (Френель): материалы и бойцы «сидят» в окружении.
                half fresnel = pow(1 - saturate(dot(normalWS, viewWS)), 4);
                half3 envColor = GlossyEnvironmentReflection(reflect(-viewWS, normalWS), 1 - _Smoothness, indirectAO);
                color += envColor * _EnvReflection * (0.2 + 0.8 * fresnel) * variation;
                half rim = pow(saturate(1 - dot(geomNormal, viewWS)), _RimPower) * _RimStrength * (0.35 + 0.65 * lit);
                color += _RimColor.rgb * rim * mainLight.color;

                color = MixFog(color, input.fog);
                #if defined(_ALPHA_TO_MASK) && defined(_ALPHATEST_ON)
                    return half4(color, baseColor.a);
                #else
                    return half4(color, 1);
                #endif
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
            #pragma shader_feature_local_vertex _WIND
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
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv);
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
            #pragma shader_feature_local_vertex _WIND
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
                o.positionCS = TransformWorldToHClip(ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv));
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
            #pragma shader_feature_local_vertex _WIND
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
                o.positionCS = TransformWorldToHClip(ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv));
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
