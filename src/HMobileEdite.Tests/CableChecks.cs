using HMobileEdite.Core;
using Xunit;

public class CableChecks
{
    sealed class Phone(bool corrupt = false) : IAdbClient
    {
        public bool Published;
        public string? Staging;
        public Task<string> Run(CancellationToken token, params string[] args)
        {
            if (args[0] == "pull")
            {
                Staging = args[2];
                File.WriteAllText(Staging, "photo");
            }
            var command = args[1];
            if (command.StartsWith("mv ")) Published = true;
            if (command.StartsWith("df ")) return Task.FromResult("/dev/test 20 1 19 5% /data");
            if (command.StartsWith("test ")) return Task.FromResult("5");
            if (command.StartsWith("sha256sum ")) return Task.FromResult(Rules.Hash(corrupt ? "other" : "photo") + "  image");
            return Task.FromResult("");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VerifyBeforeRename(bool corrupt)
    {
        var from = new Phone();
        var to = new Phone(corrupt);
        var copy = CableTransfer.Copy(from, to, ["/sdcard/DCIM/photo.jpg"], _ => { }, default);
        if (corrupt) await Assert.ThrowsAsync<InvalidDataException>(() => copy);
        else Assert.StartsWith("/sdcard/Download/HM-", await copy);
        Assert.Equal(!corrupt, to.Published);
        Assert.NotNull(from.Staging);
        Assert.False(File.Exists(from.Staging));
    }
}
