using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lintumi.Desktop.Settings;

/// <summary>
/// The user's choices: one small JSON object, read once and written whole on every change. A damaged file counts as empty,
/// since nothing in it is worth more than a few clicks. Nothing of the account is in here.
/// </summary>
public sealed class SettingsFile
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string? _path;
    private readonly JsonObject _members;

    /// <param name="path">Null keeps the choices in memory: the demo and the tests.</param>
    public SettingsFile(string? path)
    {
        _path = path;
        _members = Read(path);
    }

    public string? GetText(string key) => _members[key] is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    public bool? GetFlag(string key) => _members[key] is JsonValue value && value.TryGetValue(out bool flag) ? flag : null;

    public int? GetNumber(string key) => _members[key] is JsonValue value && value.TryGetValue(out int number) ? number : null;

    public void Set(string key, JsonNode? value)
    {
        if (JsonNode.DeepEquals(_members[key], value))
        {
            return;
        }

        if (value is null)
        {
            _members.Remove(key);
        }
        else
        {
            _members[key] = value;
        }

        Write();
    }

    private static JsonObject Read(string? path)
    {
        try
        {
            return path is not null && File.Exists(path) && JsonNode.Parse(File.ReadAllText(path)) is JsonObject members ? members : [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }

    private void Write()
    {
        if (_path is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var draft = _path + ".new";
            File.WriteAllText(draft, _members.ToJsonString(Indented));
            File.Move(draft, _path, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The choice holds until the app quits, and the next change tries again.
        }
    }
}
