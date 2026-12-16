using Xunit;
using HMobileEdite.Core;
using System.IO.Compression;
using System.Text.Json;
public class Checks
{
    [Theory]
    [InlineData("x;y")]
    [InlineData("-a")]
    [InlineData("a.x\n")]
    [InlineData("a b")]
    [InlineData("a..b")]
    public void Injection(string s) => Assert.Throws<InvalidDataException>(() => Rules.Package(s));
    [Theory]
    [InlineData("../x")]
    [InlineData("/etc")]
    [InlineData(@"a\b")]
    [InlineData("NUL.txt")]
    [InlineData("a/$x")]
    public void Traversal(string s) => Assert.Throws<InvalidDataException>(() => Rules.Relative(s));
    [Fact]
    public void Fixtures()
    {
        Assert.Equal("offline", Parse.Devices("List of devices attached\n123\toffline\n").Single().State);
        Assert.Contains("x.y", Parse.Packages("package:x.y\r\n"));
        Assert.Equal("a.b", Parse.Foreground("mCurrentFocus=Window{12 u0 a.b/.Ad}"));
        Assert.Equal(2048, Parse.Free("/dev/x 10 8 2 80% /data"));
        Assert.Single(Parse.Events("ANR in x\nok"));
    }
    [Fact]
    public void Critical()
    {
        Assert.Throws<InvalidOperationException>(() => Rules.Protect("x.y", "x.y"));
        Assert.Throws<InvalidOperationException>(() => Rules.Protect("com.android.phone", "x.y"));
    }
    [Fact]
    public void Score()
    {
        var f = Finding.Evaluate(false, true, true, true, true, null, null, true);
        Assert.Equal(100, f.Score); Assert.Equal(3, f.Band); Assert.Contains("Overlay +15", f.Reasons);
        Assert.Equal(0, Finding.Evaluate(true, false, null, null, null, null, "com.android.vending", false).Score);
    }
    [Fact]
    public void LedgerIsolation()
    {
        var file = Path.GetRandomFileName(); var l = new Ledger(file);
        try
        {
            l.Record("phone", 0, "app", true); Assert.Empty(l.Frozen("phone", 1)); Assert.Single(new Ledger(file).Frozen("phone", 0));
            l.Record("phone", 0, "app", false); Assert.Empty(l.Frozen("phone", 0));
        }
        finally { File.Delete(file); }
    }
    [Fact]
    public void Pairing()
    {
        var p = Pair.Create("192.168.1.2", Rules.Hash("fp")); Assert.Equal(p, Pair.Parse(p.Encode()));
        Assert.Throws<InvalidDataException>(() => Pair.Parse((p with { exp = 1 }).Encode()));
        Assert.Matches("^[0-9]{6}$", Pair.Code());
    }
    [Fact]
    public void Frames()
    {
        using var stream = new MemoryStream(); Item[] a = [new("files", "folder/a.jpg", 20, 1, Rules.Hash("x"))];
        Protocol.Write(stream, JsonSerializer.SerializeToUtf8Bytes(a)); stream.Position = 0;
        Assert.Equal(a, JsonSerializer.Deserialize<Item[]>(Protocol.Read(stream)));
        Assert.Throws<IOException>(() => Protocol.Measure(a, 19)); Assert.Equal(20, Protocol.Measure(a, 20));
        Assert.Throws<InvalidDataException>(() => Protocol.Write(stream, new byte[262145]));
    }
    [Fact]
    public void Archive()
    {
        var file = Path.GetRandomFileName(); var h = new History([new(DateTimeOffset.UtcNow, "1", "مرحبا")], []);
        try { h.Save(file); Assert.Equal(h.Messages, History.Load(file).Messages); } finally { File.Delete(file); }
    }
    [Fact]
    public void Xapk()
    {
        var file = Path.GetRandomFileName(); try
        {
            using (var z = ZipFile.Open(file, ZipArchiveMode.Create)) z.CreateEntry("../invalid.apk");
            Assert.Throws<InvalidDataException>(() => Protocol.Extract(file, "."));
        }
        finally { File.Delete(file); }
    }
    [Fact] public void Merge() => Assert.Single(Protocol.Cards("BEGIN:VCARD\nFN:A\nEND:VCARD\nBEGIN:VCARD\nFN:A\nEND:VCARD"));
    [Theory]
    [InlineData(19, 0)]
    [InlineData(20, 1)]
    [InlineData(39, 1)]
    [InlineData(40, 2)]
    [InlineData(69, 2)]
    [InlineData(70, 3)]
    public void Boundaries(int score, int band) => Assert.Equal(band, new Finding(score, "").Band);

    [Fact]
    public void NoAbsoluteOrEscapedPath()
    {
        Assert.Equal("/sdcard/صوري/123.jpg", Rules.Remote("/sdcard/صوري/123.jpg"));
        Assert.Throws<InvalidDataException>(() => Rules.Remote("/sdcard/../data"));
        Assert.Throws<InvalidDataException>(() => Rules.Remote("/sdcard/a' ; id"));
    }
    [Fact]
    public void MalformedFrame()
    {
        Assert.Throws<InvalidDataException>(() => Protocol.Read(new MemoryStream([255,255,255,255])));
        Assert.Throws<EndOfStreamException>(() => Protocol.Read(new MemoryStream([0,0,0,2,1])));
    }
    [Fact]
    public void DuplicateFile()
    {
        var item = new Item("files", "a.txt", 1, 0, Rules.Hash("a"));
        Assert.Throws<InvalidDataException>(() => Protocol.Measure([item,item with {path="A.TXT"}],10));
    }
    [Fact]
    public void ComponentEvidenceUsesExactPackageNames()
    {
        var seen = Parse.Components("  com.vendor.home/.Home\r\norg.sample.reader/.Assist:net.mail/.Inbox\ncom.vendor.home/.Other");
        Assert.Equal(3, seen.Count);
        Assert.Contains("net.mail", seen);
        Assert.Contains("org.sample.reader", seen);
        Assert.DoesNotContain("sample.reader", seen);
        Assert.DoesNotContain("home", seen);
    }
}
