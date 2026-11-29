// TecsupVerse - Triplanar Lit (URP 17)
// Proyecta las texturas en coordenadas de mundo desde los tres ejes. Así el tamaño del ladrillo
// o de la baldosa es el mismo en todas las piezas, sin importar su escala ni sus UV
// (las paredes del paquete usan un atlas y el techo es un cubo estirado).
// Iluminación: la misma función PBR del Lit de URP (sombras, luces adicionales, Forward+, SSAO, niebla).
//
// Pieza compartida entre salas: con "Dividir por plano" activo, del otro lado del plano se usa un
// segundo juego de texturas (también triplanar). Así un mismo piso puede verse distinto en dos cuartos.
Shader "TecsupVerse/TriplanarLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [Normal][NoScaleOffset] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Intensidad del relieve", Range(0, 2)) = 1
        [NoScaleOffset] _MaskMap("Máscara (R oclusión, G suavidad, B variación)", 2D) = "white" {}
        _TileSize("Unidades de mundo por repetición", Float) = 8
        _Offset("Desplazamiento en mundo (XYZ)", Vector) = (0, 0, 0, 0)
        _Smoothness("Suavidad (multiplicador)", Range(0, 2)) = 1
        _Metallic("Metálico", Range(0, 1)) = 0
        _OcclusionStrength("Oclusión", Range(0, 1)) = 1
        _BlendSharpness("Nitidez de la mezcla entre ejes", Range(1, 32)) = 12
        _MacroStrength("Variación macro (anti-repetición)", Range(0, 1)) = 0.3
        _MacroScale("Escala de la variación macro", Float) = 0.13

        [Header(Pieza compartida entre salas)]
        [Toggle(_SPLIT_SECOND)] _SplitSecond("Dividir por plano (del otro lado: segundo juego)", Float) = 0
        _ClipPlane("Plano (normal XYZ, distancia W): primer juego donde dot(n,p)+w >= 0", Vector) = (0, 0, -1, -187)
        _BaseMap2("2: Albedo", 2D) = "white" {}
        _BaseColor2("2: Color", Color) = (1, 1, 1, 1)
        [Normal][NoScaleOffset] _BumpMap2("2: Normal", 2D) = "bump" {}
        _BumpScale2("2: Intensidad del relieve", Range(0, 2)) = 1
        [NoScaleOffset] _MaskMap2("2: Máscara", 2D) = "white" {}
        _TileSize2("2: Unidades de mundo por repetición", Float) = 8
        _Offset2("2: Desplazamiento en mundo (XYZ)", Vector) = (0, 0, 0, 0)
        _Smoothness2("2: Suavidad (multiplicador)", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            float _TileSize;
            float4 _Offset;
            half _Smoothness;
            half _Metallic;
            half _OcclusionStrength;
            half _BlendSharpness;
            half _MacroStrength;
            float _MacroScale;
            float4 _ClipPlane;
            float4 _BaseMap2_ST;
            half4 _BaseColor2;
            half _BumpScale2;
            float _TileSize2;
            float4 _Offset2;
            half _Smoothness2;
        CBUFFER_END

        TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);   SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MaskMap);   SAMPLER(sampler_MaskMap);
        TEXTURE2D(_BaseMap2);  SAMPLER(sampler_BaseMap2);
        TEXTURE2D(_BumpMap2);  SAMPLER(sampler_BumpMap2);
        TEXTURE2D(_MaskMap2);  SAMPLER(sampler_MaskMap2);

        struct TriUV
        {
            float2 x, y, z;
            float3 w;
            float3 s;
        };

        TriUV ComputeTriUV(float3 positionWS, float3 normalWS, float tileSize, float3 offset, float scale)
        {
            TriUV t;
            float3 p = (positionWS + offset) / max(tileSize, 0.001) * scale;
            float3 w = pow(abs(normalWS), _BlendSharpness);
            t.w = w / max(w.x + w.y + w.z, 1e-5);
            t.s = normalWS >= 0 ? 1.0 : -1.0;
            t.x = float2(p.z * t.s.x, p.y);
            t.y = float2(p.x * t.s.y, p.z);
            t.z = float2(-p.x * t.s.z, p.y);
            return t;
        }

        half4 SampleTri(TEXTURE2D_PARAM(tex, samp), TriUV t)
        {
            return SAMPLE_TEXTURE2D(tex, samp, t.x) * t.w.x
                 + SAMPLE_TEXTURE2D(tex, samp, t.y) * t.w.y
                 + SAMPLE_TEXTURE2D(tex, samp, t.z) * t.w.z;
        }

        // Normales triplanares con mezcla "whiteout" (Golus, 2017).
        half3 SampleTriNormal(TEXTURE2D_PARAM(bump, samp), half bumpScale, TriUV t, half3 n)
        {
            half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(bump, samp, t.x), bumpScale);
            half3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(bump, samp, t.y), bumpScale);
            half3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(bump, samp, t.z), bumpScale);
            tX.x *= t.s.x; tY.x *= t.s.y; tZ.x *= -t.s.z;
            half3 an = abs(n);
            tX = half3(tX.xy + n.zy, an.x * tX.z);
            tY = half3(tY.xy + n.xz, an.y * tY.z);
            tZ = half3(tZ.xy + n.xy, an.z * tZ.z);
            tX.z *= t.s.x; tY.z *= t.s.y; tZ.z *= t.s.z;
            return normalize(tX.zyx * t.w.x + tY.xzy * t.w.y + tZ.xyz * t.w.z);
        }

        // true si este punto usa el segundo juego de texturas.
        bool UseSecondSet(float3 positionWS)
        {
            #if defined(_SPLIT_SECOND)
                return dot(_ClipPlane.xyz, positionWS) + _ClipPlane.w < 0;
            #else
                return false;
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local _SPLIT_SECOND

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4 fogAndVertexLight : TEXCOORD2; // x: niebla, yzw: luces por vértice
                float4 screenPos  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vni = GetVertexNormalInputs(input.normalOS);
                o.positionCS = vpi.positionCS;
                o.positionWS = vpi.positionWS;
                o.normalWS = vni.normalWS;
                o.screenPos = ComputeScreenPos(vpi.positionCS);
                half3 vertexLight = VertexLighting(vpi.positionWS, vni.normalWS);
                o.fogAndVertexLight = half4(ComputeFogFactor(vpi.positionCS.z), vertexLight);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 positionWS = input.positionWS;
                half3 geomNormal = normalize(input.normalWS);

                half4 albedo;
                half4 mask;
                half3 normalWS;
                half smoothMul;
                float macroTile;
                float3 macroOffset;

                if (UseSecondSet(positionWS))
                {
                    TriUV t2 = ComputeTriUV(positionWS, geomNormal, _TileSize2, _Offset2.xyz, 1.0);
                    albedo = SampleTri(TEXTURE2D_ARGS(_BaseMap2, sampler_BaseMap2), t2) * _BaseColor2;
                    mask = SampleTri(TEXTURE2D_ARGS(_MaskMap2, sampler_MaskMap2), t2);
                    normalWS = SampleTriNormal(TEXTURE2D_ARGS(_BumpMap2, sampler_BumpMap2), _BumpScale2, t2, geomNormal);
                    smoothMul = _Smoothness2;
                    macroTile = _TileSize2; macroOffset = _Offset2.xyz;
                }
                else
                {
                    TriUV t = ComputeTriUV(positionWS, geomNormal, _TileSize, _Offset.xyz, 1.0);
                    albedo = SampleTri(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), t) * _BaseColor;
                    mask = SampleTri(TEXTURE2D_ARGS(_MaskMap, sampler_MaskMap), t);
                    normalWS = SampleTriNormal(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale, t, geomNormal);
                    smoothMul = _Smoothness;
                    macroTile = _TileSize; macroOffset = _Offset.xyz;
                }

                // Variación de baja frecuencia para que la repetición no se note a distancia.
                TriUV tm = ComputeTriUV(positionWS, geomNormal, macroTile, macroOffset, _MacroScale);
                half macro = SampleTri(TEXTURE2D_ARGS(_MaskMap, sampler_MaskMap), tm).b;
                albedo.rgb *= lerp(1.0h, 0.78h + macro * 0.44h, _MacroStrength);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo.rgb;
                surface.alpha = 1;
                surface.metallic = _Metallic;
                surface.smoothness = saturate(mask.g * smoothMul);
                surface.occlusion = lerp(1.0h, mask.r, _OcclusionStrength);
                surface.normalTS = half3(0, 0, 1);

                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    inputData.shadowCoord = input.screenPos;
                #else
                    inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
                #endif
                inputData.fogCoord = input.fogAndVertexLight.x;
                inputData.vertexLighting = input.fogAndVertexLight.yzw;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1;
                return color;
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
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };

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
                return o;
            }

            half4 ShadowFrag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings DepthVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half DepthFrag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _SPLIT_SECOND

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings DNVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 DNFrag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                if (UseSecondSet(input.positionWS))
                {
                    TriUV t2 = ComputeTriUV(input.positionWS, n, _TileSize2, _Offset2.xyz, 1.0);
                    return half4(SampleTriNormal(TEXTURE2D_ARGS(_BumpMap2, sampler_BumpMap2), _BumpScale2, t2, n), 0.0);
                }
                TriUV t = ComputeTriUV(input.positionWS, n, _TileSize, _Offset.xyz, 1.0);
                return half4(SampleTriNormal(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale, t, n), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
