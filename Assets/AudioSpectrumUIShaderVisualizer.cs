using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class AudioSpectrumUIShaderVisualizer : MonoBehaviour
{
    [Header("Spectrum Source")]
    [SerializeField] private CriAudioSpectrumManager spectrumManager;

    [Header("Visual Settings")]
    [SerializeField] private bool isLeftChannel = true;
    [SerializeField] private int displayBands = 32;
    [SerializeField] private float sensitivity = 2f;
    [SerializeField] private float smoothingSpeed = 10f;

    [Header("Bar Settings")]
    [SerializeField] private float barWidth = 0.8f;
    [SerializeField] private float barSpacing = 0.1f;
    [SerializeField] private float maxBarHeight = 0.9f;
    [SerializeField] private float glowIntensity = 2f;

    [Header("Shader Settings")]
    [SerializeField] private Material uiSpectrumMaterial;
    [SerializeField] private Gradient colorGradient = new Gradient();

    // 内部変数
    private Image imageComponent;
    private Material materialInstance;
    private Texture2D spectrumTexture;
    private Texture2D colorGradientTexture;
    private float[] spectrumData;
    private float[] smoothedData;

    // シェーダープロパティID
    private static readonly int SpectrumTextureID = Shader.PropertyToID("_SpectrumTexture");
    private static readonly int ColorGradientID = Shader.PropertyToID("_ColorGradient");
    private static readonly int BandCountID = Shader.PropertyToID("_BandCount");
    private static readonly int BarWidthID = Shader.PropertyToID("_BarWidth");
    private static readonly int BarSpacingID = Shader.PropertyToID("_BarSpacing");
    private static readonly int GlowIntensityID = Shader.PropertyToID("_GlowIntensity");
    private static readonly int TimeID = Shader.PropertyToID("_Time");
    private static readonly int IsLeftChannelID = Shader.PropertyToID("_IsLeftChannel");

    void Start()
    {
        Initialize();
    }

    void Initialize()
    {
        imageComponent = GetComponent<Image>();

        // データ配列の初期化
        spectrumData = new float[displayBands];
        smoothedData = new float[displayBands];

        // マテリアルの複製
        if (uiSpectrumMaterial != null)
        {
            materialInstance = new Material(uiSpectrumMaterial);
            imageComponent.material = materialInstance;
        }

        // テクスチャの作成
        CreateTextures();

        // デフォルトグラデーションの設定
        SetupDefaultGradient();

        // Managerの自動検索
        if (spectrumManager == null)
        {
            spectrumManager = FindObjectOfType<CriAudioSpectrumManager>();
        }
    }

    void CreateTextures()
    {
        // スペクトラムデータテクスチャ
        spectrumTexture = new Texture2D(displayBands, 2, TextureFormat.RFloat, false);
        spectrumTexture.filterMode = FilterMode.Bilinear;
        spectrumTexture.wrapMode = TextureWrapMode.Clamp;

        // カラーグラデーションテクスチャ
        colorGradientTexture = new Texture2D(256, 1, TextureFormat.RGBA32, false);
        colorGradientTexture.filterMode = FilterMode.Bilinear;
        colorGradientTexture.wrapMode = TextureWrapMode.Clamp;

        // 初期データでクリア
        UpdateSpectrumTexture();
        UpdateGradientTexture();
    }

    void SetupDefaultGradient()
    {
        if (colorGradient.colorKeys.Length == 0)
        {
            GradientColorKey[] colorKeys = new GradientColorKey[4];
            colorKeys[0] = new GradientColorKey(new Color(0f, 0.8f, 1f), 0.0f);
            colorKeys[1] = new GradientColorKey(new Color(0.5f, 0f, 1f), 0.33f);
            colorKeys[2] = new GradientColorKey(new Color(1f, 0f, 0.5f), 0.66f);
            colorKeys[3] = new GradientColorKey(new Color(1f, 0.5f, 0f), 1.0f);

            GradientAlphaKey[] alphaKeys = new GradientAlphaKey[2];
            alphaKeys[0] = new GradientAlphaKey(1.0f, 0.0f);
            alphaKeys[1] = new GradientAlphaKey(1.0f, 1.0f);

            colorGradient.SetKeys(colorKeys, alphaKeys);
        }
    }

    void Update()
    {
        if (spectrumManager == null || materialInstance == null) return;

        UpdateSpectrumData();
        UpdateShaderProperties();
    }

    void UpdateSpectrumData()
    {
        float[] sourceData = spectrumManager.SpectrumData;
        if (sourceData == null || sourceData.Length == 0) return;

        // リサンプリング
        ResampleSpectrumData(sourceData);

        // スムージング
        ApplySmoothing();

        // 正規化
        NormalizeData();

        // テクスチャ更新
        UpdateSpectrumTexture();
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

            // 感度とバウンド適用
            value *= sensitivity;
            value = Mathf.Clamp01(value);

            spectrumData[i] = value;
        }
    }

    void ApplySmoothing()
    {
        float smoothFactor = Time.deltaTime * smoothingSpeed;

        for (int i = 0; i < displayBands; i++)
        {
            float target = spectrumData[i];
            float current = smoothedData[i];

            // 上昇は速く、下降は緩やか
            if (target > current)
            {
                smoothedData[i] = Mathf.Lerp(current, target, smoothFactor * 2f);
            }
            else
            {
                smoothedData[i] = Mathf.Lerp(current, target, smoothFactor * 0.5f);
            }
        }
    }

    void NormalizeData()
    {
        for (int i = 0; i < displayBands; i++)
        {
            // 最大高さ制限でテクスチャはみ出し防止
            smoothedData[i] = Mathf.Clamp(smoothedData[i], 0f, maxBarHeight);
        }
    }

    void UpdateSpectrumTexture()
    {
        Color[] colors = new Color[displayBands * 2];

        for (int i = 0; i < displayBands; i++)
        {
            float amplitude = smoothedData[i];

            // 左チャンネル (y=0)
            colors[i] = new Color(amplitude, 0, 0, 1);

            // 右チャンネル (y=1) - 同じデータを使用
            colors[i + displayBands] = new Color(amplitude, 0, 0, 1);
        }

        spectrumTexture.SetPixels(colors);
        spectrumTexture.Apply();
    }

    void UpdateGradientTexture()
    {
        Color[] gradientColors = new Color[256];
        for (int i = 0; i < 256; i++)
        {
            float t = i / 255f;
            gradientColors[i] = colorGradient.Evaluate(t);
        }

        colorGradientTexture.SetPixels(gradientColors);
        colorGradientTexture.Apply();
    }

    void UpdateShaderProperties()
    {
        if (materialInstance == null) return;

        // シェーダープロパティの設定
        materialInstance.SetTexture(SpectrumTextureID, spectrumTexture);
        materialInstance.SetTexture(ColorGradientID, colorGradientTexture);
        materialInstance.SetFloat(BandCountID, displayBands);
        materialInstance.SetFloat(BarWidthID, barWidth);
        materialInstance.SetFloat(BarSpacingID, barSpacing);
        materialInstance.SetFloat(GlowIntensityID, glowIntensity);
        materialInstance.SetFloat(TimeID, Time.time);
        materialInstance.SetFloat(IsLeftChannelID, isLeftChannel ? 1f : 0f);
    }

    // パブリックメソッド
    public void SetSpectrumManager(CriAudioSpectrumManager manager)
    {
        spectrumManager = manager;
    }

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

    public void UpdateColorGradient()
    {
        if (colorGradientTexture != null)
        {
            UpdateGradientTexture();
        }
    }

    public float GetAverageAmplitude()
    {
        float sum = 0f;
        for (int i = 0; i < displayBands; i++)
        {
            sum += smoothedData[i];
        }
        return sum / displayBands;
    }

    public float GetBassAmplitude()
    {
        int bassRange = displayBands / 4;
        float sum = 0f;
        for (int i = 0; i < bassRange; i++)
        {
            sum += smoothedData[i];
        }
        return sum / bassRange;
    }

    void OnDestroy()
    {
        if (materialInstance != null)
        {
            Destroy(materialInstance);
        }

        if (spectrumTexture != null)
        {
            Destroy(spectrumTexture);
        }

        if (colorGradientTexture != null)
        {
            Destroy(colorGradientTexture);
        }
    }

    // Inspector用の更新メソッド
    void OnValidate()
    {
        if (Application.isPlaying && colorGradientTexture != null)
        {
            UpdateGradientTexture();
        }
    }
}