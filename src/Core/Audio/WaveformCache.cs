using System.Runtime.InteropServices;


namespace MyLibrary.Audio;

internal static partial class WaveformCache
{
    static readonly Dictionary<(string Path,long Size,long Stamp),float[]> cache = new();
    public static Task<float[]> GetAsync(string path, CancellationToken token) => Task.Run(() => {
        var file = new FileInfo(path);
        var key = (file.FullName, file.Length, file.LastWriteTimeUtc.Ticks);
        lock (cache) if (cache.TryGetValue(key,out var peaks)) return peaks;
        BassAudio.EnsureDevice();
        var result = Analyze(path,768,token);
        if (result.Length > 0) lock (cache) {
            if (cache.TryGetValue(key,out var existing)) return existing;
            if (cache.Count >= 128) cache.Remove(cache.Keys.First());
            cache[key] = result;
        }
        return result;
    }, token);
    private static float[] Analyze(string filePath, int peakCount, CancellationToken cancellationToken)
    {
        const uint bassUnicode = 0x80000000;
        const uint bassStreamDecode = 0x200000;
        const uint bassDataFloat = 0x40000000;
        var stream = BassNative.BASS_StreamCreateFile(false, BassFilePath.Prepare(filePath), 0, 0, bassUnicode | bassStreamDecode);
        if (stream == nint.Zero) return [];

        try
        {
            var length = BassNative.BASS_ChannelGetLength(stream, 0);
            var durationSeconds = BassNative.BASS_ChannelBytes2Seconds(stream, length);
            if (durationSeconds <= 0) return [];

            // Sample a small decoded window at evenly spaced positions. This keeps
            // analysis fast and bounded even for multi-hundred-megabyte AIFF files.
            var peaks = new float[peakCount];
            var buffer = new float[8192];
            for (var peakIndex = 0; peakIndex < peakCount; peakIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var seconds = durationSeconds * peakIndex / peakCount;
                var position = BassNative.BASS_ChannelSeconds2Bytes(stream, seconds);
                if (!BassNative.BASS_ChannelSetPosition(stream, position, 0)) continue;
                var byteCount = BassNative.BASS_ChannelGetData(stream, buffer, (uint)(buffer.Length * sizeof(float)) | bassDataFloat);
                if (byteCount <= 0) continue;
                var sampleCount = byteCount / sizeof(float);
                for (var sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
                    peaks[peakIndex] = Math.Max(peaks[peakIndex], Math.Abs(buffer[sampleIndex]));
            }
            return peaks;
        }
        finally
        {
            BassNative.BASS_StreamFree(stream);
        }
    }

    private static partial class BassNative
    {
        [LibraryImport("bass.dll", StringMarshalling = StringMarshalling.Utf16)]
        internal static partial nint BASS_StreamCreateFile([MarshalAs(UnmanagedType.Bool)] bool memory, string file, ulong offset, ulong length, uint flags);
        [LibraryImport("bass.dll")]
        internal static partial int BASS_ChannelGetData(nint handle, [Out] float[] buffer, uint length);
        [LibraryImport("bass.dll")]
        internal static partial ulong BASS_ChannelGetLength(nint handle, uint mode);
        [LibraryImport("bass.dll")]
        internal static partial double BASS_ChannelBytes2Seconds(nint handle, ulong position);
        [LibraryImport("bass.dll")]
        internal static partial ulong BASS_ChannelSeconds2Bytes(nint handle, double position);
        [LibraryImport("bass.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool BASS_ChannelSetPosition(nint handle, ulong position, uint mode);
        [LibraryImport("bass.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool BASS_StreamFree(nint handle);
    }
}
