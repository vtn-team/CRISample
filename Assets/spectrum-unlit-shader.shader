Shader "Audio/SpectrumVisualizerUnlit"
{
    Properties
    {
        _SpectrumTexture ("Spectrum Texture", 2D) = "white" {}
        _ColorGradient ("Color Gradient", 2D) = "white" {}
        _BandCount ("Band Count", Float) = 32
        _BarWidth ("Bar Width", Range(0, 1)) = 0.8
        _BarSpacing ("Bar Spacing", Range(0, 0.5)) = 0.1
        _GlowIntensity ("Glow Intensity", Range(0, 5)) = 2
        _EdgeGlow ("Edge Glow", Range(0, 1)) = 0.5
        _PulseSpeed ("Pulse Speed", Range(0, 10)) = 2
        _IsLeftChannel ("Is Left Channel", Float) = 1
        
        [Header(Bloom Settings)]
        _BloomThreshold ("Bloom Threshold", Range(0, 1)) = 0.5
        _BloomIntensity ("Bloom Intensity", Range(0, 3)) = 1.5
        
        [Header(Animation)]
        _WaveAmplitude ("Wave Amplitude", Range(0, 0.5)) = 0.1
        _WaveFrequency ("Wave Frequency", Range(0, 50)) = 10
    }
    
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        LOD 100
        
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            
            #include "UnityCG.cginc"
            
            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            
            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
                float3 worldPos : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            
            sampler2D _SpectrumTexture;
            sampler2D _ColorGradient;
            float4 _SpectrumTexture_ST;
            
            float _BandCount;
            float _BarWidth;
            float _BarSpacing;
            float _GlowIntensity;
            float _EdgeGlow;
            float _PulseSpeed;
            float _IsLeftChannel;
            float _BloomThreshold;
            float _BloomIntensity;
            float _WaveAmplitude;
            float _WaveFrequency;
            
            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                
                // 波形アニメーション
                float wave = sin(_Time.y * _PulseSpeed + v.vertex.y * _WaveFrequency) * _WaveAmplitude;
                v.vertex.x += wave * (_IsLeftChannel > 0.5 ? 1 : -1);
                
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _SpectrumTexture);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                
                return o;
            }
            
            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                
                // 縦型スペクトラム用のUV計算
                float2 uv = i.uv;
                if (_IsLeftChannel < 0.5)
                {
                    uv.x = 1 - uv.x; // 右チャンネルは反転
                }
                
                // バンドインデックスの計算
                float bandIndex = uv.y * _BandCount;
                int band = floor(bandIndex);
                float bandFrac = frac(bandIndex);
                
                // バー間のスペーシング
                float spacing = smoothstep(0, _BarSpacing, bandFrac) * 
                               smoothstep(1, 1 - _BarSpacing, bandFrac);
                
                // スペクトラムデータの取得
                float2 specUV = float2(band / _BandCount, 0.5);
                float amplitude = tex2D(_SpectrumTexture, specUV).r;
                
                // パルス効果
                float pulse = 1 + sin(_Time.y * _PulseSpeed) * 0.1;
                amplitude *= pulse;
                
                // バーの描画範囲
                float barStart = (1 - _BarWidth) * 0.5;
                float barEnd = barStart + _BarWidth;
                
                // カラーと透明度の初期化
                fixed4 col = fixed4(0, 0, 0, 0);
                
                // バーの描画判定
                if (uv.x >= barStart && uv.x <= barEnd)
                {
                    float barProgress = (uv.x - barStart) / _BarWidth;
                    
                    if (barProgress <= amplitude)
                    {
                        // グラデーションカラーの取得
                        float gradientPos = uv.y;
                        fixed3 gradColor = tex2D(_ColorGradient, float2(gradientPos, 0.5)).rgb;
                        
                        // 基本カラー
                        col.rgb = gradColor;
                        
                        // 輝度の計算
                        float brightness = amplitude * _GlowIntensity;
                        col.rgb *= (1 + brightness);
                        
                        // エッジグロー
                        float edgeDist = min(
                            abs(barProgress - amplitude),
                            min(barProgress, amplitude - barProgress)
                        );
                        float edgeGlow = exp(-edgeDist * 10) * _EdgeGlow;
                        col.rgb += gradColor * edgeGlow * 2;
                        
                        // ブルーム効果
                        if (amplitude > _BloomThreshold)
                        {
                            float bloom = (amplitude - _BloomThreshold) / (1 - _BloomThreshold);
                            col.rgb += gradColor * bloom * _BloomIntensity;
                        }
                        
                        // アルファ値
                        col.a = spacing;
                        
                        // エッジのソフト化
                        float leftEdge = smoothstep(barStart, barStart + 0.01, uv.x);
                        float rightEdge = 1 - smoothstep(
                            barStart + amplitude * _BarWidth - 0.01,
                            barStart + amplitude * _BarWidth, 
                            uv.x
                        );
                        col.a *= leftEdge * rightEdge;
                    }
                }
                
                // HDR対応
                col.rgb = pow(col.rgb, 2.2); // ガンマ補正
                
                return col;
            }
            ENDCG
        }
        
        // グロー用の追加パス
        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "Always" }
            
            Blend One One
            ZWrite Off
            
            CGPROGRAM
            #pragma vertex vert_glow
            #pragma fragment frag_glow
            
            #include "UnityCG.cginc"
            
            struct appdata_glow
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };
            
            struct v2f_glow
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };
            
            sampler2D _SpectrumTexture;
            float _GlowIntensity;
            float _BandCount;
            
            v2f_glow vert_glow (appdata_glow v)
            {
                v2f_glow o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            
            fixed4 frag_glow (v2f_glow i) : SV_Target
            {
                // 簡易的なグロー効果
                float bandIndex = i.uv.y * _BandCount;
                float2 specUV = float2(bandIndex / _BandCount, 0.5);
                float amplitude = tex2D(_SpectrumTexture, specUV).r;
                
                fixed3 glowColor = fixed3(0, 0.5, 1) * amplitude * _GlowIntensity * 0.3;
                
                return fixed4(glowColor, amplitude * 0.5);
            }
            ENDCG
        }
    }
    
    FallBack "Unlit/Transparent"
}