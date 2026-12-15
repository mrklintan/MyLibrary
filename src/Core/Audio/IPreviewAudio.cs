namespace MyLibrary.Audio;

/// <summary>Owns one preview stream and exposes the shared audio device and waveform cache.</summary>
public interface IPreviewAudio : IDisposable
{
    int Device { get; }
    bool DeviceInUse { get; }
    TimeSpan Position { get; }
    bool IsPlaying { get; }
    IEnumerable<(int Id,string Name)> Devices();
    void SelectDevice(int device);
    TimeSpan Open(string filePath);
    void Seek(TimeSpan position);
    void Play();
    void Pause();
    void Close();
    Task<float[]> GetWaveformAsync(string path,CancellationToken token);
}
