using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace Lintumi.Core;

/// <summary>Keeps one secret. Only its implementations know how it is protected.</summary>
public interface ISecretStore
{
    /// <summary>Null when there is none.</summary>
    byte[]? Load();

    void Save(byte[] secret);

    void Delete();
}

/// <summary>Nothing outlives the process: for tests and the demo.</summary>
public sealed class MemorySecretStore : ISecretStore
{
    private volatile byte[]? _secret;

    public byte[]? Load() => _secret;

    public void Save(byte[] secret) => _secret = secret;

    public void Delete() => _secret = null;
}

/// <summary>A file encrypted by Windows (DPAPI) for this user on this PC.</summary>
[SupportedOSPlatform("windows")]
public sealed class DpapiSecretStore(string path) : ISecretStore
{
    private static readonly byte[] Purpose = "lintumi/v1/account"u8.ToArray();

    /// <summary>Throws <see cref="CryptographicException"/> when Windows cannot open it, as with a file of another user.</summary>
    public byte[]? Load()
    {
        byte[]? data = null;
        FileRetry.Run(() => data = File.Exists(path) ? File.ReadAllBytes(path) : null);
        return data is null ? null : ProtectedData.Unprotect(data, Purpose, DataProtectionScope.CurrentUser);
    }

    /// <summary>The old secret stays whole until the new one is on the disk.</summary>
    public void Save(byte[] secret)
    {
        var data = ProtectedData.Protect(secret, Purpose, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var next = path + ".new";
        FileRetry.Run(() =>
        {
            using (var file = new FileStream(next, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                file.Write(data);
                file.Flush(flushToDisk: true);
            }

            File.Move(next, path, overwrite: true);
        });
    }

    public void Delete()
    {
        // The folder may not be there either.
        if (Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(path))))
        {
            FileRetry.Run(() => File.Delete(path));
            FileRetry.Run(() => File.Delete(path + ".new"));
        }
    }
}
