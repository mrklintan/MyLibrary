namespace MyLibrary.Audio;

/// <summary>Creates independent preview streams backed by the shared output device.</summary>
public static class PreviewAudio
{
    /// <summary>Creates a preview stream owned by the caller.</summary>
    public static IPreviewAudio Create() => new BassAudio();
}
