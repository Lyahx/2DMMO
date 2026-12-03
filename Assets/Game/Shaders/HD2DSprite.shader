Shader "HD2D/Sprite"
{
    Properties
    {
        [MainTexture] _MainTex ("Sprite Texture", 2D) = "white" {}
        [MainColor] _Color ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        // Hit flash (SpriteFlash drives these per renderer): the lit colour is pushed toward _FlashColor.
        _FlashColor ("Flash Color", Color) = (1, 1, 1, 1)
        _FlashAmount ("Flash Amount", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }

        // Pixel art is cut out, never blended, so it writes depth and receives/casts shadows like geometry.
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        // Identical in every pass so the SRP Batcher accepts the shader.
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Color;
            half _Cutoff;
            half4 _FlashColor;
            half _FlashAmount;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            half4 color       : COLOR;
            float2 uv         : TEXCOORD0;
        };

        // SpriteRenderer flipX/flipY arrive in unity_SpriteProps.xy; the shader has to apply them.
        float3 FlipSprite(float3 positionOS)
        {
            return float3(positionOS.xy * unity_SpriteProps.xy, positionOS.z);
        }

        // Sprite meshes carry no normals, so the shadow pass treats the sprite as a flat card facing local -Z.
        float3 SpriteNormalWS()
        {
            return TransformObjectToWorldNormal(float3(0, 0, -1));
        }

        half4 SampleSprite(float2 uv, half4 tint)
        {
            return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * tint;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4 color       : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertex = GetVertexPositionInputs(FlipSprite(input.positionOS));
                output.positionCS = vertex.positionCS;
                output.positionWS = vertex.positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _Color * unity_SpriteColor;
                return output;
            }

            half3 Diffuse(Light light, half3 normalWS)
            {
                return LightingLambert(light.color * (light.distanceAttenuation * light.shadowAttenuation), light.direction, normalWS);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 albedo = SampleSprite(input.uv, input.color);
                clip(albedo.a - _Cutoff);

                // The light loop macros read these two fields by name.
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                // World up, not the card normal: the card normal turns with the camera yaw, so the sun would
                // light the sprite differently at each of the four yaws. Up gives the same N.L as the ground.
                half3 normalWS = half3(0, 1, 0);
                half4 shadowMask = CalculateShadowMask(inputData);

                half3 light = SampleSH(normalWS);
                light += Diffuse(GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, shadowMask), normalWS);

                #if defined(_ADDITIONAL_LIGHTS)
                    #if USE_CLUSTER_LIGHT_LOOP
                    // Forward+ keeps directional extra lights outside the cluster list.
                    [loop] for (uint i = 0; i < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); i++)
                        light += Diffuse(GetAdditionalLight(i, input.positionWS, shadowMask), normalWS);
                    #endif

                    // uint on purpose: the plain loop macro compares a uint against the count (signed/unsigned warning otherwise).
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        light += Diffuse(GetAdditionalLight(lightIndex, input.positionWS, shadowMask), normalWS);
                    LIGHT_LOOP_END
                #endif

                // After the light on purpose: a flash reads as unlit white (or any colour), in the dark too.
                return half4(lerp(albedo.rgb * light, _FlashColor.rgb, _FlashAmount), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // Set by URP for every shadow draw (ShadowUtils.SetupShadowCasterConstantBuffer).
            float3 _LightDirection;
            float3 _LightPosition;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(FlipSprite(input.positionOS));
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                // The card is two-sided: bias along the face that looks at the light. With the sun behind the card the
                // inset normal bias would push the caster toward the light and the sprite would shadow itself.
                float3 normalWS = SpriteNormalWS();
                if (dot(normalWS, lightDirectionWS) < 0) normalWS = -normalWS;
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _Color * unity_SpriteColor;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(SampleSprite(input.uv, input.color).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(FlipSprite(input.positionOS));
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _Color * unity_SpriteColor;
                return output;
            }

            half Frag(Varyings input) : SV_Target
            {
                clip(SampleSprite(input.uv, input.color).a - _Cutoff);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // SSAO (DepthNormals source) swaps the depth prepass for this one; without it sprites vanish from the camera depth.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(FlipSprite(input.positionOS));
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _Color * unity_SpriteColor;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(SampleSprite(input.uv, input.color).a - _Cutoff);
                float3 normalWS = float3(0, 1, 0); // world up, the same normal the lit pass uses
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(normalWS) * 0.5 + 0.5)), 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
}
