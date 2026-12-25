using System.Globalization;
using System.Xml.Linq;
using Lintumi.Core;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Notifications;

namespace Lintumi.Desktop.Tests;

public sealed class NotificationTests
{
    private const string Code = "Your code: 111-222";
    private static readonly Strings English = new(["en-US"], CultureInfo.GetCultureInfo("en-US"));
    private static readonly Strings Portuguese = new(["pt-BR"], CultureInfo.GetCultureInfo("pt-BR"));

    [Fact]
    public void Only_for_a_new_text_that_nothing_else_shows()
    {
        var (item, all) = (Item(Texts.In("1", Texts.Marina, "Hi")), new NotificationChoices());
        Assert.True(NotificationRule.Notifies(item, all, hasCard: false, isOnScreen: false));
        Assert.False(NotificationRule.Notifies(item, all, hasCard: true, isOnScreen: false));
        Assert.False(NotificationRule.Notifies(item, all, hasCard: false, isOnScreen: true));
        Assert.False(NotificationRule.Notifies(item, all with { Notifies = false }, hasCard: false, isOnScreen: false));
        Assert.False(NotificationRule.Notifies(item with { IsDeleting = true }, all, hasCard: false, isOnScreen: false));
        Assert.False(NotificationRule.Notifies(Item(Texts.In("1", Texts.Marina, "Hi", isRead: true)), all, hasCard: false, isOnScreen: false));
        Assert.False(NotificationRule.Notifies(Item(Texts.Out("1", Texts.Marina, "Hi")), all, hasCard: false, isOnScreen: false));
    }

    [Fact]
    public void Says_who_the_line_and_the_words()
    {
        var item = Item(Texts.In("1", Texts.Marina, " See you at 7 "));
        var line = new LineMark("Claro · 1234", SimColor.Blue);
        Assert.Equal(
            new TextNotification(Texts.Marina, "1", "Marina Sales", "Claro · 1234", "See you at 7", CanReply: true, CanMarkRead: true),
            NotificationRule.Of(item, "Marina Sales", line, canReply: true, new(), English));
        Assert.True(NotificationRule.Of(item, "Marina Sales", null, true, new(PlaysSound: false), English).IsSilent);
        Assert.True(NotificationRule.Of(item, "Marina Sales", null, true, new(), English, hasSound: true).IsSilent);
        Assert.Equal(501, NotificationRule.Of(item with { Body = new string('a', 2000) }, "x", null, true, new(), English).Body?.Length);
    }

    [Fact]
    public void Without_the_text_it_says_nothing_about_it() => Assert.Equal(
        new TextNotification(Texts.Marina, "1", "Nova mensagem", CanMarkRead: true),
        NotificationRule.Of(
            Item(Texts.In("1", Texts.Marina, "See you at 7")), "Marina Sales", new("Claro", SimColor.Blue), true, new(ShowsText: false), Portuguese));

    [Theory]
    [InlineData("image/jpeg", "Foto")]
    [InlineData("application/pdf", "Anexo")]
    public void A_file_without_words_has_a_name(string mime, string expected)
    {
        var plain = Texts.In("1", Texts.Marina, "");
        var item = Item(plain with { Payload = plain.Payload with { Attachments = [new Attachment("a", mime, "x", 1)] } });
        Assert.Equal(expected, NotificationRule.Of(item, "Marina Sales", null, true, new(), Portuguese).Body);
    }

    [Fact]
    public void Is_written_for_Windows()
    {
        var text = new TextNotification("c/1&", "m", "A <b>", "Claro", "one\ntwo \u0001\U0001F426", CanReply: true, CanMarkRead: true, IsSilent: true);
        var toast = XElement.Parse(NotificationXml.Of(text, English));
        Assert.Equal(["A <b>", "one\ntwo \U0001F426", "Claro"], toast.Descendants("text").Select(line => line.Value));
        Assert.Equal(new NotificationAction(NotificationVerb.Open, "c/1&", "m"), NotificationAction.Parse(toast.Attribute("launch")?.Value));
        Assert.Equal(["Reply", "Mark as read"], toast.Descendants("action").Select(action => action.Attribute("content")?.Value));
        Assert.Equal(
            [NotificationVerb.Reply, NotificationVerb.Read],
            toast.Descendants("action").Select(action => NotificationAction.Parse(action.Attribute("arguments")?.Value).Verb));
        Assert.Equal("true", toast.Element("audio")?.Attribute("silent")?.Value);

        var summary = XElement.Parse(NotificationXml.Of(NotificationRule.Missed(5, new(), Portuguese), Portuguese));
        Assert.Equal("5 novas mensagens", summary.Value);
        Assert.Equal(new NotificationAction(NotificationVerb.Open), NotificationAction.Parse(summary.Attribute("launch")?.Value));
        Assert.Null(summary.Element("actions"));
        Assert.Null(summary.Element("audio"));
        Assert.Equal("1 new text", NotificationRule.Missed(1, new(), English).Title);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("7/a/b")]
    [InlineData("Reply")]
    [InlineData("something else")]
    public void Odd_words_from_Windows_only_open_the_app(string? text) =>
        Assert.Equal(new NotificationAction(NotificationVerb.Open), NotificationAction.Parse(text));

    [Fact]
    public void A_text_in_a_log_shows_nothing() => Assert.DoesNotContain(
        "secret",
        new TextNotification("secret", "secret", "secret", "secret", "secret").ToString() + new NotificationAction(NotificationVerb.Open, "secret", "secret"),
        StringComparison.Ordinal);

    [Fact]
    public void Codes_and_links_keep_their_card() => UiThread.Run(async () =>
    {
        foreach (var body in new[] { Code, "Sign in: https://example.com/login?t=a" })
        {
            var stage = await ArriveAsync(Texts.In("1", Texts.Bank, body));
            Assert.NotNull(stage.Popup.Content);
            Assert.Empty(stage.Notifications.Shown);
        }
    });

    [Fact]
    public void Without_the_card_a_code_is_a_text_like_any_other() => UiThread.Run(async () =>
    {
        var stage = await ArriveAsync(Texts.In("1", Texts.Bank, Code), stage => stage.Preferences.ShowsCodes = false);
        var shown = Assert.Single(stage.Notifications.Shown);
        Assert.Equal((Code, true), (shown.Body, shown.IsSilent)); // The sound of the code was heard already.
    });

    [Fact]
    public void Nothing_when_it_is_on_the_screen_or_not_wanted() => UiThread.Run(async () =>
    {
        var stage = await ArriveAsync(Texts.In("1", Texts.Marina, "Hi"), stage =>
        {
            stage.Model.Select(Texts.Marina);
            stage.Model.IsWindowActive = true;
        });
        Assert.Empty(stage.Notifications.Shown);
        stage = await ArriveAsync(Texts.In("1", Texts.Marina, "Hi"), stage =>
        {
            stage.Model.Select(Texts.Marina);
            stage.Model.IsWindowActive = false;
        });
        Assert.Single(stage.Notifications.Shown);
        stage = await ArriveAsync(Texts.In("1", Texts.Marina, "Hi"), stage => stage.Preferences.NotifiesTexts = false);
        Assert.Empty(stage.Notifications.Shown);
    });

    [Fact]
    public void Goes_away_when_the_text_is_read_or_deleted_and_with_the_account() => UiThread.Run(async () =>
    {
        var stage = await ArriveAsync(Texts.In("1", Texts.Marina, "Hi"));
        await stage.ShowAsync(Texts.In("1", Texts.Marina, "Hi"), Texts.In("2", Texts.Bank, "Ho"));
        Assert.Single(stage.Notifications.Shown);
        await stage.ShowAsync(Texts.In("1", Texts.Marina, "Hi", isRead: true));
        Assert.Empty(stage.Notifications.Shown);

        stage = await ArriveAsync(Texts.In("1", Texts.Marina, "Hi"));
        await stage.ShowAsync();
        Assert.Empty(stage.Notifications.Shown);

        stage = await ArriveAsync(Texts.In("1", Texts.Marina, "Hi"));
        await stage.Model.ConfirmAsync(new Confirmation.Unlink());
        Assert.Empty(stage.Notifications.Shown);
    });

    [Fact]
    public void What_an_earlier_run_left_is_looked_after() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        stage.Notifications.Left.AddRange([(Texts.Marina, "1"), (Texts.Marina, "2"), (NotificationRule.Summary, NotificationRule.Summary)]);
        await stage.StartAsync(Texts.In("1", Texts.Marina, "Hi", isRead: true), Texts.In("2", Texts.Marina, "Ho", Texts.Noon.AddMinutes(1)));
        Assert.Equal([(Texts.Marina, "2"), (NotificationRule.Summary, NotificationRule.Summary)], stage.Notifications.Left);
        await stage.ShowAsync(Texts.In("2", Texts.Marina, "Ho", isRead: true));
        Assert.Empty(stage.Notifications.Left);
    });

    [Fact]
    public void Late_texts_share_one() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        var (first, second) = (Texts.In("1", Texts.Marina, "Hi"), Texts.In("2", Texts.Bank, Code));
        await stage.StartAsync(first, second);
        stage.Session.Emit(new SyncEvent.Missed(["1", "2"]));
        await UiThread.UntilAsync(() => stage.Notifications.Shown.Count > 0);
        Assert.Equal("2 new texts", Assert.Single(stage.Notifications.Shown).Title);
        Assert.Null(stage.Popup.Content);
        await stage.ShowAsync(first with { Message = first.Message with { Read = true } }, second with { Message = second.Message with { Read = true } });
        Assert.Empty(stage.Notifications.Shown);
    });

    [Fact]
    public void A_click_opens_the_conversation_and_the_button_reads_it() => UiThread.Run(async () =>
    {
        var stage = await ArriveAsync(Texts.In("1", Texts.Marina, "Hi"));
        await stage.Model.ActAsync(new(NotificationVerb.Read, Texts.Marina, "1"));
        Assert.Contains("read " + Texts.Marina, stage.Session.Calls);
        Assert.Equal(0, stage.Shell.MainShown);
        await stage.Model.ActAsync(new(NotificationVerb.Open, Texts.Marina, "1"));
        Assert.Equal(Texts.Marina, stage.Model.Selection);
        Assert.True(stage.Shell.MainShown > 0);
    });

    [Fact]
    public void A_click_that_starts_the_app_waits_for_the_texts() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        stage.Model.Start();
        var acting = stage.Model.ActAsync(new(NotificationVerb.Reply, Texts.Marina, "1"), "Yes");
        Assert.DoesNotContain(stage.Session.Calls, call => call.StartsWith("send", StringComparison.Ordinal));
        await stage.ShowAsync(Texts.In("1", Texts.Marina, "Hi"));
        await acting;
        Assert.Contains($"send {Texts.Marina}  Yes", stage.Session.Calls);
    });

    [Fact]
    public void An_answer_goes_out_with_the_line_that_got_the_text() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        stage.Model.Start();
        PlainMessage[] texts =
        [
            Texts.In("1", Texts.Marina, "Hi", sim: 1, simId: "claro"),
            Texts.In("2", Texts.Marina, "Ho", Texts.Noon.AddMinutes(1), sim: 2, simId: "work"),
        ];
        await stage.ShowAsync(Texts.Inbox([Texts.Claro, Texts.Work], texts));
        await stage.Model.ActAsync(new(NotificationVerb.Reply, Texts.Marina, "1"), " Yes ");
        Assert.Equal((1, "claro"), stage.Session.LastLine);
        Assert.Contains("read " + Texts.Marina, stage.Session.Calls);

        // It left the phone: as in the window.
        PhoneLine tim = new("tim", 1, null, "Tim", null, SimColor.Pink);
        await stage.ShowAsync(Texts.Inbox([tim, Texts.Work, Texts.Claro with { Slot = null }], texts));
        await stage.Model.ActAsync(new(NotificationVerb.Reply, Texts.Marina, "1"), "Yes");
        Assert.Equal((2, "work"), stage.Session.LastLine);

        await stage.ShowAsync(Texts.Inbox([Texts.Claro, Texts.Work with { Slot = null }], texts));
        await stage.Model.ActAsync(new(NotificationVerb.Reply, Texts.Marina, "1"), "Yes");
        Assert.Equal((null, null), stage.Session.LastLine);
    });

    [Fact]
    public void An_answer_that_does_not_leave_goes_back_to_the_field() => UiThread.Run(async () =>
    {
        var stage = await ArriveAsync(Texts.In("1", Texts.Marina, "Hi"));
        stage.Session.Failure = new IOException();
        await stage.Model.ActAsync(new(NotificationVerb.Reply, Texts.Marina, "1"), "Yes");
        Assert.Equal("Yes", stage.Model.Draft(stage.Model.Inbox.Conversations[0]));
        var shown = stage.Notifications.Shown[^1];
        Assert.Equal(("Not sent", "Marina Sales", "Yes", false), (shown.Title, shown.Line, shown.Body, shown.CanReply));
        stage.Session.Failure = null;
        await stage.Model.ActAsync(new(NotificationVerb.Open, Texts.Marina, shown.Tag));
        stage.Model.IsWindowActive = true;
        Assert.DoesNotContain(stage.Notifications.Shown, left => left.Title == "Not sent");
    });

    [Fact]
    public void An_answer_that_fails_later_says_so_once() => UiThread.Run(async () =>
    {
        var stage = await ArriveAsync(Texts.In("1", Texts.Marina, "Hi"));
        var hi = Texts.In("1", Texts.Marina, "Hi", isRead: true);
        await stage.Model.ActAsync(new(NotificationVerb.Reply, Texts.Marina, "1"), "Yes");
        await stage.ShowAsync(Texts.Inbox([hi], Texts.Sending("sent", Texts.Marina, "Yes", CommandState.Queued)));
        Assert.Empty(stage.Notifications.Shown);
        await stage.ShowAsync(Texts.Inbox([hi], Texts.Sending("sent", Texts.Marina, "Yes", CommandState.Failed)));
        Assert.Equal("Not sent", Assert.Single(stage.Notifications.Shown).Title);
        stage.Notifications.Shown.Clear();
        await stage.ShowAsync(Texts.Inbox([hi, Texts.In("2", Texts.Bank, "Ho", isRead: true)], Texts.Sending("sent", Texts.Marina, "Yes", CommandState.Failed)));
        Assert.Empty(stage.Notifications.Shown);
    });

    [Fact]
    public void Nobody_answers_a_sender_without_a_number() => UiThread.Run(async () =>
    {
        var stage = await ArriveAsync(Texts.In("1", "BancoAurora", "Your card is on its way"));
        Assert.False(Assert.Single(stage.Notifications.Shown).CanReply);
    });

    private static ChatItem Item(PlainMessage message) => Texts.Inbox([message]).Conversations[0].Items[0];

    private static async Task<Stage> ArriveAsync(PlainMessage message, Action<Stage>? prepare = null)
    {
        var stage = new Stage();
        await stage.StartAsync(message);
        prepare?.Invoke(stage);
        var conversation = stage.Model.Inbox.Conversations[0];
        stage.Session.Emit(new SyncEvent.Arrived(conversation.Items[^1], conversation.Title));
        stage.Session.Emit(new SyncEvent.Connected(true));
        await UiThread.UntilAsync(() => stage.Model.IsConnected);
        return stage;
    }
}
