namespace Lintumi.Desktop.Diagnostics;

/// <summary>
/// Where the app keeps its data: <c>%LOCALAPPDATA%\lintumi Data</c>. Not <c>%LOCALAPPDATA%\Lintumi</c>: the installer owns that
/// folder and empties it.
/// </summary>
public sealed record AppPaths(string DataRoot)
{
    public const string DataFolderName = "lintumi Data";

    public string Logs => Path.Combine(DataRoot, "logs");

    public string Settings => Path.Combine(DataRoot, "settings.json");

    public static AppPaths ForCurrentUser() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), DataFolderName));
}
