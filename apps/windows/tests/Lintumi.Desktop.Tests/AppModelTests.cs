using Lintumi.Core;
using Lintumi.Desktop.Popup;

namespace Lintumi.Desktop.Tests;

public sealed class AppModelTests
{
    private const string Code = "Your code: 111-222";

    [Fact]
    public void Links_and_then_shows_the_texts() => UiThread.Run(async () =>
    {
        var stage = new Stage(isLinked: false);
        stage.Sessions.Time = stage.Time;
        stage.Model.Start();
        Assert.Equal(AppPhase.Unlinked, stage.Model.Phase);
        Assert.Empty(stage.Sessions.Offers); // Not before somebody looks.

        stage.Model.IsMainOpen = true;
        await UiThread.UntilAsync(() => stage.Model.LinkState is LinkState.Code { Text: "code 1" });
        stage.Sessions.Claim = () => Task.FromException<Account?>(new HttpRequestException());
        stage.Time.Advance(TimeSpan.FromSeconds(2));
        await Task.Delay(30);
        Assert.IsType<LinkState.Code>(stage.Model.LinkState); // A hiccup keeps the code.

        stage.Sessions.Claim = () => Task.FromResult<Account?>(new Account());
        stage.Time.Advance(TimeSpan.FromSeconds(2));
        await UiThread.UntilAsync(() => stage.Model.Phase == AppPhase.Linked);
        Assert.Single(stage.Sessions.Opened);
    });

    [Fact]
    public void A_code_is_replaced_before_it_expires() => UiThread.Run(async () =>
    {
        var stage = new Stage(isLinked: false);
        stage.Sessions.Time = stage.Time;
        stage.Model.Start();
        stage.Model.IsMainOpen = true;
        await UiThread.UntilAsync(() => stage.Model.LinkState is LinkState.Code { Text: "code 1" });
        stage.Time.Advance(TimeSpan.FromSeconds(116));
        await UiThread.UntilAsync(() => stage.Model.LinkState is LinkState.Code { Text: "code 2" });

        stage.Sessions.Claim = () => Task.FromException<Account?>(new CodeSpentException());
        stage.Time.Advance(TimeSpan.FromSeconds(2));
        await UiThread.UntilAsync(() => stage.Model.LinkState is LinkState.Code { Text: "code 3" });
    });

    [Fact]
    public void Tries_again_without_a_connection_and_stops_with_the_window() => UiThread.Run(async () =>
    {
        var stage = new Stage(isLinked: false);
        stage.Sessions.Time = stage.Time;
        stage.Sessions.IsOffline = true;
        stage.Model.Start();
        stage.Model.IsMainOpen = true;
        await UiThread.UntilAsync(() => stage.Model.LinkState is LinkState.Offline);
        stage.Sessions.IsOffline = false;
        stage.Time.Advance(TimeSpan.FromSeconds(5));
        await UiThread.UntilAsync(() => stage.Model.LinkState is LinkState.Code);

        stage.Model.IsMainOpen = false;
        stage.Time.Advance(TimeSpan.FromMinutes(5));
        await Task.Delay(30);
        Assert.Single(stage.Sessions.Offers);
    });

    [Fact]
    public void An_account_that_does_not_open_is_not_thrown_away() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        stage.Accounts.IsBroken = true;
        stage.Model.Start();
        stage.Model.IsMainOpen = true;
        await Task.Delay(30);
        Assert.True(stage.Model.IsLocked);
        Assert.NotNull(stage.Model.Notice);
        Assert.Empty(stage.Sessions.Offers); // A new link would take its place.
    });

    [Fact]
    public void The_phone_unlinks_the_PC() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await stage.StartAsync(Texts.In("1", Texts.Marina, "Hi"));
        stage.Model.Select(Texts.Marina);
        stage.Session.Emit(new SyncEvent.Ended());
        await UiThread.UntilAsync(() => stage.Model.Phase == AppPhase.Unlinked);
        Assert.True(stage.Model.WasUnlinked);
        Assert.Empty(stage.Model.Inbox.Conversations);
        Assert.Null(stage.Model.Selection);
        Assert.Contains("close", stage.Session.Calls);
    });

    [Fact]
    public void The_user_unlinks_the_PC() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await stage.StartAsync(Texts.In("1", Texts.Marina, "Hi"));
        await stage.Model.ConfirmAsync(new Confirmation.Unlink());
        Assert.Equal(AppPhase.Unlinked, stage.Model.Phase);
        Assert.False(stage.Model.WasUnlinked);
        Assert.Equal(["unlink", "close"], stage.Session.Calls);
    });

    [Fact]
    public void A_code_pops_up_and_is_copied_as_a_secret() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await ArriveAsync(stage, Texts.In("1", Texts.Bank, Code, sim: 2));
        Assert.Equal(new PopupContent.Code("111222", "40404, to SIM 2"), stage.Popup.Content);
        Assert.Null(stage.Clipboard.Text);

        stage.Popup.Action!();
        Assert.Equal(("111222", true), (stage.Clipboard.Text, stage.Clipboard.IsSecret));
        Assert.IsType<PopupContent.Copied>(stage.Popup.Content);
        Assert.Contains("read " + Texts.Bank, stage.Session.Calls);
        Assert.Equal("1", stage.Model.CopiedId);

        stage.Time.Advance(TimeSpan.FromSeconds(90));
        await UiThread.UntilAsync(() => stage.Clipboard.Text is null);
    });

    [Fact]
    public void Clearing_leaves_alone_what_came_later() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await ArriveAsync(stage, Texts.In("1", Texts.Bank, Code));
        stage.Popup.Action!();
        stage.Clipboard.SetText("mine");
        stage.Time.Advance(TimeSpan.FromSeconds(90));
        await Task.Delay(30);
        Assert.Equal("mine", stage.Clipboard.Text);
    });

    [Fact]
    public void Copies_by_itself_only_when_asked_to() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        (stage.Preferences.CopiesCodes, stage.Preferences.MarksRead, stage.Preferences.ClearsClipboard) = (true, false, false);
        await ArriveAsync(stage, Texts.In("1", Texts.Bank, Code));
        Assert.Equal("111222", stage.Clipboard.Text);
        Assert.Equal(new PopupContent.Copied(Texts.Bank), stage.Popup.Content);
        Assert.DoesNotContain(stage.Session.Calls, call => call.StartsWith("read", StringComparison.Ordinal));
    });

    [Fact]
    public void No_card_when_codes_are_off() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        stage.Preferences.ShowsCodes = false;
        await ArriveAsync(stage, Texts.In("1", Texts.Bank, Code));
        Assert.Null(stage.Popup.Content);
    });

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 0)]
    public void A_code_is_heard_even_without_the_card(bool plays, bool shows, int sounds) => UiThread.Run(async () =>
    {
        var stage = new Stage();
        (stage.Preferences.PlaysSound, stage.Preferences.ShowsCodes) = (plays, shows);
        await ArriveAsync(stage, Texts.In("1", Texts.Bank, Code));
        Assert.Equal(sounds, stage.Shell.Sounds);
    });

    [Fact]
    public void A_text_without_a_code_makes_no_sound() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await ArriveAsync(stage, Texts.In("1", Texts.Marina, "See you at 7"));
        Assert.Equal(0, stage.Shell.Sounds);
    });

    [Fact]
    public void A_busy_clipboard_is_said_and_not_shown_as_copied() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await ArriveAsync(stage, Texts.In("1", Texts.Bank, Code));
        stage.Clipboard.IsBusy = true;
        stage.Popup.Action!();
        Assert.IsType<PopupContent.Code>(stage.Popup.Content);
        Assert.Null(stage.Model.CopiedId);
        Assert.NotNull(stage.Model.Notice);
    });

    [Fact]
    public void Reading_needs_the_window_in_front() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await stage.StartAsync(Texts.In("1", Texts.Marina, "Hi"));
        stage.Model.IsWindowActive = false;
        stage.Model.Select(Texts.Marina);
        Assert.DoesNotContain("read " + Texts.Marina, stage.Session.Calls);
        stage.Model.IsWindowActive = true;
        Assert.Contains("read " + Texts.Marina, stage.Session.Calls);
    });

    [Fact]
    public void A_text_that_does_not_go_out_comes_back_to_the_field() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await stage.StartAsync(Texts.In("1", Texts.Marina, "Hi", sim: 2));
        var conversation = stage.Model.Inbox.Conversations[0];
        stage.Model.SetDraft(conversation, "  On my way ");
        await stage.Model.ReplyAsync(conversation);
        Assert.Contains(stage.Session.Calls, call => call.StartsWith("send " + Texts.Marina, StringComparison.Ordinal) && call.EndsWith("On my way", StringComparison.Ordinal));
        Assert.Equal("", stage.Model.Draft(conversation));

        stage.Session.Failure = new IOException();
        stage.Model.SetDraft(conversation, "Again");
        await stage.Model.ReplyAsync(conversation);
        Assert.Equal("Again", stage.Model.Draft(conversation));
        Assert.NotNull(stage.Model.Notice);
        Assert.DoesNotContain("Again", string.Concat(stage.Errors), StringComparison.Ordinal);
    });

    [Fact]
    public void A_new_text_finds_people_and_numbers() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await stage.StartAsync(Texts.In("1", Texts.Bank, "Hi"));
        stage.Model.WriteNew();
        var text = new NewTextModel(stage.Model) { Typed = "mari" };
        Assert.Equal("Marina Sales", Assert.Single(text.Suggestions).Name);
        Assert.Null(text.Number);
        text.AddTyped();
        text.Typed = "+1 555 010 0009";
        stage.Model.SetDraft(null, "Hello");
        await text.SendAsync();
        Assert.Contains(stage.Session.Calls, call => call.StartsWith("send " + Texts.Marina + ",", StringComparison.Ordinal));
        Assert.False(stage.Model.IsWritingNew);
        Assert.Empty(stage.Model.Recipients);
    });

    [Fact]
    public void A_file_is_saved_with_the_mark_of_what_was_received() => UiThread.Run(async () =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"lintumi-test-{Guid.NewGuid()}.txt");
        var stage = new Stage();
        await stage.StartAsync(Texts.In("1", Texts.Marina, "Hi"));
        stage.Session.File = [1, 2, 3];
        stage.Shell.SavePath = path;
        await stage.Model.SaveAsync(new Attachment("a", "text/plain", "../a.txt", 3));
        Assert.Equal(("..-a.txt", path), (stage.Shell.Suggested, stage.Shell.Marked));
        Assert.Equal([1, 2, 3], await File.ReadAllBytesAsync(path));
        File.Delete(path);
    });

    [Fact]
    public void Quitting_takes_the_code_from_the_clipboard() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        await ArriveAsync(stage, Texts.In("1", Texts.Bank, Code));
        stage.Popup.Action!();
        await stage.Model.StopAsync();
        Assert.Null(stage.Clipboard.Text);
        Assert.Contains("close", stage.Session.Calls);
    });

    private static async Task ArriveAsync(Stage stage, PlainMessage message)
    {
        await stage.StartAsync(message);
        var conversation = stage.Model.Inbox.Conversations[0];
        stage.Session.Emit(new SyncEvent.Arrived(conversation.Items[^1], conversation.Title));
        stage.Session.Emit(new SyncEvent.Connected(true));
        await UiThread.UntilAsync(() => stage.Model.IsConnected);
    }
}
