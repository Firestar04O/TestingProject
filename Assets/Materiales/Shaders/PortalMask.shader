// Oscuridad de la puerta: un plano justo detrás de la hoja que se dibuja después de todo lo opaco,
// marca el stencil y pinta negro con un leve degradado (algo de luz en los bordes del hueco que se
// apaga hacia el centro). El video (VideoLumaKey) solo se dibuja donde está la marca, así nada
// asoma por detrás del marco si se mira de lado. Solo se ve desde el frente (Cull Back).
Shader "TecsupVerse/PortalMask"
{
    Properties
    {
        _EdgeColor ("Color en los bordes", Color) = (0.11, 0.11, 0.13, 1)
        _CenterColor ("Color al centro", Color) = (0, 0, 0, 1)
        _EdgeWidth ("Ancho del degradado", Range(0.01, 0.6)) = 0.32
    }
    SubShader
    {
        Tags { "Queue"="Geometry+5" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Mask"
            ZWrite On
            ZTest LEqual
            Cull Back
            Stencil { Ref 7 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeColor;
                float4 _CenterColor;
                float _EdgeWidth;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert (Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half4 frag (Varyings i) : SV_Target
            {
                // Distancia al borde más cercano (lados y piso; arriba casi nada, como un túnel oscuro).
                float d = min(min(i.uv.x, 1 - i.uv.x), i.uv.y * 0.8);
                d = min(d, (1 - i.uv.y) * 2.5);
                float k = smoothstep(0, _EdgeWidth, d);
                return lerp(_EdgeColor, _CenterColor, k);
            }
            ENDHLSL
        }
    }
}
