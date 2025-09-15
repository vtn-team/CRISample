using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public class AudioSpectrumUIVisualizer : MonoBehaviour
{
    [Header("Spectrum Source")]
    [SerializeField] private CriAudioSpectrumManager spectrumManager;

    [Header("Visual Settings")]
    [SerializeField] private bool isLeftChannel = true;
    [SerializeField] private int displayBands = 32;
    [SerializeField] private float updateSpeed = 30f;
    [SerializeField] private float sensitivity = 2f;
    [SerializeField] private float smoothingSpeed = 10f;

    [Header("Bar Settings")]
    [SerializeField] private float barWidth = 0.8f;
    [SerializeField] private float barSpacing = 0.1f;
    [SerializeField] private float maxBarHeight = 0.95f; // バーの最大高さ（テクスチャはみ出し防止）
    [SerializeField] private float minBarHeight = 0.05f; // バーの最小高さ

    [Header("Color Settings")]
    [SerializeField] private Gradient colorGradient = new Gradient();
    [SerializeField] private float glowIntensity = 2f;
    [SerializeField] private bool useFrequencyBasedColors = true;

    [Header("Texture Settings")]
    [SerializeField] private int textureWidth = 256;
    [SerializeField] private int textureHeight = 128;
    [SerializeField] private bool useAntiAliasing = true;

    // 内部変数
    private RawImage rawImage;
    private Texture2D spectrumTexture;
    private Color[] pixelBuffer;
    private float[] currentAmplitudes;
    private float[] smoothedAmplitudes;
    private float[] targetAmplitudes;

    // パフォーマンス最適化
    private float lastUpdateTime;
    private const float UPDATE_INTERVAL = 1f / 60f; // 60fps更新

    void Start()
    {
        Initialize();
    }

    void Initialize()
    {
        rawImage = GetComponent<RawImage>();

        // データ配列の初期化
        currentAmplitudes = new float[displayBands];
        smoothedAmplitudes = new float[displayBands];
        targetAmplitudes = new float[displayBands];

        // テクスチャの初期化
        CreateTexture();

        // デフォルトカラーグラデーションの設定
        SetupDefaultGradient();

        // Managerが設定されていない場合は自動検索
        if (spectrumManager == null)
        {
            spectrumManager = FindObjectOfType<CriAudioSpectrumManager>();
        }
    }

    void CreateTexture()
    {
        spectrumTexture = new Texture2D(textureWidth, textureHeight, TextureFormat.RGBA32, false);
        spectrumTexture.filterMode = useAntiAliasing ? FilterMode.Bilinear : FilterMode.Point;
        spectrumTexture.wrapMode = TextureWrapMode.Clamp;

        pixelBuffer = new Color[textureWidth * textureHeight];

        // 初期クリア
        ClearTexture();

        rawImage.texture = spectrumTexture;
    }

    void SetupDefaultGradient()
    {
        if (colorGradient.colorKeys.Length == 0)
        {
            GradientColorKey[] colorKeys = new GradientColorKey[4];
            colorKeys[0] = new GradientColorKey(new Color(0f, 0.8f, 1f), 0.0f);    // シアン
            colorKeys[1] = new GradientColorKey(new Color(0.5f, 0f, 1f), 0.33f);    // パープル
            colorKeys[2] = new GradientColorKey(new Color(1f, 0f, 0.5f), 0.66f);    // マゼンタ
            colorKeys[3] = new GradientColorKey(new Color(1f, 0.5f, 0f), 1.0f);     // オレンジ

            GradientAlphaKey[] alphaKeys = new GradientAlphaKey[2];
            alphaKeys[0] = new GradientAlphaKey(1.0f, 0.0f);
            alphaKeys[1] = new GradientAlphaKey(1.0f, 1.0f);

            colorGradient.SetKeys(colorKeys, alphaKeys);
        }
    }

    void Update()
    {
        // フレームレート制御
        if (Time.time - lastUpdateTime < UPDATE_INTERVAL) return;
        lastUpdateTime = Time.time;

        if (spectrumManager == null) return;

        UpdateSpectrumData();
        RenderSpectrumBars();
    }

    void UpdateSpectrumData()
    {
        float[] sourceData = spectrumManager.SpectrumData;
        if (sourceData == null || sourceData.Length == 0) return;

        // リサンプリング
        ResampleSpectrumData(sourceData);

        // スムージング
        SmoothAmplitudes();

        // 正規化と範囲制限
        NormalizeAmplitudes();
    }

    void ResampleSpectrumData(float[] sourceData)
    {
        int sourceCount = sourceData.Length;
        float ratio = (float)sourceCount / displayBands;

        for (int i = 0; i < displayBands; i++)
        {
            float sourceIndex = i * ratio;
            int index = Mathf.FloorToInt(sourceIndex);
            float t = sourceIndex - index;

            float value = 0f;
            if (index < sourceCount - 1)
            {
                value = Mathf.Lerp(sourceData[index], sourceData[index + 1], t);
            }
            else if (index < sourceCount)
            {
                value = sourceData[index];
            }

            // 感度調整
            value *= sensitivity;

            // 周波数特性調整（低音域強調）
            float frequencyWeight = 1f + (1f - (float)i / displayBands) * 0.3f;
            value *= frequencyWeight;

            targetAmplitudes[i] = Mathf.Clamp01(value);
        }
    }

    void SmoothAmplitudes()
    {
        float deltaTime = Time.deltaTime;
        float smoothFactor = deltaTime * smoothingSpeed;

        for (int i = 0; i < displayBands; i++)
        {
            // 上昇は速く、下降は緩やか
            float targetValue = targetAmplitudes[i];
            float currentValue = smoothedAmplitudes[i];

            if (targetValue > currentValue)
            {
                smoothedAmplitudes[i] = Mathf.Lerp(currentValue, targetValue, smoothFactor * 2f);
            }
            else
            {
                smoothedAmplitudes[i] = Mathf.Lerp(currentValue, targetValue, smoothFactor * 0.5f);
            }

            currentAmplitudes[i] = smoothedAmplitudes[i];
        }
    }

    void NormalizeAmplitudes()
    {
        for (int i = 0; i < displayBands; i++)
        {
            // 最大・最小高さの制限（テクスチャはみ出し防止）
            currentAmplitudes[i] = Mathf.Lerp(minBarHeight, maxBarHeight, currentAmplitudes[i]);
        }
    }

    void RenderSpectrumBars()
    {
        // テクスチャクリア
        ClearTexture();

        // バーの描画
        float barWidthPixels = (textureWidth / (float)displayBands) * barWidth;
        float barSpacingPixels = (textureWidth / (float)displayBands) * barSpacing;

        for (int band = 0; band < displayBands; band++)
        {
            DrawBar(band, barWidthPixels, barSpacingPixels);
        }

        // グロー効果
        if (glowIntensity > 0)
        {
            ApplyGlowEffect();
        }

        // テクスチャ更新
        spectrumTexture.SetPixels(pixelBuffer);
        spectrumTexture.Apply();
    }

    void ClearTexture()
    {
        for (int i = 0; i < pixelBuffer.Length; i++)
        {
            pixelBuffer[i] = Color.clear;
        }
    }

    void DrawBar(int bandIndex, float barWidthPixels, float barSpacingPixels)
    {
        float amplitude = currentAmplitudes[bandIndex];
        if (amplitude <= 0) return;

        // バーの位置計算
        float bandWidth = textureWidth / (float)displayBands;
        float barCenterX = (bandIndex + 0.5f) * bandWidth;
        float barStartX = barCenterX - barWidthPixels * 0.5f;
        float barEndX = barCenterX + barWidthPixels * 0.5f;

        // バーの高さ計算（テクスチャの境界内に制限）
        float barHeight = amplitude * textureHeight;
        barHeight = Mathf.Clamp(barHeight, 0, textureHeight - 1);

        // カラー計算
        Color barColor = GetBarColor(bandIndex, amplitude);

        // バーの描画
        int startX = Mathf.Max(0, Mathf.FloorToInt(barStartX));
        int endX = Mathf.Min(textureWidth - 1, Mathf.CeilToInt(barEndX));
        int endY = Mathf.FloorToInt(barHeight);

        for (int x = startX; x <= endX; x++)
        {
            // エッジのアンチエイリアシング
            float edgeAlpha = 1f;
            if (useAntiAliasing)
            {
                float distFromCenter = Mathf.Abs(x - barCenterX);
                float maxDist = barWidthPixels * 0.5f;
                edgeAlpha = Mathf.Clamp01(1f - (distFromCenter - maxDist + 1f));
            }

            for (int y = 0; y <= endY && y < textureHeight; y++)
            {
                int pixelIndex = y * textureWidth + x;
                if (pixelIndex >= 0 && pixelIndex < pixelBuffer.Length)
                {
                    // 高さに応じたアルファ値の調整
                    float heightAlpha = 1f;
                    if (useAntiAliasing && y == endY)
                    {
                        heightAlpha = barHeight - endY;
                    }

                    Color finalColor = barColor;
                    finalColor.a *= edgeAlpha * heightAlpha;

                    // アルファブレンディング
                    pixelBuffer[pixelIndex] = BlendColors(pixelBuffer[pixelIndex], finalColor);
                }
            }
        }
    }

    Color GetBarColor(int bandIndex, float amplitude)
    {
        float gradientPosition;

        if (useFrequencyBasedColors)
        {
            // 周波数ベースの色
            gradientPosition = (float)bandIndex / displayBands;
        }
        else
        {
            // 振幅ベースの色
            gradientPosition = amplitude;
        }

        Color baseColor = colorGradient.Evaluate(gradientPosition);

        // 振幅による明度調整
        float brightness = 0.5f + amplitude * 0.5f;
        baseColor.r *= brightness;
        baseColor.g *= brightness;
        baseColor.b *= brightness;

        return baseColor;
    }

    void ApplyGlowEffect()
    {
        Color[] glowBuffer = new Color[pixelBuffer.Length];
        System.Array.Copy(pixelBuffer, glowBuffer, pixelBuffer.Length);

        int glowRadius = Mathf.RoundToInt(glowIntensity);

        for (int y = 0; y < textureHeight; y++)
        {
            for (int x = 0; x < textureWidth; x++)
            {
                int centerIndex = y * textureWidth + x;
                Color centerColor = glowBuffer[centerIndex];

                if (centerColor.a > 0.1f)
                {
                    // 周囲にグローを追加
                    for (int gy = -glowRadius; gy <= glowRadius; gy++)
                    {
                        for (int gx = -glowRadius; gx <= glowRadius; gx++)
                        {
                            int targetX = x + gx;
                            int targetY = y + gy;

                            if (targetX >= 0 && targetX < textureWidth &&
                                targetY >= 0 && targetY < textureHeight)
                            {
                                float distance = Mathf.Sqrt(gx * gx + gy * gy);
                                if (distance <= glowRadius)
                                {
                                    float glowStrength = (1f - distance / glowRadius) * 0.3f;
                                    Color glowColor = centerColor;
                                    glowColor.a *= glowStrength;

                                    int targetIndex = targetY * textureWidth + targetX;
                                    pixelBuffer[targetIndex] = BlendColors(pixelBuffer[targetIndex], glowColor);
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    Color BlendColors(Color base_, Color overlay)
    {
        if (overlay.a == 0) return base_;
        if (base_.a == 0) return overlay;

        float alpha = overlay.a + base_.a * (1f - overlay.a);
        Color result = new Color(
            (overlay.r * overlay.a + base_.r * base_.a * (1f - overlay.a)) / alpha,
            (overlay.g * overlay.a + base_.g * base_.a * (1f - overlay.a)) / alpha,
            (overlay.b * overlay.a + base_.b * base_.a * (1f - overlay.a)) / alpha,
            alpha
        );

        return result;
    }

    // パブリックメソッド
    public void SetSpectrumManager(CriAudioSpectrumManager manager)
    {
        spectrumManager = manager;
    }

    public float GetAverageAmplitude()
    {
        float sum = 0f;
        for (int i = 0; i < displayBands; i++)
        {
            sum += currentAmplitudes[i];
        }
        return sum / displayBands;
    }

    public float GetBassAmplitude()
    {
        int bassRange = displayBands / 4;
        float sum = 0f;
        for (int i = 0; i < bassRange; i++)
        {
            sum += currentAmplitudes[i];
        }
        return sum / bassRange;
    }

    public float GetTrebleAmplitude()
    {
        int trebleStart = displayBands * 3 / 4;
        float sum = 0f;
        for (int i = trebleStart; i < displayBands; i++)
        {
            sum += currentAmplitudes[i];
        }
        return sum / (displayBands - trebleStart);
    }

    // 設定変更用メソッド
    public void SetSensitivity(float newSensitivity)
    {
        sensitivity = Mathf.Max(0.1f, newSensitivity);
    }

    public void SetBarWidth(float newWidth)
    {
        barWidth = Mathf.Clamp01(newWidth);
    }

    public void SetMaxBarHeight(float newHeight)
    {
        maxBarHeight = Mathf.Clamp(0.1f, newHeight, 1f);
    }

    void OnDestroy()
    {
        if (spectrumTexture != null)
        {
            Destroy(spectrumTexture);
        }
    }

    // Gizmos for debugging
    void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying || currentAmplitudes == null) return;

        Vector3 basePos = transform.position;
        float gizmoWidth = 5f;
        float gizmoHeight = 3f;

        for (int i = 0; i < displayBands && i < currentAmplitudes.Length; i++)
        {
            float x = (i / (float)displayBands) * gizmoWidth - gizmoWidth * 0.5f;
            float y = currentAmplitudes[i] * gizmoHeight;

            Gizmos.color = GetBarColor(i, currentAmplitudes[i]);
            Gizmos.DrawLine(
                basePos + new Vector3(x, 0, 0),
                basePos + new Vector3(x, y, 0)
            );
        }
    }
}