
using System;
using NAudio.Wave;

namespace CatJamDesktop.Audio;

public sealed class AudioCapture : IDisposable
{
    private readonly WasapiLoopbackCapture _capture;
    private bool _isRecording;
    private bool _disposed;

    public int SampleRate => _capture.WaveFormat.SampleRate;

    public int Channels => _capture.WaveFormat.Channels;

    public WaveFormat Format => _capture.WaveFormat;

    public event Action<float[]>? SamplesAvailable;

    public event Action<Exception?>? CaptureStopped;

    public AudioCapture()
    {
        _capture = new WasapiLoopbackCapture();

        _capture.DataAvailable += OnDataAvailable;
        _capture.RecordingStopped += OnRecordingStopped;
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_isRecording)
            return;

        _capture.StartRecording();
        _isRecording = true;
    }

    public void Stop()
    {
        if (!_isRecording)
            return;

        _capture.StopRecording();
        _isRecording = false;
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        WaveFormat format = _capture.WaveFormat;

        int bytesPerSample = format.BitsPerSample / 8;
        int channels = format.Channels;
        int frameSize = format.BlockAlign;

        if (bytesPerSample <= 0 || channels <= 0 || frameSize <= 0)
            return;

        int frameCount = e.BytesRecorded / frameSize;

        float[] monoSamples = new float[frameCount];

        for (int i = 0; i < frameCount; i++)
        {
            float sum = 0;

            for (int channel = 0; channel < channels; channel++)
            {
                int offset =
                    (i * frameSize) + (channel * bytesPerSample);

                sum += ReadSample(
                    e.Buffer,
                    offset,
                    format
                );
            }

            monoSamples[i] = Math.Clamp(sum / channels, -1f, 1f);
        }

        SamplesAvailable?.Invoke(monoSamples);
    }

    private static float ReadSample(
        byte[] buffer,
        int offset,
        WaveFormat format)
    {
        if (format.Encoding == WaveFormatEncoding.IeeeFloat &&
            format.BitsPerSample == 32)
        {
            return BitConverter.ToSingle(buffer, offset);
        }

        return format.BitsPerSample switch
        {
            8 => (buffer[offset] - 128) / 128f,

            16 => BitConverter.ToInt16(buffer, offset) / 32768f,

            24 => Read24BitSample(buffer, offset),

            32 => BitConverter.ToInt32(buffer, offset) / 2147483648f,

            _ => 0f
        };
    }

    private static float Read24BitSample(byte[] buffer, int offset)
    {
        int value =
            buffer[offset] |
            (buffer[offset + 1] << 8) |
            (buffer[offset + 2] << 16);

        if ((value & 0x800000) != 0)
            value |= unchecked((int)0xFF000000);

        return value / 8388608f;
    }

    private void OnRecordingStopped(
        object? sender,
        StoppedEventArgs e)
    {
        _isRecording = false;
        CaptureStopped?.Invoke(e.Exception);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        Stop();

        _capture.DataAvailable -= OnDataAvailable;
        _capture.RecordingStopped -= OnRecordingStopped;

        _capture.Dispose();

        _disposed = true;
    }
}
