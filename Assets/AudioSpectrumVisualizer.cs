using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(MeshRenderer))]
public class AudioSpectrumVisualizer : MonoBehaviour
{
    [Header("Spectrum Source")]
    [SerializeField] private CriAudioSpectrumManager spectrumManager;
    
    [Header("Visual Settings")]
    [SerializeField] private bool isLeftChannel = true; // 左右どちらのチャンネルか
    [SerializeField] private int bandCount = 32; // 表示するバンド数
    [SerializeField] private float updateSpeed = 30f; // 更新速度
    [SerializeField] private float maxBarHeight = 0.95f; // バーの最大高さ（はみ出し防止）
    [SerializeField] private float minBarHeight = 0.05f; // バーの最小高さ
    
    [Header("Material Settings")]
    [SerializeField] private Material spectrumMaterial;
    [SerializeField] private Gradient colorGradient = new Gradient();
    [SerializeField] private float glowIntensity = 2f;
    [SerializeField] private float barWidth = 0.8f;
    [SerializeField] private float barSpacing = 0.1f;
    
    // 内部変数
    private MaterialPropertyBlock propertyBlock;
    private MeshRenderer meshRenderer;
    private Texture2D spectrumTexture;
    private float[] spectrumArray;
    private ComputeBuffer spectrumBuffer;
    
    // シェーダープロパティID
    private static readonly int SpectrumDataID = Shader.PropertyToID("_SpectrumData");
    private static readonly int SpectrumTextureID = Shader.PropertyToID("_SpectrumTexture");
    private static readonly int BandCountID = Shader.PropertyToID("_BandCount");
    private static readonly int TimeID = Shader.PropertyToID("_Time");
    private static readonly int ColorGradientID = Shader.PropertyToID("_ColorGradient");
    private static readonly int GlowIntensityID = Shader.PropertyToID("_GlowIntensity");
    private static readonly int BarWidthID = Shader.PropertyToID("_BarWidth");
    private static readonly int BarSpacingID = Shader.PropertyToID("_BarSpacing");
    private static readonly int IsLeftChannelID = Shader.PropertyToID("_IsLeftChannel");
    
    void Start()
    {
        Initialize();
    }
    
    void Initialize()
    {
        meshRenderer = GetComponent<MeshRenderer>();
        propertyBlock = new MaterialPropertyBlock();
        
        // マテリアルの複製
        if (spectrumMaterial != null)
        {
            spectrumMaterial = new Material(spectrumMaterial);
            meshRenderer.material = spectrumMaterial;
        }
        
        // スペクトラムデータの初期化
        spectrumArray = new float[bandCount];
        spectrumTexture = new Texture2D(bandCount, 1, TextureFormat.RFloat, false);
        spectrumTexture.filterMode = FilterMode.Bilinear;
        spectrumTexture.wrapMode = TextureWrapMode.Clamp;
        
        // ComputeBufferの作成（より高速な更新のため）
        spectrumBuffer = new ComputeBuffer(bandCount, sizeof(float));
        
        // カラーグラデーションの設定
        SetupColorGradient();
    }
    
    void SetupColorGradient()
    {
        if (colorGradient.colorKeys.Length == 0)
        {
            // デフォルトのグラデーション（サイバーパンク風）
            GradientColorKey[] colorKeys = new GradientColorKey[4];
            colorKeys[0] = new GradientColorKey(new Color(0, 0.8f, 1f), 0.0f); // シアン
            colorKeys[1] = new GradientColorKey(new Color(0.5f, 0, 1f), 0.33f); // パープル
            colorKeys[2] = new GradientColorKey(new Color(1f, 0, 0.5f), 0.66f); // マゼンタ
            colorKeys[3] = new GradientColorKey(new Color(1f, 0.5f, 0), 1.0f); // オレンジ
            
            GradientAlphaKey[] alphaKeys = new GradientAlphaKey[2];
            alphaKeys[0] = new GradientAlphaKey(1.0f, 0.0f);
            alphaKeys[1] = new GradientAlphaKey(1.0f, 1.0f);
            
            colorGradient.SetKeys(colorKeys, alphaKeys);
        }
    }
    
    void Update()
    {
        if (spectrumManager == null) return;
        
        UpdateSpectrumData();
        UpdateShaderProperties();
    }
    
    void UpdateSpectrumData()
    {
        // スペクトラムマネージャーからデータを取得
        float[] sourceData = spectrumManager.SpectrumData;
        
        if (sourceData == null || sourceData.Length == 0) return;
        
        // リサンプリング（表示用のバンド数に合わせる）
        int sourceCount = sourceData.Length;
        float ratio = (float)sourceCount / bandCount;
        
        for (int i = 0; i < bandCount; i++)
        {
            float sourceIndex = i * ratio;
            int index = Mathf.FloorToInt(sourceIndex);
            float t = sourceIndex - index;
            
            if (index < sourceCount - 1)
            {
                // 線形補間
                spectrumArray[i] = Mathf.Lerp(sourceData[index], sourceData[index + 1], t);
            }
            else
            {
                spectrumArray[i] = sourceData[Mathf.Min(index, sourceCount - 1)];
            }
            
            // 追加の処理（対数スケーリングなど）
            spectrumArray[i] = ProcessBandValue(spectrumArray[i], i);
        }
        
        // テクスチャの更新
        UpdateSpectrumTexture();
        
        // ComputeBufferの更新
        if (spectrumBuffer != null)
        {
            spectrumBuffer.SetData(spectrumArray);
        }
    }
    
    float ProcessBandValue(float value, int bandIndex)
    {
        // 低周波数帯域の強調
        float frequencyMultiplier = 1f + (1f - (float)bandIndex / bandCount) * 0.5f;
        value *= frequencyMultiplier;

        // スムージング
        float smoothing = Time.deltaTime * updateSpeed;
        value = Mathf.Lerp(value, value, smoothing);

        // 高さ制限（テクスチャはみ出し防止）
        value = Mathf.Clamp01(value);
        value = Mathf.Lerp(minBarHeight, maxBarHeight, value);

        return value;
    }
    
    void UpdateSpectrumTexture()
    {
        Color[] colors = new Color[bandCount];
        
        for (int i = 0; i < bandCount; i++)
        {
            colors[i] = new Color(spectrumArray[i], 0, 0, 1);
        }
        
        spectrumTexture.SetPixels(colors);
        spectrumTexture.Apply();
    }
    
    void UpdateShaderProperties()
    {
        if (spectrumMaterial == null) return;
        
        // マテリアルプロパティの更新
        spectrumMaterial.SetTexture(SpectrumTextureID, spectrumTexture);
        spectrumMaterial.SetInt(BandCountID, bandCount);
        spectrumMaterial.SetFloat(TimeID, Time.time);
        spectrumMaterial.SetFloat(GlowIntensityID, glowIntensity);
        spectrumMaterial.SetFloat(BarWidthID, barWidth);
        spectrumMaterial.SetFloat(BarSpacingID, barSpacing);
        spectrumMaterial.SetFloat(IsLeftChannelID, isLeftChannel ? 1f : 0f);
        
        // ComputeBufferを使用する場合
        if (spectrumBuffer != null && spectrumMaterial.HasProperty("_SpectrumBuffer"))
        {
            spectrumMaterial.SetBuffer("_SpectrumBuffer", spectrumBuffer);
        }
        
        // グラデーションカラーの設定
        SetGradientColors();
    }
    
    void SetGradientColors()
    {
        // グラデーションをテクスチャとして渡す
        Texture2D gradientTexture = new Texture2D(256, 1, TextureFormat.RGBA32, false);
        gradientTexture.filterMode = FilterMode.Bilinear;
        gradientTexture.wrapMode = TextureWrapMode.Clamp;
        
        Color[] gradientColors = new Color[256];
        for (int i = 0; i < 256; i++)
        {
            float t = i / 255f;
            gradientColors[i] = colorGradient.Evaluate(t);
        }
        
        gradientTexture.SetPixels(gradientColors);
        gradientTexture.Apply();
        
        spectrumMaterial.SetTexture(ColorGradientID, gradientTexture);
    }
    
    // RawImageコンポーネント用（UI表示の場合）
    public void SetupForUI(RawImage rawImage)
    {
        if (rawImage != null && spectrumTexture != null)
        {
            rawImage.texture = spectrumTexture;
        }
    }
    
    // リアクティブな効果のためのメソッド
    public float GetAverageAmplitude()
    {
        float sum = 0f;
        for (int i = 0; i < bandCount; i++)
        {
            sum += spectrumArray[i];
        }
        return sum / bandCount;
    }
    
    public float GetBassAmplitude()
    {
        int bassRange = bandCount / 4;
        float sum = 0f;
        for (int i = 0; i < bassRange; i++)
        {
            sum += spectrumArray[i];
        }
        return sum / bassRange;
    }
    
    void OnDestroy()
    {
        // リソースのクリーンアップ
        if (spectrumBuffer != null)
        {
            spectrumBuffer.Release();
            spectrumBuffer = null;
        }
        
        if (spectrumTexture != null)
        {
            Destroy(spectrumTexture);
        }
        
        if (spectrumMaterial != null)
        {
            Destroy(spectrumMaterial);
        }
    }
}