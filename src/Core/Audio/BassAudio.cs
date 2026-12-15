using System.ComponentModel;
using System.Runtime.InteropServices;

namespace MyLibrary.Audio;

internal sealed partial class BassAudio : IPreviewAudio
{
    private const uint BassUnicode = 0x80000000;
    private nint _stream;
    private bool _disposed;

    static readonly object DeviceLock = new();
    static bool initialized;
    internal static int Device { get; private set; } = -1;
    internal static bool DeviceInUse { get { lock(DeviceLock) return initialized; } }
    internal static void SelectDevice(int device)
    {
        lock(DeviceLock) {
            if(initialized) throw new InvalidOperationException("Ljudenheten används redan.");
            Device=device;
        }
    }
    internal static IEnumerable<(int Id,string Name)> Devices()
    {
        yield return (-1,"Windows standardljudenhet");
        for(int i=1;BassNative.BASS_GetDeviceInfo(i,out var info);i++)
            if((info.Flags&1)!=0) yield return (i,Marshal.PtrToStringUTF8(info.Name)??$"Enhet {i}");
    }
    int IPreviewAudio.Device => Device;
    bool IPreviewAudio.DeviceInUse => DeviceInUse;
    IEnumerable<(int Id,string Name)> IPreviewAudio.Devices() => Devices();
    void IPreviewAudio.SelectDevice(int device) => SelectDevice(device);
    Task<float[]> IPreviewAudio.GetWaveformAsync(string path,CancellationToken token) => WaveformCache.GetAsync(path,token);
    [StructLayout(LayoutKind.Sequential)]
    internal struct DeviceInfo { public nint Name,Driver; public uint Flags; }
    // Both playback and background decoding use one process-wide output device.
    internal static void EnsureDevice()
    {
        lock (DeviceLock)
        {
            if (initialized) return;
            if (!BassNative.BASS_Init(Device, 44_100, 0, nint.Zero, nint.Zero))
                throw BassError("initialisera ljudenheten");
            initialized = true;
            AppDomain.CurrentDomain.ProcessExit += (_,_)=>BassNative.BASS_Free();
        }
    }
    public TimeSpan Position
    {
        get
        {
            EnsureStream();
            var position = BassNative.BASS_ChannelGetPosition(_stream, 0);
            return TimeSpan.FromSeconds(Math.Max(0, BassNative.BASS_ChannelBytes2Seconds(_stream, position)));
        }
    }

    public bool IsPlaying => _stream != nint.Zero && BassNative.BASS_ChannelIsActive(_stream) == 1;

    public TimeSpan Open(string filePath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsureDevice();
        FreeStream();
        _stream = BassNative.BASS_StreamCreateFile(false, BassFilePath.Prepare(filePath), 0, 0, BassUnicode);
        if (_stream == nint.Zero) throw BassError($"open '{filePath}'");
        var length = BassNative.BASS_ChannelGetLength(_stream, 0);
        var seconds = BassNative.BASS_ChannelBytes2Seconds(_stream, length);
        return TimeSpan.FromSeconds(Math.Max(0, seconds));
    }

    public void Seek(TimeSpan position)
    {
        EnsureStream();
        var bytePosition = BassNative.BASS_ChannelSeconds2Bytes(_stream, position.TotalSeconds);
        if (!BassNative.BASS_ChannelSetPosition(_stream, bytePosition, 0)) throw BassError("seek");
    }

    public void Play()
    {
        EnsureStream();
        if (!BassNative.BASS_ChannelPlay(_stream, false)) throw BassError("start playback");
    }

    public void Pause()
    {
        EnsureStream();
        if (!BassNative.BASS_ChannelPause(_stream)) throw BassError("pause playback");
    }

    public void Stop()
    {
        if (_stream != nint.Zero) BassNative.BASS_ChannelStop(_stream);
    }

    public void Close()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Stop();
        FreeStream();
    }

    public void Dispose()
    {
        if (_disposed) return;
        FreeStream();

        _disposed = true;
        GC.SuppressFinalize(this);
    }

    private void EnsureStream()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_stream == nint.Zero) throw new InvalidOperationException("No track is loaded.");
    }

    private void FreeStream()
    {
        if (_stream == nint.Zero) return;
        BassNative.BASS_StreamFree(_stream);
        _stream = nint.Zero;
    }

    private static Win32Exception BassError(string operation) =>
        new(BassNative.BASS_ErrorGetCode(), $"BASS could not {operation}.");

    private static partial class BassNative
    {
        [LibraryImport("bass.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool BASS_Init(int device, uint frequency, uint flags, nint window, nint dsguid);
        [LibraryImport("bass.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool BASS_Free();
        [LibraryImport("bass.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool BASS_GetDeviceInfo(int device,out DeviceInfo info);
        [LibraryImport("bass.dll", StringMarshalling = StringMarshalling.Utf16)]
        internal static partial nint BASS_StreamCreateFile([MarshalAs(UnmanagedType.Bool)] bool memory, string file, ulong offset, ulong length, uint flags);
        [LibraryImport("bass.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool BASS_StreamFree(nint handle);
        [LibraryImport("bass.dll")]
        internal static partial ulong BASS_ChannelGetLength(nint handle, uint mode);
        [LibraryImport("bass.dll")]
        internal static partial ulong BASS_ChannelGetPosition(nint handle, uint mode);
        [LibraryImport("bass.dll")]
        internal static partial double BASS_ChannelBytes2Seconds(nint handle, ulong position);
        [LibraryImport("bass.dll")]
        internal static partial ulong BASS_ChannelSeconds2Bytes(nint handle, double position);
        [LibraryImport("bass.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool BASS_ChannelSetPosition(nint handle, ulong position, uint mode);
        [LibraryImport("bass.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool BASS_ChannelPlay(nint handle, [MarshalAs(UnmanagedType.Bool)] bool restart);
        [LibraryImport("bass.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool BASS_ChannelPause(nint handle);
        [LibraryImport("bass.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool BASS_ChannelStop(nint handle);
        [LibraryImport("bass.dll")]
        internal static partial uint BASS_ChannelIsActive(nint handle);
        [LibraryImport("bass.dll")]
        internal static partial int BASS_ErrorGetCode();
    }
}
