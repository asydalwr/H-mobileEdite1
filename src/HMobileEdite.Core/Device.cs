using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
namespace HMobileEdite.Core;

public static class Rules
{
    public static string Check(string input, string pattern) =>
        input.Length <= 1024 && Regex.IsMatch(input, @"\A(?:" + pattern + @")\z", RegexOptions.NonBacktracking)
        ? input : throw new InvalidDataException("Invalid input");
    public static string Package(string p) => Check(p, @"[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)*");
    public static string Serial(string s) => Check(s, @"[A-Za-z0-9][A-Za-z0-9_.:-]*");
    public static string Relative(string path)
    {
        foreach (var part in path.Split('/'))
        {
            Check(part, @"[\p{L}\p{M}\p{N} _().+-]+");
            if (part.EndsWith('.') || part.EndsWith(' ') || Regex.IsMatch(part, @"^(CON|AUX|PRN|NUL|LPT\d|COM\d)(\.|$)", RegexOptions.IgnoreCase)) throw new InvalidDataException();
        }
        return path;
    }
    public static string Remote(string path) => path == "/sdcard" ? path :
        path.StartsWith("/sdcard/", StringComparison.Ordinal) ? "/sdcard/" + Relative(path[8..]) : throw new InvalidDataException();
    public static void Protect(string p, string home)
    {
        Package(p);
        if (string.IsNullOrWhiteSpace(home) || p == home || p is "android" or "com.android.systemui" or "com.android.phone" or "com.android.settings" or "com.android.providers.settings" or "com.android.permissioncontroller" or "com.google.android.permissioncontroller" or "com.android.packageinstaller" or "com.google.android.gms" or "com.android.providers.telephony" or "com.android.shell")
            throw new InvalidOperationException("محمي أو المشغّل مجهول / Protected or launcher unknown: " + p);
    }
    public static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
}
public record Device(string Serial, string State);
public static class Parse
{
    public static Device[] Devices(string s) => Regex.Matches(s, @"(?m)^([\w.:-]+)\s+(device|unauthorized|offline|recovery|sideload)\b").Select(m => new Device(m.Groups[1].Value, m.Groups[2].Value)).ToArray();
    public static HashSet<string> Packages(string s) => Regex.Matches(s, @"(?m)^package:([\w.]+)(?=\s|$)").Select(m => Rules.Package(m.Groups[1].Value)).ToHashSet();
    public static HashSet<string> Components(string dump) => Regex.Matches(dump, @"(?<![\w.])([A-Za-z][\w.]*)/[.\w$]+").Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
    public static string Foreground(string s) => Regex.Match(s, @"(?:mCurrentFocus|topResumedActivity|mResumedActivity).*?([\w.]+)/([\w.$]+)").Groups[1].Value;
    public static string[] Events(string s) => s.Split('\n').Where(l => Regex.IsMatch(l, "ANR in|Input dispatching timed out|InputDispatcher.*(channel|dropped|blocked)|ActivityTaskManager.*START ", RegexOptions.IgnoreCase)).ToArray();
    public static long Free(string df) => checked(long.Parse(Regex.Match(df, @"(?m)^\S+\s+\d+\s+\d+\s+(\d+)\s+\d+%").Groups[1].Value) * 1024);
}
public record Finding(int Score, string Reasons)
{
    public int Band => Score >= 70 ? 3 : Score >= 40 ? 2 : Score >= 20 ? 1 : 0;
    public static Finding Evaluate(bool arabic, bool foreground, bool? access, bool? admin, bool? overlay, bool? hidden, string? installer, bool? recent, int visits = 0, int seconds = 0, bool ad = false)
    {
        var why = new List<string>(); int score = 0;
        void Add(bool? flag, int n, string ar, string en)
        {
            if (flag == false) return;
            why.Add((arabic ? ar : en) + (flag == null ? " ?" : " +" + n)); if (flag == true) score += n;
        }
        Add(foreground, 40, "ظهور", "Foreground"); Add(access, 20, "وصول", "Accessibility"); Add(admin, 20, "مسؤول", "Admin");
        Add(overlay, 15, "تراكب", "Overlay"); Add(hidden, 15, "بلا أيقونة", "No launcher");
        Add(installer != "com.android.vending", installer == null ? 5 : 15, installer == null ? "مثبّت مجهول" : "خارج المتجر", installer == null ? "Unknown installer" : "Outside Play");
        Add(recent, 10, "حديث", "Recent"); Add(visits >= 3, 20, "ظهور متكرر", "Repeated"); Add(seconds >= 10, 10, "مدة", "Dwell"); Add(ad, 10, "نشاط إعلاني", "Ad activity");
        return new(Math.Min(score, 100), string.Join(" · ", why));
    }
}
public record Change(string Device, int User, string Package, bool Frozen, DateTimeOffset At);
public class Ledger(string file)
{
    public Change[] Read() => File.Exists(file) ? JsonSerializer.Deserialize<Change[]>(File.ReadAllText(file))! : [];
    public string[] Frozen(string serial, int user) => Read().Where(c => c.Device == Rules.Hash(serial) && c.User == user).GroupBy(c => c.Package).Where(g => g.Last().Frozen).Select(g => g.Key).ToArray();
    public void Record(string serial, int user, string p, bool frozen)
    {
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(Read().Append(new Change(Rules.Hash(serial), user, Rules.Package(p), frozen, DateTimeOffset.UtcNow))));
        File.Move(file + ".tmp", file, true);
    }
}
public interface IAdbClient { Task<string> Run(CancellationToken token, params string[] args); }
public class Adb(string exe, string? serial = null) : IAdbClient
{
    public async Task<string> Run(CancellationToken token, params string[] args)
    {
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8 };
        if (serial != null) { start.ArgumentList.Add("-s"); start.ArgumentList.Add(Rules.Serial(serial)); }
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var proc = Process.Start(start)!;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(args[0] is "pull" or "push" or "install" or "install-multiple" ? 30 : 1));
        using var reg = timeout.Token.Register(() => { try { proc.Kill(true); } catch (InvalidOperationException) { } });
        var output = proc.StandardOutput.ReadToEndAsync(); var err = proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync(timeout.Token);
        var result = (await output).Trim();
        if (proc.ExitCode != 0 || result.StartsWith("Failure [", StringComparison.Ordinal)) throw new IOException((await err) + " " + result);
        return result;
    }
}
