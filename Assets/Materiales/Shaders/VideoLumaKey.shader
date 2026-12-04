// Video con fondo negro sobre la oscuridad de la puerta (solo dentro del hueco, encima de todo lo de detrás): el negro se vuelve transparente (luma key),
// los bordes del cuadro se desvanecen (por si el humo o la luz tocan el borde) y cada clip puede
// escalarse y desplazarse para que el cartero empiece en el mismo lugar en ambos videos.
Shader "TecsupVerse/VideoLumaKey"
{
    Properties
    {
        _MainTex ("Video", 2D) = "black" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _KeyLow ("Negro (debajo = transparente)", Range(0,0.5)) = 0.06
        _KeyHigh ("Opaco desde", Range(0,1)) = 0.22
        _EdgeFeather ("Desvanecido de bordes", Range(0,0.5)) = 0.12
        _UVScaleOffset ("UV escala (xy) y desplazamiento (zw)", Vector) = (1,1,0,0)
        _Fade ("Fundido general", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            Stencil { Ref 7 Comp Equal }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Tint;
                float _KeyLow;
                float _KeyHigh;
                float _EdgeFeather;
                float4 _UVScaleOffset;
                float _Fade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // Escala alrededor del centro y luego desplaza: ajusta el encuadre de cada clip.
                float2 uv = (i.uv - 0.5) / _UVScaleOffset.xy + 0.5 - _UVScaleOffset.zw;
                if (uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) return half4(0,0,0,0);

                half3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                half luma = max(c.r, max(c.g, c.b));
                half a = smoothstep(_KeyLow, _KeyHigh, luma);

                float2 e = min(uv, 1 - uv);
                half edge = smoothstep(0, _EdgeFeather, e.x) * smoothstep(0, _EdgeFeather, e.y);

                a *= edge * _Fade * _Tint.a;
                return half4(c * _Tint.rgb, a);
            }
            ENDHLSL
        }
    }
}
