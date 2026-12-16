using System.Security.Cryptography;

namespace HMobileEdite.Core;

public static class CableTransfer
{
    public static async Task<string> Copy(IAdbClient from, IAdbClient to, string[] selection,
        Action<string> progress, CancellationToken token)
    {
        if (selection.Length == 0) throw new InvalidDataException();
        var paths = selection.Select(Rules.Remote).ToArray();
        var names = paths.Select(Path.GetFileName).ToArray();
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Length)
            throw new InvalidDataException("أسماء متكررة / Duplicate names");
        long total = 0, largest = 0;
        foreach (var path in paths)
        {
            string output = await from.Run(token, "shell", $"test -f '{path}' && test ! -L '{path}' && stat -c %s '{path}'");
            long size = long.Parse(Rules.Check(output, "[0-9]+"));
            total = checked(total + size);
            largest = Math.Max(largest, size);
        }
        var dest = "/sdcard/Download/HM-" + Guid.NewGuid().ToString("N");
        if (Parse.Free(await to.Run(token, "shell", "df -k /sdcard")) < total ||
            new DriveInfo(Path.GetPathRoot(Path.GetTempPath())!).AvailableFreeSpace < largest)
            throw new IOException("المساحة غير كافية / Insufficient space");
        await to.Run(token, "shell", $"mkdir '{dest}'");
        var staging = Directory.CreateTempSubdirectory("hm-");
        try
        {
            var local = Path.Combine(staging.FullName, "payload");
            for (int i = 0; i < paths.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                var target = dest + "/" + names[i];
                progress($"{i + 1}/{paths.Length} • {names[i]}");
                await from.Run(token, "pull", paths[i], local);
                string hash;
                await using (var stream = File.OpenRead(local))
                    hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, token));
                var source = await from.Run(token, "shell", $"sha256sum '{paths[i]}'");
                if (!source.StartsWith(hash + " ", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(paths[i]);
                await to.Run(token, "push", local, target + ".partial");
                var actual = await to.Run(token, "shell", $"sha256sum '{target}.partial'");
                if (!actual.StartsWith(hash + " ", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(target);
                await to.Run(token, "shell", $"mv '{target}.partial' '{target}'");
                File.Delete(local);
            }
            return dest;
        }
        finally { staging.Delete(true); }
    }
}
