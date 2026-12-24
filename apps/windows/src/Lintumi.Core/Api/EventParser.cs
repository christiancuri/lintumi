using System.Text;

namespace Lintumi.Core;

internal sealed record ServerEvent(string Name, string Data);

/// <summary>Reads <c>text/event-stream</c>, in pieces of any size.</summary>
internal sealed class EventParser
{
    /// <summary>Events are tiny: more than this is not one.</summary>
    private const int Limit = 1024 * 1024;

    private readonly List<byte> _line = [];
    private readonly List<string> _data = [];
    private string _name = "";
    private int _size;

    public IReadOnlyList<ServerEvent> Push(ReadOnlySpan<byte> chunk)
    {
        var events = new List<ServerEvent>();
        while (chunk.IndexOf((byte)'\n') is >= 0 and var end)
        {
            Append(chunk[..end]);
            chunk = chunk[(end + 1)..];
            var line = Encoding.UTF8.GetString([.. _line]);
            _line.Clear();
            if (Read(line.EndsWith('\r') ? line[..^1] : line) is { } found)
            {
                events.Add(found);
            }
        }

        Append(chunk);
        return events;
    }

    private void Append(ReadOnlySpan<byte> bytes)
    {
        _size += bytes.Length;
        if (_size > Limit)
        {
            throw ApiException.BadResponse();
        }

        _line.AddRange(bytes);
    }

    private ServerEvent? Read(string line)
    {
        if (line.Length == 0)
        {
            var done = _data.Count == 0 ? null : new ServerEvent(_name, string.Join('\n', _data));
            _name = "";
            _data.Clear();
            _size = 0;
            return done;
        }

        // A line that starts with a colon, a ping, has an empty field.
        var colon = line.IndexOf(':', StringComparison.Ordinal);
        var field = colon < 0 ? line : line[..colon];
        var value = colon < 0 ? "" : line[(colon + 1)..];
        value = value.StartsWith(' ') ? value[1..] : value;
        switch (field)
        {
            case "event":
                _name = value;
                break;
            case "data":
                _data.Add(value);
                break;
        }

        return null;
    }
}
