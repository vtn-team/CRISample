// AudioSpectrumFunctions.hlsl
// ShaderGraphのCustom Functionノードで使用するHLSL関数

// スペクトラムバーの描画
void DrawSpectrumBar_float(
    float2 UV,
    Texture2D SpectrumTexture,
    SamplerState SpectrumSampler,
    float BandCount,
    float BarWidth,
    float BarSpacing,
    float Time,
    out float3 Color,
    out float Alpha)
{
    // 初期化
    Color = float3(0, 0, 0);
    Alpha = 0;
    
    // UV座標を縦方向に使用（縦型スペクトラム）
    float bandIndex = UV.y * BandCount;
    int band = floor(bandIndex);
    float bandFrac = frac(bandIndex);
    
    // バーの幅計算
    float barStart = (1.0 - BarWidth) * 0.5;
    float barEnd = barStart + BarWidth;
    
    // スペクトラムデータのサンプリング
    float2 specUV = float2(band / BandCount, 0.5);
    float amplitude = SpectrumTexture.SampleLevel(SpectrumSampler, specUV, 0).r;
    
    // バーの描画判定（横方向）
    if (UV.x >= barStart && UV.x <= barEnd)
    {
        // バーの高さに基づいて描画
        if (UV.x <= barStart + amplitude * BarWidth)
        {
            // グラデーションカラー
            float gradient = UV.y;
            
            // サイバーパンク風のカラー
            float3 color1 = float3(0, 0.8, 1);     // シアン
            float3 color2 = float3(0.5, 0, 1);     // パープル
            float3 color3 = float3(1, 0, 0.5);     // マゼンタ
            
            // 3色グラデーション
            if (gradient < 0.5)
            {
                Color = lerp(color1, color2, gradient * 2);
            }
            else
            {
                Color = lerp(color2, color3, (gradient - 0.5) * 2);
            }
            
            // 輝度の追加
            float glow = amplitude * 2;
            Color *= (1 + glow);
            
            // アルファ値
            Alpha = 1;
            
            // エッジのソフト化
            float edgeSoftness = 0.02;
            float leftEdge = smoothstep(barStart, barStart + edgeSoftness, UV.x);
            float rightEdge = 1 - smoothstep(barStart + amplitude * BarWidth - edgeSoftness, 
                                           barStart + amplitude * BarWidth, UV.x);
            Alpha *= leftEdge * rightEdge;
        }
    }
    
    // バー間のスペーシング
    float spacing = smoothstep(0, BarSpacing, bandFrac) * 
                   smoothstep(1, 1 - BarSpacing, bandFrac);
    Alpha *= spacing;
}

// グロー効果の追加
void AddGlowEffect_float(
    float3 BaseColor,
    float Alpha,
    float2 UV,
    Texture2D SpectrumTexture,
    SamplerState SpectrumSampler,
    float GlowIntensity,
    float Time,
    out float3 FinalColor,
    out float FinalAlpha)
{
    FinalColor = BaseColor;
    FinalAlpha = Alpha;
    
    if (Alpha > 0.01)
    {
        // グロー効果の計算
        float glowRadius = 0.05;
        float glow = 0;
        
        // 周囲のサンプリング
        for (int i = -2; i <= 2; i++)
        {
            for (int j = -2; j <= 2; j++)
            {
                float2 offset = float2(i, j) * glowRadius;
                float2 sampleUV = UV + offset;
                float sample = SpectrumTexture.SampleLevel(SpectrumSampler, sampleUV, 0).r;
                
                float weight = exp(-(i * i + j * j) * 0.5);
                glow += sample * weight;
            }
        }
        
        glow /= 25; // 正規化
        
        // グロー色の追加
        float3 glowColor = FinalColor * GlowIntensity * glow;
        FinalColor += glowColor;
        
        // パルス効果
        float pulse = sin(Time * 2) * 0.1 + 1;
        FinalColor *= pulse;
    }
}

// 波形ビジュアライゼーション（波線スタイル）
void DrawWaveform_float(
    float2 UV,
    Texture2D SpectrumTexture,
    SamplerState SpectrumSampler,
    float Amplitude,
    float Frequency,
    float Time,
    float Thickness,
    out float3 Color,
    out float Alpha)
{
    Color = float3(0, 0, 0);
    Alpha = 0;
    
    // スペクトラムデータから波形を生成
    float spectrum = SpectrumTexture.SampleLevel(SpectrumSampler, float2(UV.y, 0.5), 0).r;
    
    // 波形の計算
    float wave = sin(UV.y * Frequency + Time) * Amplitude * spectrum;
    wave += cos(UV.y * Frequency * 2 + Time * 1.5) * Amplitude * 0.5 * spectrum;
    
    // 中心線からの距離
    float centerX = 0.5 + wave;
    float distance = abs(UV.x - centerX);
    
    // 線の描画
    if (distance < Thickness)
    {
        float edge = 1 - (distance / Thickness);
        Alpha = smoothstep(0, 1, edge);
        
        // グラデーションカラー
        float3 color1 = float3(0, 1, 1);  // シアン
        float3 color2 = float3(1, 0, 1);  // マゼンタ
        Color = lerp(color1, color2, UV.y) * (1 + spectrum * 2);
    }
}

// リング状スペクトラム（円形ビジュアライゼーション）
void DrawCircularSpectrum_float(
    float2 UV,
    Texture2D SpectrumTexture,
    SamplerState SpectrumSampler,
    float BandCount,
    float InnerRadius,
    float OuterRadius,
    float Time,
    out float3 Color,
    out float Alpha)
{
    Color = float3(0, 0, 0);
    Alpha = 0;
    
    // 中心からの座標変換
    float2 center = float2(0.5, 0.5);
    float2 delta = UV - center;
    float radius = length(delta);
    float angle = atan2(delta.y, delta.x);
    
    // 角度を0-1に正規化
    angle = (angle + 3.14159265) / (2 * 3.14159265);
    
    // スペクトラムデータの取得
    float spectrum = SpectrumTexture.SampleLevel(SpectrumSampler, float2(angle, 0.5), 0).r;
    
    // リングの描画
    float ringRadius = lerp(InnerRadius, OuterRadius, spectrum);
    
    if (radius >= InnerRadius && radius <= ringRadius)
    {
        // 角度に基づくカラー
        float3 color1 = float3(0, 0.8, 1);
        float3 color2 = float3(1, 0, 0.8);
        Color = lerp(color1, color2, angle);
        
        // 輝度調整
        Color *= (1 + spectrum * 3);
        
        // エッジ