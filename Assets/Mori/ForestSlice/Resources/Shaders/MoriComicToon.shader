Shader "Mori/ComicToon3D"
{
    Properties
    {
        _MainTex ("Trim Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _PaintColor ("Livery Paint Color", Color) = (0.94, 0.36, 0.16, 1)
        _PaintStrength ("Livery Paint Mask Strength", Range(0, 1)) = 0.0
        _OutlineColor ("Outline Color", Color) = (0.09, 0.10, 0.13, 1)
        _OutlineWidth ("Outline Width", Float) = 0.032
        _FlashColor ("Flash Color", Color) = (1,1,1,0)
        _LightDir ("Key Light Dir", Vector) = (-0.45, 0.86, -0.34, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        // Pass 1: Watertight Inverted-Hull Comic Ink Outline (uses smooth averaged normal in TANGENT.xyz)
        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On
            ZTest LEqual
            ColorMask RGBA

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _OutlineColor;
            float _OutlineWidth;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 smoothN = length(v.tangent.xyz) > 0.01 ? normalize(v.tangent.xyz) : normalize(v.normal);
                // color.a scales per-part outline weight (e.g. thinner on tiny bolts/spokes, thicker on outer hull)
                float w = _OutlineWidth * lerp(0.55, 1.15, v.color.a);
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 worldN = normalize(mul((float3x3)unity_ObjectToWorld, smoothN));
                worldPos += worldN * w;
                o.pos = mul(UNITY_MATRIX_VP, float4(worldPos, 1.0));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return fixed4(_OutlineColor.rgb, 1.0);
            }
            ENDCG
        }

        // Pass 2: 3-Band Cel-Shaded Comic Surface + Specular Rim + Emission
        Pass
        {
            Name "CEL_LIT"
            Cull Back
            ZWrite On
            ZTest LEqual
            ColorMask RGBA

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _PaintColor;
            float _PaintStrength;
            fixed4 _FlashColor;
            float4 _LightDir;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1; // uv2.x = emission strength, uv2.y = metallic/rim boost
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                float3 worldN : TEXCOORD2;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.uv2 = v.uv2;
                o.worldN = UnityObjectToWorldNormal(v.normal);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                float3 rawRgb = tex.rgb;
                float texLuma = dot(rawRgb, float3(0.299, 0.587, 0.114));

                // Alpha-masked live livery repaint (tex.a marks painted chassis/armor panels; black ink, tires, glass & headlights stay untouched)
                float pMask = saturate(tex.a * _PaintStrength);
                float paintTone = lerp(0.56, 1.36, smoothstep(0.14, 0.78, texLuma));
                float3 repainted = saturate(_PaintColor.rgb * paintTone);
                float3 albedo = lerp(rawRgb, repainted, pMask);

                // Keep hand-inked crease lines razor-sharp charcoal
                float inkKeep = smoothstep(0.08, 0.18, texLuma);
                albedo = lerp(rawRgb * 0.55, albedo, inkKeep);

                float3 baseCol = i.color.rgb * albedo;

                float3 N = normalize(i.worldN);
                float3 L = normalize(_LightDir.xyz);
                float ndl = dot(N, L);

                // Crisp sunlit daytime 3-band American comic cel ramp (Bright Sunlit Top / Vivid Midtone / Clean Cool Sky Shadow)
                float shadowStep = smoothstep(-0.14, -0.02, ndl);
                float hiStep = smoothstep(0.46, 0.58, ndl);

                float3 shadowCol = baseCol * float3(0.68, 0.73, 0.85);
                float3 midCol = baseCol * 1.06;
                float3 hiCol = baseCol * float3(1.22, 1.19, 1.12) + float3(0.06, 0.055, 0.04) * (0.45 + i.uv2.y);

                float3 lit = lerp(shadowCol, midCol, shadowStep);
                lit = lerp(lit, hiCol, hiStep);

                // Upward comic edge catch-light on horizontal bevels
                float topRim = smoothstep(0.68, 0.90, N.y) * 0.10 * (0.45 + i.uv2.y);
                lit += topRim;

                // Self-illumination (headlights, taillights, cyan visor, Tesla rings)
                lit = lerp(lit, baseCol * 1.35 + float3(0.12, 0.12, 0.12), saturate(i.uv2.x));

                // Status flash (hit / nitro / shield)
                lit = lerp(lit, _FlashColor.rgb, saturate(_FlashColor.a));

                return fixed4(saturate(lit), 1.0);
            }
            ENDCG
        }
    }
}
