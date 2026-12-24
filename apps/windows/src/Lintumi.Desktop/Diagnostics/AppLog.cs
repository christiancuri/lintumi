using System.Globalization;
using System.Text;

namespace Lintumi.Desktop.Diagnostics;

/// <summary>
/// A small log file. It holds what happened and the type of an error, never its message, which may carry an address, nor
/// anything of the user's.
/// </summary>
public sealed class AppLog(string directory)
{
    private const long MaximumSize = 256 * 1024;
    private readonly Lock _lock = new();

    public void Write(string line)
    {
        lock (_lock)
        {
            try
            {
                Directory.CreateDirectory(directory);
                var path = Path.Combine(directory, "lintumi.log");
                if (File.Exists(path) && new FileInfo(path).Length > MaximumSize)
                {
                    File.Move(path, path + ".old", overwrite: true);
                }

                File.AppendAllText(path, string.Create(CultureInfo.InvariantCulture, $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} {line}\n"));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // A log must never break what it is about.
            }
        }
    }

    public void Error(string action, Exception error) => Write($"{action}: {error.GetType().Name} 0x{error.HResult:X8}");

    /// <summary>One file per crash: types and method names, without messages or file paths.</summary>
    public void Crash(Exception error, string version)
    {
        var text = new StringBuilder("lintumi crash report\n");
        text.Append(CultureInfo.InvariantCulture, $"app: {version}\nos: {Environment.OSVersion.VersionString}\nruntime: {Environment.Version}\n");
        var depth = 0;
        for (var current = error; current is not null && depth < 8; current = current.InnerException, depth++)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n[{depth}] {current.GetType().FullName} (HResult 0x{current.HResult:X8})\n");
            foreach (var line in (current.StackTrace ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                text.Append("  ").Append(Frame(line)).Append('\n');
            }
        }

        try
        {
            Directory.CreateDirectory(directory);
            var name = string.Create(CultureInfo.InvariantCulture, $"crash-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.log");
            File.WriteAllText(Path.Combine(directory, name), text.ToString());
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            // Reporting a crash must never throw.
        }
    }

    /// <summary>Keeps "at Namespace.Type.Method(Type argument)" and drops " in C:\path\file.cs:line 12".</summary>
    internal static string Frame(string line)
    {
        var trimmed = line.Trim();
        var marker = trimmed.IndexOf(" in ", StringComparison.Ordinal);
        return marker >= 0 ? trimmed[..marker] : trimmed;
    }
}
