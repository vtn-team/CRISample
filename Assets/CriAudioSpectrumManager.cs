using UnityEngine;
using CriWare;
using System.Collections.Generic;

public class CriAudioSpectrumManager : MonoBehaviour
{
    [Header("CRI Settings")]
    [SerializeField] private CriAtomSource atomSource;
    [SerializeField] private int spectrumBands = 64; // スペクトラムのバンド数
    [SerializeField] private float updateInterval = 0.016f; // 更新間隔（約60fps）
    
    [Header("Spectrum Settings")]
    [SerializeField] private float sensitivity = 100f; // 感度
    [SerializeField] private float smoothingSpeed = 10f; // スムージング速度
    [SerializeField] private float minFrequency = 20f; // 最小周波数
    [SerializeField] private float maxFrequency = 20000f; // 最大周波数
    
    [Header("Visual Settings")]
    [SerializeField] private AnimationCurve frequencyCurve = AnimationCurve.Linear(0, 0, 1, 1);
    [SerializeField] private float amplitudeMultiplier = 2f;
    [SerializeField] private float noiseFloor = 0.01f; // ノイズフロア
    
    // スペクトラムデータ
    private float[] spectrumData;
    private float[] smoothedSpectrum;
    private float[] peakSpectrum;
    private float[] normalizedSpectrum;
    
    // Output Analyzer
    private CriAtomExOutputAnalyzer outputAnalyzer;
    private CriAtomExPlayback playback;
    private bool isAnalyzerAttached = false;
    
    // タイマー
    private float updateTimer = 0f;
    
    // プロパティ
    public float[] SpectrumData => normalizedSpectrum;
    public int BandCount => spectrumBands;
    public float CurrentRMS { get; private set; }
    public float CurrentPeak { get; private set; }
    
    void Awake()
    {
        InitializeArrays();
        SetupSpectrumAnalyzer();
    }
    
    void InitializeArrays()
    {
        spectrumData = new float[spectrumBands];
        smoothedSpectrum = new float[spectrumBands];
        peakSpectrum = new float[spectrumBands];
        normalizedSpectrum = new float[spectrumBands];
    }
    
    void SetupSpectrumAnalyzer()
    {
        if (atomSource == null)
        {
            atomSource = GetComponent<CriAtomSource>();
            if (atomSource == null)
            {
                Debug.LogError("CriAtomSource not found!");
                return;
            }
        }

        // OutputAnalyzerの設定
        var config = new CriAtomExOutputAnalyzer.Config
        {
            enableSpectrumAnalyzer = true,
            numSpectrumAnalyzerBands = spectrumBands,
            enableLevelmeter = true,
        };

        outputAnalyzer = new CriAtomExOutputAnalyzer(config);

    }
    
    void Update()
    {
        updateTimer += Time.deltaTime;
        
        if (updateTimer >= updateInterval)
        {
            updateTimer = 0f;
            UpdateSpectrum();
        }
        
        // スムージング処理
        SmoothSpectrum();
    }
    
    void UpdateSpectrum()
    {
        if (outputAnalyzer == null) return;

        // プレーヤーがアタッチされていない場合はアタッチを試行
        if (!isAnalyzerAttached && atomSource.player != null)
        {
            bool attachResult = outputAnalyzer.AttachExPlayer(atomSource.player);
            isAnalyzerAttached = attachResult;
            if (!attachResult)
            {
                Debug.LogWarning("[CRIWARE] Failed to attach OutputAnalyzer to player");
            }

            atomSource.Play();
        }

        // スペクトラムデータの取得
        outputAnalyzer.GetSpectrumLevels(ref spectrumData);

        // RMSとピーク値の計算
        CalculateAudioMetrics();

        // ピークホールド処理
        UpdatePeakHold();

        // 正規化処理
        NormalizeSpectrum();
    }
    
    void SmoothSpectrum()
    {
        float smoothFactor = Time.deltaTime * smoothingSpeed;
        
        for (int i = 0; i < spectrumBands; i++)
        {
            smoothedSpectrum[i] = Mathf.Lerp(smoothedSpectrum[i], spectrumData[i], smoothFactor);
            
            // ノイズフロア処理
            if (smoothedSpectrum[i] < noiseFloor)
            {
                smoothedSpectrum[i] = 0f;
            }
        }
    }
    
    void UpdatePeakHold()
    {
        float decayRate = 2f * Time.deltaTime;
        
        for (int i = 0; i < spectrumBands; i++)
        {
            if (spectrumData[i] > peakSpectrum[i])
            {
                peakSpectrum[i] = spectrumData[i];
            }
            else
            {
                peakSpectrum[i] = Mathf.Max(0, peakSpectrum[i] - decayRate);
            }
        }
    }
    
    void NormalizeSpectrum()
    {
        for (int i = 0; i < spectrumBands; i++)
        {
            // 周波数カーブの適用
            float curveValue = frequencyCurve.Evaluate((float)i / spectrumBands);
            
            // 対数スケーリング
            float logValue = Mathf.Log10(smoothedSpectrum[i] * sensitivity + 1f);
            
            // 正規化と増幅
            normalizedSpectrum[i] = Mathf.Clamp01(logValue * curveValue * amplitudeMultiplier);
        }
    }
    
    void CalculateAudioMetrics()
    {
        float sum = 0f;
        float peak = 0f;
        
        for (int i = 0; i < spectrumBands; i++)
        {
            sum += spectrumData[i] * spectrumData[i];
            peak = Mathf.Max(peak, spectrumData[i]);
        }
        
        CurrentRMS = Mathf.Sqrt(sum / spectrumBands);
        CurrentPeak = peak;
    }
    
    // シェーダーに渡すためのTexture2D生成
    public Texture2D GenerateSpectrumTexture()
    {
        Texture2D texture = new Texture2D(spectrumBands, 1, TextureFormat.RFloat, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        
        Color[] colors = new Color[spectrumBands];
        for (int i = 0; i < spectrumBands; i++)
        {
            colors[i] = new Color(normalizedSpectrum[i], 0, 0, 1);
        }
        
        texture.SetPixels(colors);
        texture.Apply();
        
        return texture;
    }
    
    // 特定バンドの値を取得
    public float GetBandValue(int bandIndex)
    {
        if (bandIndex < 0 || bandIndex >= spectrumBands) return 0f;
        return normalizedSpectrum[bandIndex];
    }
    
    // 周波数範囲の平均値を取得
    public float GetFrequencyRangeAverage(int startBand, int endBand)
    {
        startBand = Mathf.Clamp(startBand, 0, spectrumBands - 1);
        endBand = Mathf.Clamp(endBand, startBand, spectrumBands - 1);
        
        float sum = 0f;
        int count = endBand - startBand + 1;
        
        for (int i = startBand; i <= endBand; i++)
        {
            sum += normalizedSpectrum[i];
        }
        
        return sum / count;
    }
    
    // Bass/Mid/Trebleの取得
    public float GetBass() => GetFrequencyRangeAverage(0, spectrumBands / 4);
    public float GetMid() => GetFrequencyRangeAverage(spectrumBands / 4, spectrumBands * 3 / 4);
    public float GetTreble() => GetFrequencyRangeAverage(spectrumBands * 3 / 4, spectrumBands - 1);
    
    void OnDestroy()
    {
        if (outputAnalyzer != null)
        {
            outputAnalyzer.Dispose();
            outputAnalyzer = null;
        }
    }
    
    // デバッグ用のギズモ描画
    void OnDrawGizmos()
    {
        if (!Application.isPlaying || normalizedSpectrum == null) return;
        
        Vector3 basePos = transform.position;
        float width = 10f;
        float height = 5f;
        
        for (int i = 0; i < spectrumBands; i++)
        {
            float x = (i / (float)spectrumBands) * width - width * 0.5f;
            float y = normalizedSpectrum[i] * height;
            
            Gizmos.color = Color.Lerp(Color.cyan, Color.magenta, normalizedSpectrum[i]);
            Gizmos.DrawLine(
                basePos + new Vector3(x, 0, 0),
                basePos + new Vector3(x, y, 0)
            );
        }
    }
}