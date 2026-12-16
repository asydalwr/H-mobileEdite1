using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
namespace HMobileEdite.Core;
public record Pair(int v, Guid sid, string host, int port, string fp, long exp)
{
    public static string Code() => RandomNumberGenerator.GetInt32(1000000).ToString("D6");
    public static Pair Create(string host, string fingerprint) => new(1, Guid.NewGuid(), host, 29117, fingerprint, DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds());
    public string Encode() => "HM1:" + Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(this)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    public static Pair Parse(string text)
    {
        if (!text.StartsWith("HM1:", StringComparison.Ordinal) || text.Length > 2048) throw new InvalidDataException();
        var b = text[4..].Replace('-', '+').Replace('_', '/');
        var p = JsonSerializer.Deserialize<Pair>(Convert.FromBase64String(b.PadRight((b.Length + 3) / 4 * 4, '=')))!;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (p.v != 1 || p.sid == Guid.Empty || p.port != 29117 || p.exp <= now || p.exp > now + 300) throw new InvalidDataException();
        Rules.Check(p.fp, "[a-fA-F0-9]{64}"); Rules.Serial(p.host); return p;
    }
}
public record Item(string kind, string path, long size, long mtime, string sha256);
public static class Protocol
{
    public static long Measure(IEnumerable<Item> items, long free)
    {
        long total = 0; var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var i in items)
        {
            if (i.size < 0 || !paths.Add(Rules.Relative(i.path))) throw new InvalidDataException();
            Rules.Check(i.sha256, "[a-fA-F0-9]{64}");
            total = checked(total + i.size);
        }
        return total <= free ? total : throw new IOException("المساحة غير كافية / Insufficient space");
    }
    public const int Chunk = 262144;
    public static void Write(Stream stream, byte[] data)
    {
        if (data.Length > Chunk) throw new InvalidDataException();
        Span<byte> header = stackalloc byte[4]; BinaryPrimitives.WriteInt32BigEndian(header, data.Length); stream.Write(header); stream.Write(data);
    }
    public static byte[] Read(Stream stream)
    {
        Span<byte> header = stackalloc byte[4]; stream.ReadExactly(header); int n = BinaryPrimitives.ReadInt32BigEndian(header);
        if (n is < 0 or > Chunk) throw new InvalidDataException();
        byte[] data = new byte[n]; stream.ReadExactly(data); return data;
    }
    public static string[] Cards(string vcf) => vcf.Replace("\r", "").Split("END:VCARD", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Select(c => c.StartsWith("BEGIN:VCARD\n", StringComparison.Ordinal) ? c + "\r\nEND:VCARD\r\n" : throw new InvalidDataException()).Distinct().ToArray();
    public static string[] Extract(string zip, string destination)
    {
        using var z = ZipFile.OpenRead(zip);
        var files = new List<string>(); long total = 0;
        foreach (var e in z.Entries.Where(e => e.Name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)))
        {
            Rules.Relative(e.FullName);
            if (files.Count >= 128 || (total = checked(total + e.Length)) > 4294967296) throw new InvalidDataException();
            var path = Path.Combine(destination, e.Name); e.ExtractToFile(path); files.Add(path);
        }
        return files.Count > 0 ? files.ToArray() : throw new InvalidDataException();
    }
}
public record HistoryEntry(DateTimeOffset At, string Number, string Text);
public record History(HistoryEntry[] Messages, HistoryEntry[] Calls)
{
    public void Save(string file)
    {
        using var z = ZipFile.Open(file, ZipArchiveMode.Create);
        void Put(string name, string body) { using var w = new StreamWriter(z.CreateEntry(name).Open()); w.Write(body); }
        Put("manifest.json", "{\"v\":1}");
        Put("messages.jsonl", string.Join('\n', Messages.Select(m => JsonSerializer.Serialize(m))));
        Put("calls.jsonl", string.Join('\n', Calls.Select(m => JsonSerializer.Serialize(m))));
    }
    public static History Load(string file)
    {
        using var z = ZipFile.OpenRead(file);
        string Get(string name)
        {
            var e = z.GetEntry(name) ?? throw new InvalidDataException();
            if (e.Length > 64 * 1024 * 1024) throw new InvalidDataException();
            using var r = new StreamReader(e.Open()); return r.ReadToEnd();
        }
        if (JsonSerializer.Deserialize<JsonElement>(Get("manifest.json")).GetProperty("v").GetInt32() != 1) throw new InvalidDataException();
        HistoryEntry[] Rows(string name) => Get(name).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(s => JsonSerializer.Deserialize<HistoryEntry>(s) ?? throw new InvalidDataException()).ToArray();
        return new(Rows("messages.jsonl"), Rows("calls.jsonl"));
    }
}
