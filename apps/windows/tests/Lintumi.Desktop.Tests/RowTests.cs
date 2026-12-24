using System.Collections.Specialized;
using Lintumi.Core;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;

namespace Lintumi.Desktop.Tests;

public sealed class RowTests
{
    [Fact]
    public void An_update_touches_only_what_changed()
    {
        var rows = new RowCollection();
        rows.Update([Day("a"), Day("b"), Day("c")]);
        var (a, c) = (rows[0], rows[2]);
        var changes = new List<NotifyCollectionChangedAction>();
        rows.CollectionChanged += (_, e) => changes.Add(e.Action);

        rows.Update([Day("a"), Day("b"), Day("c")]);
        Assert.Empty(changes);

        rows.Update([Day("c", "new"), Day("a"), Day("d")]);
        Assert.Equal(["c", "a", "d"], rows.Select(row => row.Id));
        Assert.Same(c, rows[0]);
        Assert.Same(a, rows[1]);
        Assert.Equal("new", ((DayRow)c.Content).Text);
        Assert.DoesNotContain(NotifyCollectionChangedAction.Reset, changes);
    }

    [Fact]
    public void The_list_says_what_happened_last() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await stage.StartAsync(
            Texts.In("1", Texts.Marina, "See\nyou", isRead: true), Texts.Out("2", Texts.Marina, "Ok", Texts.Noon.AddMinutes(1)),
            Texts.In("3", Texts.Bank, "Your code: 111-222", Texts.Noon.AddMinutes(2)));
        var rows = new RowBuilder(stage.Model);
        var list = rows.List(stage.Time.GetUtcNow()).Cast<ConversationRow>().ToList();
        Assert.True(list[0] is { Title: Texts.Bank, Code: "111 222", IsUnread: true, Problem: Problem.None });
        Assert.Equal(new Avatar("#", AvatarTone.Code), list[0].Avatar);
        Assert.True(list[1] is { Title: "Marina Sales", Preview: "You: Ok", Code: null, IsUnread: false });
        Assert.Equal("MS", list[1].Avatar.Text);
        Assert.Contains("Unread", list[0].Label, StringComparison.Ordinal);
        Assert.Equal(1, rows.RecentCodeCount(stage.Time.GetUtcNow()));

        stage.Model.Query = "see";
        Assert.Equal("See you", Assert.IsType<ConversationRow>(Assert.Single(rows.List(stage.Time.GetUtcNow()))).Preview);
    });

    [Fact]
    public void Codes_are_found_by_sender_whatever_the_accents() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await stage.StartAsync(Texts.In("1", "+15550100002", "Your code: 111-222"), Texts.In("2", Texts.Bank, "Your code: 333-444"));
        stage.Model.Section = AppSection.Codes;
        stage.Model.Query = "TOMAS";
        var row = Assert.IsType<CodeRow>(Assert.Single(new RowBuilder(stage.Model).List(stage.Time.GetUtcNow())));
        Assert.Equal("111 222", row.Code);
        Assert.StartsWith("Tomás Rey, ", row.Caption, StringComparison.Ordinal);
    });

    [Fact]
    public void A_conversation_has_days_bubbles_and_its_code() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await stage.StartAsync(
            Texts.In("1", Texts.Bank, "Hello", Texts.Noon.AddDays(-1)), Texts.In("2", Texts.Bank, "Hi", Texts.Noon), Texts.In("3", Texts.Bank, "Your code: 111-222", Texts.Noon.AddMinutes(1)));
        var rows = new RowBuilder(stage.Model).Thread(stage.Model.Inbox.Conversations[0]);
        Assert.Equal(["DayRow", "BubbleRow", "DayRow", "BubbleRow", "BubbleRow", "CodeCardRow"], rows.Select(row => row.GetType().Name));
        Assert.Equal(["Yesterday", "Today"], rows.OfType<DayRow>().Select(row => row.Text));
        Assert.Equal(rows.Count, rows.Select(row => row.Id).Distinct().Count());
    });

    [Theory]
    [InlineData(CommandState.Queued, "Goes out when your phone is back", false, false, true)]
    [InlineData(CommandState.Accepted, "Sending", false, false, false)]
    [InlineData(CommandState.Failed, "Not sent", true, true, false)]
    [InlineData(CommandState.Expired, "Not sent: your phone was away for too long", true, true, false)]
    [InlineData(CommandState.Uncertain, "May not have been sent. Check your phone", true, true, false)]
    public void Says_where_a_text_is(CommandState state, string caption, bool canRetry, bool canRemove, bool canCancel) => UiThread.Run(async () =>
    {
        var stage = new Stage();
        stage.Model.Start();
        await stage.ShowAsync(Texts.Inbox([], Texts.Sending("k", Texts.Marina, "On my way", state)));
        var row = Assert.Single(new RowBuilder(stage.Model).Thread(stage.Model.Inbox.Conversations[0]).OfType<BubbleRow>());
        Assert.Equal((caption, canRetry, canRemove, canCancel), (row.Caption, row.CanRetry, row.CanRemove, row.CanCancel));
    });

    [Theory]
    [InlineData("Marina Sales", AvatarTone.Olive)]
    [InlineData("Pixwave", AvatarTone.Pink)]
    [InlineData("Banco Aurora", AvatarTone.Blue)]
    public void People_have_the_colors_of_the_phone(string name, AvatarTone tone) => Assert.Equal(tone, Avatar.ToneOf(name));

    [Theory]
    [InlineData(0, "0 bytes")]
    [InlineData(1536, "2 KB")]
    [InlineData(1_940_000, "1.9 MB")]
    public void Says_sizes(long bytes, string expected) =>
        Assert.Equal(expected, FileSize.Text(bytes, System.Globalization.CultureInfo.GetCultureInfo("en-US")));

    private static DayRow Day(string id, string text = "x") => new(id, text);
}
