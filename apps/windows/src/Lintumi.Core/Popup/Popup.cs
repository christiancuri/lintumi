namespace Lintumi.Core;

/// <summary>Where the pop-up sits on the screen.</summary>
public enum PopupPosition
{
    TopCenter,
    TopRight,
    BottomCenter,
    BottomRight,
}

/// <summary>In screen coordinates: the origin is at the top left, and y grows down.</summary>
public readonly record struct ScreenRect(double X, double Y, double Width, double Height);

public static class PopupPlacement
{
    public const double Edge = 40;
    public const double Side = 16;

    /// <summary>The top left corner of a card inside <paramref name="area"/>, the screen without the taskbar.</summary>
    /// <param name="scale">Pixels of the screen for each unit of the design: 1.5 at 150%. The area and the size are in pixels.</param>
    public static (double X, double Y) Origin(ScreenRect area, double width, double height, PopupPosition position, double scale = 1)
    {
        double edge = Edge * scale, side = Side * scale;
        var x = position is PopupPosition.TopCenter or PopupPosition.BottomCenter
            ? area.X + ((area.Width - width) / 2)
            : area.X + area.Width - width - side;
        var y = position switch
        {
            PopupPosition.TopCenter => area.Y + edge,
            PopupPosition.TopRight => area.Y + side,
            _ => area.Y + area.Height - height - edge,
        };
        return (x, y);
    }
}

/// <summary>How long the card stays. The pointer over it stops the clock.</summary>
public sealed class PopupClock(DateTimeOffset now, TimeSpan? duration = null)
{
    /// <summary>What the settings offer, in seconds.</summary>
    public static readonly IReadOnlyList<int> Choices = [5, 10, 20, 30, 60];

    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(10);

    /// <summary>Leaves time to read on after the pointer goes.</summary>
    public static readonly TimeSpan AtLeast = TimeSpan.FromSeconds(2);

    private TimeSpan _left = duration ?? Duration;
    private DateTimeOffset? _runningSince = now;

    public bool IsPaused => _runningSince is null;

    public void Pause(DateTimeOffset now)
    {
        _left = Remaining(now);
        _runningSince = null;
    }

    public void Resume(DateTimeOffset now)
    {
        if (IsPaused)
        {
            _left = _left > AtLeast ? _left : AtLeast;
            _runningSince = now;
        }
    }

    public TimeSpan Remaining(DateTimeOffset now)
    {
        var left = _runningSince is { } since ? _left - (now - since) : _left;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }
}

/// <summary>Which texts deserve the pop-up.</summary>
public static class PopupRule
{
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(120);

    /// <param name="isKnown">This PC had the text already.</param>
    /// <param name="isHistory">It came with the first read of the account.</param>
    public static bool IsFresh(Message message, bool isKnown, bool isHistory, DateTimeOffset now) =>
        message is { Direction: Direction.Incoming, Read: false } && !isKnown && !isHistory
        && (now - UnixTime.FromMilliseconds(message.At)).Duration() <= Window;

    /// <summary>It came while this PC was away: worth a count, not a pop-up.</summary>
    /// <param name="historyEnd">When the first read of the account ended. What is older is history that the phone still sends.</param>
    public static bool IsLate(Message message, bool isKnown, bool isHistory, DateTimeOffset now, DateTimeOffset historyEnd) =>
        message is { Direction: Direction.Incoming, Read: false } && !isKnown && !isHistory
        && UnixTime.FromMilliseconds(message.At) is var at && now - at > Window && at > historyEnd;
}
