namespace Lintumi.Core.Tests;

public sealed class PopupTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    [Fact]
    public void Only_texts_that_just_came_in()
    {
        static bool Fresh(double age, bool read = false, Direction direction = Direction.Incoming, bool known = false, bool history = false) =>
            PopupRule.IsFresh(
                new Message
                {
                    Id = "m",
                    ConversationId = "c",
                    Direction = direction,
                    At = Now.AddSeconds(-age).ToUnixTimeMilliseconds(),
                    Read = read,
                    Status = MessageStatus.Received,
                    Payload = "",
                    Seq = 1,
                },
                known,
                history,
                Now);
        Assert.True(Fresh(5));
        Assert.True(Fresh(-20), "the phone's clock may run ahead");
        Assert.False(Fresh(121));
        Assert.False(Fresh(-300));
        Assert.False(Fresh(5, read: true));
        Assert.False(Fresh(5, direction: Direction.Outgoing));
        Assert.False(Fresh(5, known: true));
        Assert.False(Fresh(5, history: true));
    }

    [Fact]
    public void Late_texts_are_new_ones_that_nobody_saw()
    {
        static bool Late(double age, bool read = false, Direction direction = Direction.Incoming, bool known = false, bool history = false) =>
            PopupRule.IsLate(
                new Message
                {
                    Id = "m",
                    ConversationId = "c",
                    Direction = direction,
                    At = Now.AddSeconds(-age).ToUnixTimeMilliseconds(),
                    Read = read,
                    Status = MessageStatus.Received,
                    Payload = "",
                    Seq = 1,
                },
                known,
                history,
                Now,
                historyEnd: Now.AddHours(-1));
        Assert.True(Late(121));
        Assert.False(Late(60), "it gets a pop-up");
        Assert.False(Late(3601), "from before the PC was linked");
        Assert.False(Late(600, read: true));
        Assert.False(Late(600, direction: Direction.Outgoing));
        Assert.False(Late(600, known: true));
        Assert.False(Late(600, history: true));
    }

    [Fact]
    public void The_pointer_stops_the_clock()
    {
        var clock = new PopupClock(Now, TimeSpan.FromSeconds(9));
        double Left(double at) => clock.Remaining(Now.AddSeconds(at)).TotalSeconds;
        Assert.Equal(5, Left(4));
        clock.Pause(Now.AddSeconds(4));
        Assert.True(clock.IsPaused);
        Assert.Equal(5, Left(60));
        clock.Resume(Now.AddSeconds(60));
        Assert.Equal(3, Left(62));
        clock.Pause(Now.AddSeconds(64.5));
        clock.Resume(Now.AddSeconds(70));
        Assert.Equal(2, Left(70));
        Assert.Equal(0, Left(100));
    }

    [Fact]
    public void Placement()
    {
        var area = new ScreenRect(1440, 25, 1440, 805);
        (double X, double Y) Origin(PopupPosition position) => PopupPlacement.Origin(area, 360, 76, position);
        Assert.Equal((1980, 714), Origin(PopupPosition.BottomCenter));
        Assert.Equal((2504, 714), Origin(PopupPosition.BottomRight));
        Assert.Equal((1980, 65), Origin(PopupPosition.TopCenter));
        Assert.Equal((2504, 41), Origin(PopupPosition.TopRight));
        Assert.Equal((2308, 57), PopupPlacement.Origin(area, 540, 114, PopupPosition.TopRight, scale: 2));
    }

    [Fact]
    public async Task The_clipboard_is_cleared()
    {
        var board = new Board();
        new CodeClipboard(board).Copy("482913", after: TimeSpan.FromMilliseconds(50));
        Assert.Equal("482913", board.Text);
        await Until(() => board.Text is null);
    }

    [Fact]
    public async Task The_clipboard_is_left_alone_when_it_changed()
    {
        var board = new Board();
        var clipboard = new CodeClipboard(board);
        clipboard.Copy("482913", after: TimeSpan.FromMilliseconds(50));
        board.SetSecret("something else");
        await Task.Delay(300);
        clipboard.ClearNow();
        Assert.Equal("something else", board.Text);
        clipboard.Copy("482913", clears: false);
        clipboard.ClearNow();
        Assert.Equal("482913", board.Text);
    }

    [Fact]
    public async Task A_busy_clipboard_is_tried_again()
    {
        var board = new Board { Refusals = 1 };
        new CodeClipboard(board).Copy("482913", after: TimeSpan.FromMilliseconds(10));
        await Until(() => board.Text is null);
        Assert.Equal(0, board.Refusals);
    }

    [Fact]
    public async Task A_second_code_starts_the_time_again()
    {
        var board = new Board();
        var clipboard = new CodeClipboard(board);
        clipboard.Copy("111222", after: TimeSpan.FromMilliseconds(50));
        clipboard.Copy("333444", after: TimeSpan.FromHours(1));
        await Task.Delay(300);
        Assert.Equal("333444", board.Text);
        clipboard.ClearNow();
        Assert.Null(board.Text);
    }

    private static async Task Until(Func<bool> isDone)
    {
        for (var tries = 0; !isDone(); tries++)
        {
            Assert.True(tries < 500, "took too long");
            await Task.Delay(10);
        }
    }

    private sealed class Board : IClipboardBoard
    {
        private volatile string? _text;
        private long _count;

        public string? Text => _text;

        public int Refusals { get; set; }

        public long ChangeCount => _count;

        public void SetSecret(string text)
        {
            _text = text;
            _count++;
        }

        public bool TryClear(long changeCount)
        {
            if (Refusals > 0)
            {
                Refusals--;
                return false;
            }

            if (changeCount == _count)
            {
                _text = null;
                _count++;
            }

            return true;
        }
    }
}
