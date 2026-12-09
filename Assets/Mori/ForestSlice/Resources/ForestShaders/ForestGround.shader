Shader "Mori/ForestGround"
{
    // 唯一的连续地面：晴日草地平铺 + 《疯狂水世界》级手绘漫画河道（2.5D 北岸土石驳岸 + 动态手绘白沫水线 + 蔚蓝水波纹贴图）+ 林缘冷青赛璐璐投影带
    Properties
    {
        _MainTex ("Ground (A = noise)", 2D) = "white" {}
        _WaterTex ("Waterworld Comic Water (RGB=water, A=wavelets)", 2D) = "white" {}
        _River ("River Mask (R=prox, G=signedDist, B=detail)", 2D) = "gray" {}
        _Mask ("Forest Mask (R=edge, G=deep)", 2D) = "black" {}
        _Tiling ("World Units Per Repeat", Float) = 4
        _SunOffset ("Sun UV Offset", Vector) = (0.003, 0.013, 0, 0)
        _GroundTint ("Ground Tint", Color) = (1.0, 1.0, 1.0, 1)
        _SatScale ("Saturation", Range(0, 1.5)) = 1.0
        _BankCol ("Bank Wall Top", Color) = (0.78, 0.65, 0.46, 1)
        _BankShadeCol ("Bank Wall Lower", Color) = (0.58, 0.46, 0.34, 1)
        _WaterCol ("Shallow Cerulean", Color) = (0.39, 0.71, 0.90, 1)
        _DeepCol ("Deep Cerulean", Color) = (0.24, 0.50, 0.78, 1)
        _InkCol ("Comic Ink", Color) = (0.11, 0.17, 0.25, 1)
        _UnderCol ("Deep Forest Floor", Color) = (0.20, 0.42, 0.38, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _WaterTex;
            sampler2D _River;
            sampler2D _Mask;
            float _Tiling;
            float4 _SunOffset;
            fixed4 _GroundTint;
            float _SatScale;
            fixed4 _BankCol, _BankShadeCol, _WaterCol, _DeepCol, _InkCol, _UnderCol;

            struct a2v { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 wp : TEXCOORD1; };

            v2f vert (a2v v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.wp = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 d = tex2D(_MainTex, i.wp / _Tiling);
                float n = d.a;
                fixed4 rv = tex2D(_River, i.uv);
                fixed4 fm = tex2D(_Mask, i.uv);
                float m = fm.r;
                float deep = fm.g;
                float mSun = tex2D(_Mask, i.uv + _SunOffset.xy).r;

                // 基础晴日绿草地
                float luma = dot(d.rgb, fixed3(0.299, 0.587, 0.114));
                fixed3 col = lerp(fixed3(luma, luma, luma), d.rgb, _SatScale) * _GroundTint.rgb;

                // 未砍开的树林下方隐藏河道，砍开后自然露出水世界级漫画溪流
                float riverVis = 1.0 - smoothstep(0.45, 0.72, m);

                // 有符号跨河距离 sd：>0 为北岸（上方），<0 为南岸（下方）
                // 加入手绘感有机曲度与微扰，彻底告别机械直管感
                float organicShore = 0.045 * sin(i.wp.x * 1.9 + 0.6) + 0.028 * sin(i.wp.x * 4.3 - 1.1);
                float microWob = (n - 0.5) * 0.09 + (rv.b - 0.5) * 0.04 + organicShore;
                float sd = (rv.g - 0.5) * 3.60 + microWob;

                // 河道几何区间定义：
                //   sd in [ 0.72, 1.02] : 北岸 2.5D 立体土石驳岸立面（上方草坪跌落入水！）
                //   sd in [-0.82, 0.72] : 清透蔚蓝水面（总宽 ~1.54 格）
                //   sd in [-0.90,-0.82] : 南岸利落砂砾水际边缘
                float northTop = 1.02;
                float northWater = 0.72;
                float southWater = -0.82;

                // 1) 北岸与南岸草缘高光微亮（让岸口草坪利落收边，告别脏泥模糊晕染）
                float northGrassRim = smoothstep(northTop, northTop + 0.04, sd) * (1.0 - smoothstep(northTop + 0.08, northTop + 0.20, sd)) * riverVis;
                float southGrassRim = smoothstep(southWater - 0.18, southWater - 0.06, sd) * (1.0 - smoothstep(southWater - 0.03, southWater, sd)) * riverVis;
                col = lerp(col, col * fixed3(1.07, 1.09, 1.02), (northGrassRim + southGrassRim) * 0.65);

                // 2) 北岸 2.5D 漫画土石驳岸立面（从上到下：草根压影 -> 暖砂土上沿 -> 漫画竖向排线河崖 -> 水际墨线）
                float bankWallMask = smoothstep(northWater - 0.02, northWater + 0.02, sd) * (1.0 - smoothstep(northTop - 0.02, northTop + 0.02, sd)) * riverVis;
                if (bankWallMask > 0.001)
                {
                    float wallT = saturate((sd - northWater) / (northTop - northWater)); // 0=水边底, 1=草皮顶沿
                    // 两阶赛璐璐温暖砂土/河石立面
                    float celWall = smoothstep(0.45, 0.58, wallT + (n - 0.5) * 0.12);
                    fixed3 wallCol = lerp(_BankShadeCol.rgb, _BankCol.rgb, celWall);
                    // 草坪屋檐压在驳岸最顶部的清脆投射暗带
                    float overhangSh = smoothstep(0.76, 0.94, wallT);
                    wallCol *= lerp(1.0, 0.74, overhangSh);
                    // 细腻手绘竖向漫画排线质感（绝不抢眼，但放大看极像手绘插画）
                    float hatch = smoothstep(0.76, 0.94, sin(i.wp.x * 26.0 + n * 5.0) * 0.5 + 0.5) * (1.0 - overhangSh);
                    wallCol *= (1.0 - hatch * 0.11);
                    // 底部浸水湿润微深
                    wallCol *= lerp(0.84, 1.0, smoothstep(0.0, 0.24, wallT));
                    col = lerp(col, wallCol, bankWallMask);
                }

                // 3) 水世界级手绘漫画河面（双层漂移手绘水纹贴图 + 赛璐璐浅滩/深水层 + 北岸水中倒影 + 动态手绘白沫水线！）
                float waterMask = smoothstep(southWater - 0.02, southWater + 0.02, sd) * (1.0 - smoothstep(northWater - 0.02, northWater + 0.02, sd)) * riverVis;
                if (waterMask > 0.001)
                {
                    // 双层柔和顺流漂移 UV（水流自左向右轻缓淌过；加密频率使水世界手绘浪花饱满清晰！）
                    float driftX = _Time.y * 0.055;
                    float swayY = sin(i.wp.x * 0.85 + _Time.y * 0.70) * 0.015;
                    float2 wuv1 = float2(i.wp.x * 0.40 - driftX, i.wp.y * 0.62 + swayY);
                    float2 wuv2 = float2(i.wp.x * 0.52 - driftX * 1.38 + 0.37, i.wp.y * 0.76 - swayY + 0.53);

                    fixed4 wt1 = tex2D(_WaterTex, wuv1);
                    fixed4 wt2 = tex2D(_WaterTex, wuv2);

                    // 融合水世界级手绘蔚蓝基色（柔和水下深浅云团与焦散带）
                    fixed3 wCol = lerp(wt1.rgb, wt2.rgb, 0.30);

                    // 距离最近水际的距离（驱动干净的两阶赛璐璐浅滩/深水过渡）
                    float distNorth = max(0.0, northWater - sd);
                    float distSouth = max(0.0, sd - southWater);
                    float edgeDist = min(distNorth, distSouth);

                    // 浅岸明净浅天蓝带 (edgeDist < 0.26) 与 河心饱满水世界蔚蓝深槽 (edgeDist > 0.44)
                    float shallowStep = 1.0 - smoothstep(0.18, 0.28, edgeDist + (n - 0.5) * 0.06);
                    float deepStep = smoothstep(0.40, 0.54, edgeDist + (n - 0.5) * 0.07);
                    wCol = lerp(wCol, _WaterCol.rgb * 1.07, shallowStep * 0.45);
                    wCol = lerp(wCol, lerp(wCol, _DeepCol.rgb, 0.42), deepStep);

                    // 北岸立体驳岸投射到水面的清爽冷蓝赛璐璐倒影（立刻拉出水面下沉 2.5D 空间感！）
                    float bankCastShadow = (1.0 - smoothstep(0.16, 0.25, distNorth + (n - 0.5) * 0.05));
                    wCol = lerp(wCol, wCol * fixed3(0.75, 0.84, 0.95), bankCastShadow * 0.86);

                    // 水世界标志性手绘扇贝断续白沫岸线（有粗细呼吸与自然断口，彻底告别生硬直白条！）
                    float scallopN = 0.5 + 0.5 * sin(i.wp.x * 4.6 - _Time.y * 1.45 + n * 4.5);
                    float scallopS = 0.5 + 0.5 * sin(i.wp.x * 5.1 + _Time.y * 1.25 + n * 4.5 + 1.7);
                    float foamGapN = smoothstep(0.18, 0.50, 0.5 + 0.5 * sin(i.wp.x * 2.1 - _Time.y * 0.65 + n * 3.0));
                    float foamGapS = smoothstep(0.20, 0.52, 0.5 + 0.5 * sin(i.wp.x * 2.4 + _Time.y * 0.55 + n * 3.0 + 2.1));
                    float wN = (0.026 + 0.058 * scallopN) * (0.35 + 0.65 * foamGapN);
                    float wS = (0.022 + 0.054 * scallopS) * (0.35 + 0.65 * foamGapS);
                    float foamN = (1.0 - smoothstep(wN, wN + 0.028, distNorth)) * (0.45 + 0.55 * foamGapN);
                    float foamS = (1.0 - smoothstep(wS, wS + 0.028, distSouth)) * (0.45 + 0.55 * foamGapS);

                    // 断续轻盈的第二道细白波纹弧（在水边轻轻泛开再消散，完全还原水世界岸边水花！）
                    float lap2 = 0.022 * sin(i.wp.x * 3.8 - _Time.y * 1.8);
                    float breakN = smoothstep(0.42, 0.76, sin(i.wp.x * 3.3 - _Time.y * 1.2 + n * 3.5) * 0.5 + 0.5);
                    float breakS = smoothstep(0.42, 0.76, sin(i.wp.x * 3.7 + _Time.y * 1.1 + n * 3.5 + 1.3) * 0.5 + 0.5);
                    float ringN = smoothstep(0.12 + lap2, 0.145 + lap2, distNorth)
                                * (1.0 - smoothstep(0.155 + lap2, 0.182 + lap2, distNorth)) * breakN;
                    float ringS = smoothstep(0.11 + lap2, 0.135 + lap2, distSouth)
                                * (1.0 - smoothstep(0.145 + lap2, 0.172 + lap2, distSouth)) * breakS;

                    float mainFoam = saturate(foamN + foamS);
                    float outerRing = saturate(ringN + ringS);

                    // 手绘漫画海鸥/月牙水面波光（两层错峰轻缓明灭漂流，边缘清晰明亮一眼可见！）
                    float tw1 = smoothstep(0.14, 0.68, sin(i.wp.x * 0.95 + i.wp.y * 1.3 + _Time.y * 1.25) * 0.5 + 0.5);
                    float tw2 = smoothstep(0.18, 0.74, sin(i.wp.x * 1.25 - i.wp.y * 1.0 - _Time.y * 1.05 + 2.1) * 0.5 + 0.5);
                    float wavelet = saturate(wt1.a * (0.68 + 0.32 * tw1) + wt2.a * (0.42 + 0.42 * tw2));
                    // 仅在紧贴岸线的白沫上压抑内部波光，河心全部清脆闪耀
                    wavelet *= (1.0 - mainFoam * 0.85) * smoothstep(0.04, 0.12, edgeDist);

                    wCol = lerp(wCol, fixed3(0.95, 0.99, 1.00), wavelet * 0.90);
                    wCol = lerp(wCol, fixed3(0.86, 0.96, 1.00), outerRing * 0.68);
                    wCol = lerp(wCol, fixed3(0.95, 0.99, 1.00), mainFoam * 0.88);

                    col = lerp(col, wCol, waterMask);
                }

                // 4) 三道利落手绘漫画墨线（北岸草皮上沿 + 北岸入水底线 + 南岸入水草线），与建筑/木栈道线稿 100% 统一！
                float inkNorthTop = smoothstep(northTop - 0.042, northTop - 0.012, sd) * (1.0 - smoothstep(northTop + 0.012, northTop + 0.042, sd));
                float inkNorthWater = smoothstep(northWater - 0.032, northWater - 0.008, sd) * (1.0 - smoothstep(northWater + 0.008, northWater + 0.032, sd));
                float inkSouthWater = smoothstep(southWater - 0.042, southWater - 0.012, sd) * (1.0 - smoothstep(southWater + 0.012, southWater + 0.042, sd));
                float inkLine = saturate(inkNorthTop * 0.88 + inkNorthWater * 0.68 + inkSouthWater * 0.86) * riverVis;
                col = lerp(col, _InkCol.rgb, inkLine);

                // 5) 林缘两阶水世界级日光冷蓝赛璐璐投影带（明净冷影绝不发脏发灰）
                float rim = max(m, mSun);
                float cel = smoothstep(0.36, 0.45, rim + (n - 0.5) * 0.08);
                col = lerp(col, col * fixed3(0.75, 0.85, 0.93), cel * (1.0 - waterMask * 0.65));

                // 6) 深林松青暗底：仅从第 2 排树后方 (deep > 0.24) 柔和融入清透冷青林影，绝不死黑
                float under = smoothstep(0.24, 0.78, deep + (n - 0.5) * 0.06);
                col = lerp(col, _UnderCol.rgb * (0.90 + 0.20 * n), under);

                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
