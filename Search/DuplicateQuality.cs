using System.Buffers.Binary;
using System.Data;

namespace MyLibrary.Search;

internal static class DuplicateQuality
{
    public const string Lower="Lägre kvalitet", Better="Bättre kvalitet";

    public static List<string> Find(DataTable rows,bool better,CancellationToken token)
    {
        var result=new List<string>();
        foreach(var group in rows.AsEnumerable().GroupBy(r=>r.Field<long>("Dublettgrupp"))){
            token.ThrowIfCancellationRequested();
            var paths=group.Select(r=>(string)r["Sökväg"]).ToArray();
            bool hasWave=paths.Any(p=>Path.GetExtension(p).Equals(".wav",StringComparison.OrdinalIgnoreCase));
            if(paths.Select(Path.GetExtension).Distinct(StringComparer.OrdinalIgnoreCase).Count()==1)continue;
            var candidates=new List<(string Path,int Rank)>();
            foreach(var path in paths){
                token.ThrowIfCancellationRequested();
                int rank=Rank(path,hasWave);
                if(rank<0){candidates.Clear();break;}
                candidates.Add((path,rank));
            }
            if(candidates.Count==0)continue;
            int best=candidates.Max(c=>c.Rank);
            if(candidates.All(c=>c.Rank==best))continue;
            result.AddRange(candidates.Where(c=>(c.Rank==best)==better).Select(c=>c.Path));
        }
        return result;
    }

    static int Rank(string path,bool hasWave)
    {
        switch(Path.GetExtension(path).ToLowerInvariant()){
            case ".mp3":return 0;
            case ".wav":return 2;
            case ".aif":
                try{
                    if(!UncompressedAiff(path))return -1;
                    if(!hasWave)return 1;
                    if(path.EndsWith("_pn.aif",StringComparison.OrdinalIgnoreCase))return 3;
                    using var audio=TagLib.File.Create(path,TagLib.ReadStyle.None);
                    var id3=audio.GetTag(TagLib.TagTypes.Id3v2,false)??audio.GetTag(TagLib.TagTypes.Id3v1,false);
                    return id3 is {IsEmpty:false}?3:1;
                }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException){return -1;}
            default:return -1;
        }
    }

    static bool UncompressedAiff(string path)
    {
        using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        Span<byte> header=stackalloc byte[12];
        stream.ReadExactly(header);
        if(!header[..4].SequenceEqual("FORM"u8))return false;
        if(header[8..].SequenceEqual("AIFF"u8))return true;
        if(!header[8..].SequenceEqual("AIFC"u8))return false;
        while(stream.Position+8<=stream.Length){
            stream.ReadExactly(header[..8]);
            long size=BinaryPrimitives.ReadUInt32BigEndian(header[4..8]);
            if(size>stream.Length-stream.Position)return false;
            if(header[..4].SequenceEqual("COMM"u8)){
                if(size<22)return false;
                stream.Seek(18,SeekOrigin.Current);
                stream.ReadExactly(header[..4]);
                return header[..4].SequenceEqual("NONE"u8) || header[..4].SequenceEqual("sowt"u8) || header[..4].SequenceEqual("twos"u8);
            }
            stream.Seek(size+(size%2),SeekOrigin.Current);
        }
        return false;
    }
}
