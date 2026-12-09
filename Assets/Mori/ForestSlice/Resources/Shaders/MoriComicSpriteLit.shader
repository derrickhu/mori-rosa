Shader "Mori/ComicSpriteLit"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FlashColor ("Flash Color", Color) = (1, 0.96, 0.88, 0)
        _DayLift ("Daytime Clarity Lift", Range(0, 0.6)) = 0.26
        _InkBoost ("Outline Ink Crispness", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _FlashColor;
            float _DayLift;
            float _InkBoost;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float3 rawRgb = c.rgb * i.color.rgb;
                float luma = dot(rawRgb, float3(0.299, 0.587, 0.114));

                // Daytime comic clarity pass:
                // 1) Keep/harden dark comic ink outlines (luma < 0.16) to match 2D camp line-art crispness;
                // 2) Lift muted 3D-baked zombie midtones + boost saturation cleanly so zombies pop off sunlit roads!
                float bodyMask = smoothstep(0.10, 0.22, luma);
                float3 inkCol = rawRgb * (1.0 - _InkBoost * 0.48);
                float3 lifted = pow(max(rawRgb, 0.0001), 0.84) * (1.0 + _DayLift);
                float liftLuma = dot(lifted, float3(0.299, 0.587, 0.114));
                lifted = lerp(float3(liftLuma, liftLuma, liftLuma), lifted, 1.14);
                float3 baseRgb = lerp(inkCol, saturate(lifted), bodyMask);

                // Continuous multiplicative highlight boost: black ink outlines stay jet-black,
                // while midtones smoothly pop bright on hit/freeze with zero threshold stipple!
                float a = saturate(_FlashColor.a);
                float3 lit = baseRgb * (1.0 + _FlashColor.rgb * (a * 1.25)) + _FlashColor.rgb * (a * 0.08 * c.r);
                return fixed4(saturate(lit), c.a * i.color.a);
            }
            ENDCG
        }
    }
}
