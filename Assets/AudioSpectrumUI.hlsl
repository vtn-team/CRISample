// AudioSpectrumUI.hlsl
// Unity UI専用のオーディオスペクトラム描画関数

// UI向けスペクトラムバー描画関数
void DrawUISpectrumBar_float(
    float2 UV,
    Texture2D SpectrumTexture,
    SamplerState SpectrumSampler,
    Texture2D ColorGradient,
    SamplerState ColorSampler,
    float BandCount,
    float BarWidth,
    float BarSpacing,
    float GlowIntensity,
    float Time,
    out float4 Color,
    out float Alpha)
{
    // 初期化
    Color = float4(0, 0, 0, 0);
    Alpha = 0;

    // バンドインデックスの計算
    float bandIndex = UV.x * BandCount;
    int band = floor(bandIndex);
    float bandFrac = frac(bandIndex);

    // バンドが範囲内かチェック
    if (band >= BandCount)
    {
        return;
    }

    // バーの幅計算（UI座標系）
    float barStep = 1.0 / BandCount;
    float barCenter = (band + 0.5) * barStep;
    float barHalfWidth = (BarWidth * barStep) * 0.5;

    // スペクトラムデータの取得
    float2 specUV = float2(band / BandCount, 0.5);
    float amplitude = SpectrumTexture.SampleLevel(SpectrumSampler, specUV, 0).r;

    // 安全な振幅制限（UI向け）
    amplitude = saturate(amplitude);
    amplitude = lerp(0.05, 0.9, amplitude); // UI境界の確保

    // バーの描画判定（水平方向のマスク）
    float barMask = step(abs(UV.x - barCenter), barHalfWidth);

    // バーの高さ判定（垂直方向）
    float heightMask = step(UV.y, amplitude);

    // スペーシング効果
    float spacing = 1.0;
    if (BarSpacing > 0)
    {
        float spacingWidth = BarSpacing * barStep * 0.5;
        float distFromCenter = abs(UV.x - barCenter);
        spacing = smoothstep(barHalfWidth - spacingWidth, barHalfWidth, distFromCenter);
        spacing = 1.0 - spacing;
    }

    // グロー効果
    float glow = 0;
    if (GlowIntensity > 0)
    {
        float glowRadius = 0.05;
        float distFromTop = abs(UV.y - amplitude);
        glow = exp(-distFromTop * GlowIntensity * 10.0) * 0.5;
    }

    // カラーグラデーションの取得
    float gradientPos = amplitude; // 振幅ベースの色
    float3 gradientColor = ColorGradient.SampleLevel(ColorSampler, float2(gradientPos, 0.5), 0).rgb;

    // 輝度調整
    float brightness = 0.7 + amplitude * 0.3;
    gradientColor *= brightness;

    // パルス効果（オプション）
    float pulse = sin(Time * 2.0) * 0.1 + 1.0;
    gradientColor *= pulse;

    // 最終的な色とアルファの計算
    float finalAlpha = barMask * (heightMask + glow) * spacing;

    Color = float4(gradientColor, 1.0);
    Alpha = finalAlpha;
}

// シンプルなUI向けスペクトラム関数
void SimpleUISpectrum_float(
    float2 UV,
    Texture2D SpectrumTexture,
    SamplerState SpectrumSampler,
    float BandCount,
    float BarWidth,
    out float4 Color,
    out float Alpha)
{
    Color = float4(0, 0, 0, 0);
    Alpha = 0;

    float bandIndex = UV.x * BandCount;
    int band = floor(bandIndex);

    if (band >= BandCount) return;

    // スペクトラムデータ取得
    float2 specUV = float2(band / BandCount, 0.5);
    float amplitude = SpectrumTexture.SampleLevel(SpectrumSampler, specUV, 0).r;

    // 安全な範囲に制限
    amplitude = saturate(amplitude);
    amplitude = lerp(0.05, 0.9, amplitude);

    // バー描画
    float barStep = 1.0 / BandCount;
    float barCenter = (band + 0.5) * barStep;
    float barHalfWidth = (BarWidth * barStep) * 0.5;

    float barMask = step(abs(UV.x - barCenter), barHalfWidth);
    float heightMask = step(UV.y, amplitude);

    // シンプルなカラー
    float3 baseColor = lerp(float3(0, 0.8, 1), float3(1, 0, 0.5), amplitude);

    Color = float4(baseColor, 1.0);
    Alpha = barMask * heightMask;
}

// 波形表示用関数
void UIWaveform_float(
    float2 UV,
    Texture2D SpectrumTexture,
    SamplerState SpectrumSampler,
    float Amplitude,
    float Thickness,
    out float4 Color,
    out float Alpha)
{
    Color = float4(0, 0, 0, 0);
    Alpha = 0;

    // スペクトラムデータから波形を生成
    float spectrum = SpectrumTexture.SampleLevel(SpectrumSampler, float2(UV.x, 0.5), 0).r;
    spectrum = saturate(spectrum);

    // 波形の計算
    float wave = sin(UV.x * 20.0) * Amplitude * spectrum;
    float centerY = 0.5 + wave;

    // 線の描画
    float distance = abs(UV.y - centerY);
    float line = smoothstep(Thickness, 0, distance);

    // カラー
    float3 waveColor = lerp(float3(0, 1, 1), float3(1, 0, 1), UV.x);

    Color = float4(waveColor, 1.0);
    Alpha = line;
}

// 円形スペクトラム（UI向け）
void UICircularSpectrum_float(
    float2 UV,
    Texture2D SpectrumTexture,
    SamplerState SpectrumSampler,
    float BandCount,
    float InnerRadius,
    float OuterRadius,
    out float4 Color,
    out float Alpha)
{
    Color = float4(0, 0, 0, 0);
    Alpha = 0;

    // 中心からの座標変換
    float2 center = float2(0.5, 0.5);
    float2 delta = UV - center;
    float radius = length(delta);
    float angle = atan2(delta.y, delta.x);

    // 角度を0-1に正規化
    angle = (angle + 3.14159265) / (2.0 * 3.14159265);

    // スペクトラムデータの取得
    float spectrum = SpectrumTexture.SampleLevel(SpectrumSampler, float2(angle, 0.5), 0).r;
    spectrum = saturate(spectrum);

    // リングの描画
    float targetRadius = lerp(InnerRadius, OuterRadius, spectrum);

    if (radius >= InnerRadius && radius <= targetRadius)
    {
        // カラー
        float3 ringColor = lerp(float3(0, 0.8, 1), float3(1, 0, 0.8), angle);
        ringColor *= (1.0 + spectrum * 2.0);

        Color = float4(ringColor, 1.0);
        Alpha = 1.0;
    }
}