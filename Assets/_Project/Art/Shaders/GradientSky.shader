// Путь мастера — стилизованное небо (этап 10Е): градиент от светлого тёплого горизонта к насыщенному синему зениту
// и мягкое свечение вокруг солнца. Без текстур; используется как RenderSettings.skybox.
Shader "PutMastera/GradientSky"
{
    Properties
    {
        _ZenithColor ("Зенит", Color) = (0.32, 0.55, 0.9, 1)
        _HorizonColor ("Горизонт", Color) = (0.86, 0.9, 0.95, 1)
        _GroundColor ("Ниже горизонта", Color) = (0.7, 0.72, 0.76, 1)
        _Exponent ("Высота градиента", Range(0.1, 4)) = 0.6
        _SunGlow ("Свечение солнца", Range(0, 2)) = 0.35
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half _Exponent;
                half _SunGlow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                half up = saturate(d.y);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, _Exponent));
                sky = d.y < 0 ? lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-d.y * 4)) : sky;
                Light sun = GetMainLight();
                half glow = pow(saturate(dot(d, sun.direction)), 24) * _SunGlow;
                return half4(sky + sun.color * glow, 1);
            }
            ENDHLSL
        }
    }
}
