
using System;
using System.Collections.Generic;
using System.Linq;

namespace CatJamDesktop.Audio;

public readonly record struct BeatInfo(
    double TimeSeconds,
    double? Bpm,
    double Strength
);

public sealed class BeatDetector
{
    private const int WindowsPerSecond = 100;
    private const int HistorySeconds = 12;
    private const int AnalysisInterval = 50;

    private const int MinBpm = 40;
    private const int MaxBpm = 200;

    private const double MinimumScore = 0.05;
    private const double MinimumConfidence = 0.03;

    private const int RequiredConfirmations = 4;
    private const int RequiredOctaveConfirmations = 8;

    private const double MinimumSwitchConfidence = 0.12;
    private const double MinimumOctaveSwitchConfidence = 0.08;

    private int _sampleRate;
    private int _windowSize;
    private int _samplesInWindow;

    private double _low150;
    private double _low500;

    private double _alpha150;
    private double _alpha500;

    private double _sumLow;
    private double _sumMid;
    private double _sumHigh;

    private double _previousLow;
    private double _previousMid;
    private double _previousHigh;

    private double _noiseLow;
    private double _noiseMid;
    private double _noiseHigh;

    private readonly List<double> _onsetHistory = new();
    private readonly List<double> _lowOnsetHistory = new();
    private readonly List<double> _midOnsetHistory = new();
    private readonly List<double> _highOnsetHistory = new();

    private long _windowIndex;
    private long _lastDiagnosticSecond = -1;

    private int _windowsSinceAnalysis;

    private double? _pendingBpm;
    private int _pendingBpmCount;

    public double? CurrentBpm { get; private set; }

    public event Action<BeatInfo>? BeatDetected;
    public event Action<string>? Diagnostic;

    public void ProcessSamples(float[] samples, int sampleRate)
    {
        if (sampleRate <= 0 || samples.Length == 0)
            return;

        if (_sampleRate != sampleRate)
            Configure(sampleRate);

        foreach (float sample in samples)
        {
            _low150 += _alpha150 * (sample - _low150);
            _low500 += _alpha500 * (sample - _low500);

            double low = _low150;
            double mid = _low500 - _low150;
            double high = sample - _low500;

            _sumLow += low * low;
            _sumMid += mid * mid;
            _sumHigh += high * high;

            _samplesInWindow++;

            if (_samplesInWindow >= _windowSize)
                CompleteWindow();
        }
    }

    private void Configure(int sampleRate)
    {
        _sampleRate = sampleRate;

        _windowSize = Math.Max(
            1,
            sampleRate / WindowsPerSecond
        );

        _alpha150 = CalculateAlpha(150, sampleRate);
        _alpha500 = CalculateAlpha(500, sampleRate);

        _low150 = 0;
        _low500 = 0;

        _samplesInWindow = 0;

        _sumLow = 0;
        _sumMid = 0;
        _sumHigh = 0;

        _previousLow = 0;
        _previousMid = 0;
        _previousHigh = 0;

        _noiseLow = 0;
        _noiseMid = 0;
        _noiseHigh = 0;

        _onsetHistory.Clear();
        _lowOnsetHistory.Clear();
        _midOnsetHistory.Clear();
        _highOnsetHistory.Clear();

        _windowIndex = 0;
        _lastDiagnosticSecond = -1;
        _windowsSinceAnalysis = 0;

        _pendingBpm = null;
        _pendingBpmCount = 0;

        CurrentBpm = null;
    }

    private static double CalculateAlpha(
        double cutoff,
        int sampleRate)
    {
        return 1.0 -
            Math.Exp(-2.0 * Math.PI * cutoff / sampleRate);
    }

    private void CompleteWindow()
    {
        double divisor = Math.Max(1, _samplesInWindow);

        double low = Math.Sqrt(_sumLow / divisor);
        double mid = Math.Sqrt(_sumMid / divisor);
        double high = Math.Sqrt(_sumHigh / divisor);

        _sumLow = 0;
        _sumMid = 0;
        _sumHigh = 0;

        _samplesInWindow = 0;

        double lowLevel = Math.Log(1 + low * 1000);
        double midLevel = Math.Log(1 + mid * 1000);
        double highLevel = Math.Log(1 + high * 1000);

        double lowFlux = Math.Max(0, lowLevel - _previousLow);
        double midFlux = Math.Max(0, midLevel - _previousMid);
        double highFlux = Math.Max(0, highLevel - _previousHigh);

        _previousLow = lowLevel;
        _previousMid = midLevel;
        _previousHigh = highLevel;

        // Estimativa adaptativa do ruído de fundo.
        const double noiseAdaptation = 0.01;

        _noiseLow += noiseAdaptation * (lowFlux - _noiseLow);
        _noiseMid += noiseAdaptation * (midFlux - _noiseMid);
        _noiseHigh += noiseAdaptation * (highFlux - _noiseHigh);

        // Remove pequenas variações contínuas.
        double lowOnset = Math.Max(0, lowFlux - _noiseLow * 1.25);
        double midOnset = Math.Max(0, midFlux - _noiseMid * 1.25);
        double highOnset = Math.Max(0, highFlux - _noiseHigh * 1.25);

        // Graves recebem maior peso para valorizar os ataques
        // de bumbo e outros elementos rítmicos.
        double onset =
            (lowOnset * 0.50) +
            (midOnset * 0.35) +
            (highOnset * 0.15);

        _onsetHistory.Add(onset);
        _lowOnsetHistory.Add(lowOnset);
        _midOnsetHistory.Add(midOnset);
        _highOnsetHistory.Add(highOnset);

        int maximumHistory =
            HistorySeconds * WindowsPerSecond;

        TrimHistory(_onsetHistory, maximumHistory);
        TrimHistory(_lowOnsetHistory, maximumHistory);
        TrimHistory(_midOnsetHistory, maximumHistory);
        TrimHistory(_highOnsetHistory, maximumHistory);

        double time =
            _windowIndex / (double)WindowsPerSecond;

        long currentSecond = (long)time;

        if (currentSecond != _lastDiagnosticSecond)
        {
            _lastDiagnosticSecond = currentSecond;

            Diagnostic?.Invoke(
                $"AUDIO | Segundo: {currentSecond} | " +
                $"Graves: {low:F5} | " +
                $"Médios: {mid:F5} | " +
                $"Agudos: {high:F5} | " +
                $"Amostras rítmicas: {_onsetHistory.Count}"
            );
        }

        _windowsSinceAnalysis++;

        if (_windowsSinceAnalysis >= AnalysisInterval)
        {
            _windowsSinceAnalysis = 0;
            AnalyzeRhythm(time);
        }

        _windowIndex++;
    }

    private static void TrimHistory(
        List<double> history,
        int maximumHistory)
    {
        if (history.Count > maximumHistory)
        {
            history.RemoveRange(
                0,
                history.Count - maximumHistory
            );
        }
    }

    private void AnalyzeRhythm(double time)
    {
        int count = _onsetHistory.Count;

        if (count < 600)
        {
            Diagnostic?.Invoke(
                $"RITMO | Aguardando histórico. " +
                $"Tempo disponível: {count / 100.0:F1}s"
            );

            return;
        }

        double mean = CalculateMean(_onsetHistory);

        var candidates = new List<(int Lag, double Score, double Bpm)>();

        int minimumLag = (int)Math.Round(
            60.0 / MaxBpm * WindowsPerSecond
        );

        int maximumLag = (int)Math.Round(
            60.0 / MinBpm * WindowsPerSecond
        );

        // Avalia todos os andamentos possíveis.
        for (int lag = minimumLag; lag <= maximumLag; lag++)
        {
            double correlation =
                CalculateCorrelation(_onsetHistory, lag, mean);

            double doubleCorrelation = 0;
            double tripleCorrelation = 0;

            if (lag * 2 < count)
            {
                doubleCorrelation =
                    CalculateCorrelation(_onsetHistory, lag * 2, mean);
            }

            if (lag * 3 < count)
            {
                tripleCorrelation =
                    CalculateCorrelation(_onsetHistory, lag * 3, mean);
            }

            // Pontuação baseada na periodicidade.
            // Considera também os múltiplos do intervalo
            // para reconhecer padrões rítmicos recorrentes.
            double score =
                correlation +
                (0.20 * doubleCorrelation) +
                (0.10 * tripleCorrelation);

            double bpm =
                60.0 * WindowsPerSecond / lag;

            candidates.Add((lag, score, bpm));
        }

        candidates.Sort((a, b) =>
            b.Score.CompareTo(a.Score)
        );

        if (candidates.Count == 0)
            return;

        var best = candidates[0];

        if (best.Score < MinimumScore)
        {
            Diagnostic?.Invoke(
                $"RITMO | Periodicidade insuficiente. " +
                $"Melhor pontuação: {best.Score:F3}"
            );

            return;
        }

        // Procura uma segunda hipótese realmente diferente.
        // Candidatos muito próximos representam praticamente
        // o mesmo andamento.
        var second = candidates
            .Skip(1)
            .FirstOrDefault(candidate =>
                Math.Abs(candidate.Lag - best.Lag) >
                Math.Max(3, best.Lag * 0.04)
            );

        double secondScore = Math.Max(0, second.Score);

        double confidence = Math.Clamp(
            (best.Score - secondScore) / Math.Max(best.Score, 0.000001),
            0,
            1
        );

        string topCorrelations = string.Join(
            " | ",
            candidates.Take(8).Select(item =>
                $"{item.Bpm:F1} BPM: {item.Score:F3}"
            )
        );

        Diagnostic?.Invoke(
            $"PERIODICIDADES MAIS FORTES | {topCorrelations}"
        );

        AnalyzeBandSubdivisions();

        double correlation60 =
            CalculateCorrelation(_onsetHistory, 100, mean);

        double correlation120 =
            CalculateCorrelation(_onsetHistory, 50, mean);

        double correlation180 =
            CalculateCorrelation(_onsetHistory, 33, mean);

        Diagnostic?.Invoke(
            $"COMPARAÇÃO DE RITMOS | " +
            $"60 BPM: {correlation60:F3} | " +
            $"120 BPM: {correlation120:F3} | " +
            $"180 BPM: {correlation180:F3}"
        );

        Diagnostic?.Invoke(
            $"ANÁLISE DE PERIODICIDADE | " +
            $"BPM candidato: {best.Bpm:F1} | " +
            $"Intervalo: {best.Lag / 100.0:F2}s | " +
            $"Pontuação: {best.Score:F3} | " +
            $"Confiança relativa: {confidence:P0}"
        );

        if (confidence < MinimumConfidence)
        {
            _pendingBpm = null;
            _pendingBpmCount = 0;

            Diagnostic?.Invoke(
                "RESULTADO | Confiança baixa. " +
                "Mantendo BPM anterior."
            );

            return;
        }

        UpdateCurrentBpm(best.Bpm, confidence, time);
    }

    private void UpdateCurrentBpm(
        double detectedBpm,
        double confidence,
        double time)
    {
        if (CurrentBpm.HasValue &&
            Math.Abs(detectedBpm - CurrentBpm.Value) <=
            CurrentBpm.Value * 0.04)
        {
            _pendingBpm = null;
            _pendingBpmCount = 0;

            CurrentBpm =
                (CurrentBpm.Value * 0.80) +
                (detectedBpm * 0.20);
        }
        else
        {
            bool sameCandidate =
                _pendingBpm.HasValue &&
                Math.Abs(detectedBpm - _pendingBpm.Value) <=
                _pendingBpm.Value * 0.04;

            if (sameCandidate)
            {
                _pendingBpmCount++;
            }
            else
            {
                _pendingBpm = detectedBpm;
                _pendingBpmCount = 1;
            }

            int required = RequiredConfirmations;
            double requiredConfidence = MinimumSwitchConfidence;

            if (CurrentBpm.HasValue)
            {
                double ratio =
                    detectedBpm / CurrentBpm.Value;

                bool octaveRelated =
                    (ratio >= 1.90 && ratio <= 2.10) ||
                    (ratio >= 0.476 && ratio <= 0.526);

                if (octaveRelated)
                {
                    required = RequiredOctaveConfirmations;
                    requiredConfidence = MinimumOctaveSwitchConfidence;
                }
            }

            if (confidence < requiredConfidence ||
                _pendingBpmCount < required)
            {
                Diagnostic?.Invoke(
                    $"RESULTADO | Candidato aguardando confirmação: " +
                    $"{detectedBpm:F1} BPM | " +
                    $"Confirmações: {_pendingBpmCount}/{required} | " +
                    $"Confiança: {confidence:P0}/{requiredConfidence:P0}"
                );

                return;
            }

            CurrentBpm = detectedBpm;

            _pendingBpm = null;
            _pendingBpmCount = 0;
        }

        Diagnostic?.Invoke(
            $"RESULTADO | " +
            $"BPM candidato: {detectedBpm:F1} | " +
            $"BPM suavizado: {CurrentBpm.Value:F1} | " +
            $"Confiança: {confidence:P0}"
        );

        BeatDetected?.Invoke(
            new BeatInfo(
                time,
                CurrentBpm,
                confidence
            )
        );
    }

    private void AnalyzeBandSubdivisions()
    {
        var bands = new[]
        {
            ("GRAVES", _lowOnsetHistory),
            ("MÉDIOS", _midOnsetHistory),
            ("AGUDOS", _highOnsetHistory)
        };

        foreach (var band in bands)
        {
            double mean = CalculateMean(band.Item2);

            double corr100 =
                CalculateCorrelation(band.Item2, 100, mean);

            double corr50 =
                CalculateCorrelation(band.Item2, 50, mean);

            double corr33 =
                CalculateCorrelation(band.Item2, 33, mean);

            Diagnostic?.Invoke(
                $"SUBDIVISÃO {band.Item1} | " +
                $"60 BPM: {corr100:F3} | " +
                $"120 BPM: {corr50:F3} | " +
                $"180 BPM: {corr33:F3}"
            );
        }
    }

    private static double CalculateMean(List<double> history)
    {
        if (history.Count == 0)
            return 0;

        double sum = 0;

        foreach (double value in history)
            sum += value;

        return sum / history.Count;
    }

    private static double CalculateCorrelation(
        List<double> history,
        int lag,
        double mean)
    {
        int count = history.Count;

        if (lag <= 0 || lag >= count)
            return 0;

        double cross = 0;
        double energyA = 0;
        double energyB = 0;

        int length = count - lag;

        for (int i = 0; i < length; i++)
        {
            double a = history[i] - mean;
            double b = history[i + lag] - mean;

            cross += a * b;

            energyA += a * a;
            energyB += b * b;
        }

        double denominator =
            Math.Sqrt(energyA * energyB);

        if (denominator < 0.0000001)
            return 0;

        return cross / denominator;
    }
}
