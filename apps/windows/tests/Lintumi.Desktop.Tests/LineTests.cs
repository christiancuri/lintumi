using Lintumi.Core;
using Lintumi.Desktop.Popup;
using Lintumi.Desktop.Rows;

namespace Lintumi.Desktop.Tests;

/// <summary>The SIMs of the phone, by name.</summary>
public sealed class LineTests
{
    [Fact]
    public void With_one_line_in_the_phone_nothing_is_chosen() => UiThread.Run(async () =>
    {
        // The other one was taken out, and the last text came to it.
        var stage = await ShowAsync([Texts.Claro, Texts.Work with { Slot = null }], Texts.In("1", Texts.Marina, "Hi", sim: 2, simId: "work"));
        var conversation = stage.Model.Inbox.Conversations[0];
        Assert.Empty(stage.Model.LineChoices);
        Assert.Null(stage.Model.Line(conversation));
        Assert.Null(stage.Model.Sim(conversation));
        stage.Model.SetDraft(conversation, "Yes");
        await stage.Model.ReplyAsync(conversation);
        Assert.Equal((null, null), stage.Session.LastLine);
    });

    [Fact]
    public void A_text_goes_out_with_the_line_of_the_newest_one_or_the_chosen_one() => UiThread.Run(async () =>
    {
        var stage = await ShowAsync(
            [Texts.Claro, Texts.Work], Texts.In("1", Texts.Marina, "Hi", sim: 1, simId: "claro"),
            Texts.In("2", Texts.Marina, "Ho", Texts.Noon.AddMinutes(1), sim: 2, simId: "work"));
        var conversation = stage.Model.Inbox.Conversations[0];
        Assert.Equal(Texts.Work, stage.Model.Line(conversation));
        Assert.Equal(Texts.Claro, stage.Model.Line(null));
        stage.Model.SetDraft(conversation, "Yes");
        await stage.Model.ReplyAsync(conversation);
        Assert.Equal((2, "work"), stage.Session.LastLine);

        var changes = new List<string?>();
        stage.Model.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        stage.Model.Choose(Texts.Claro, conversation);
        Assert.Contains(nameof(stage.Model.Line), changes);
        stage.Model.SetDraft(conversation, "No");
        await stage.Model.ReplyAsync(conversation);
        Assert.Equal((1, "claro"), stage.Session.LastLine);
    });

    [Fact]
    public void A_line_that_left_the_phone_gives_way_to_the_first() => UiThread.Run(async () =>
    {
        var stage = await ShowAsync(
            [Texts.Claro, Texts.Work, new("old", null, null, "Tim", null, SimColor.Pink)], Texts.In("1", Texts.Marina, "Hi", sim: 2, simId: "old"));
        Assert.Equal(Texts.Claro, stage.Model.Line(stage.Model.Inbox.Conversations[0]));
        Assert.Equal([Texts.Claro, Texts.Work], stage.Model.LineChoices);
    });

    [Fact]
    public void A_phone_that_does_not_name_its_lines_works_as_before() => UiThread.Run(async () =>
    {
        var stage = await ShowAsync([], Texts.In("1", Texts.Marina, "Hi", sim: 2), Texts.In("2", Texts.Bank, "Ho", sim: 1));
        var marina = stage.Model.Inbox.Conversation(Texts.Marina)!;
        Assert.Null(stage.Model.Line(marina));
        Assert.Equal(2, stage.Model.Sim(marina));
        Assert.All(new RowBuilder(stage.Model).Thread(marina).OfType<BubbleRow>(), row => Assert.True(row is { Line: null, Offers.Count: 0 }));
        stage.Model.SetDraft(marina, "Yes");
        await stage.Model.ReplyAsync(marina);
        Assert.Equal((2, null), stage.Session.LastLine);
    });

    [Fact]
    public void A_failed_text_offers_the_other_line() => UiThread.Run(async () =>
    {
        var stage = new Stage();
        stage.Model.Start();
        await stage.ShowAsync(Texts.Inbox(
            [Texts.Claro, Texts.Work], [], Texts.Sending("k", Texts.Marina, "On my way", CommandState.Failed, sim: 1, simId: "claro")));
        var row = Assert.Single(new RowBuilder(stage.Model).Thread(stage.Model.Inbox.Conversations[0]).OfType<BubbleRow>());
        Assert.Equal("Claro · 1234 could not send this text", row.Caption);
        Assert.Null(row.Line); // The caption has it.
        Assert.True(row.CanRetry);
        var offer = Assert.Single(row.Offers);
        Assert.Equal("Send with Work · 5678", offer.Text);
        await stage.Model.RetryAsync(row.Item, offer.Line);
        Assert.Equal((2, "work"), stage.Session.LastLine);
        Assert.Equal("dismiss k", stage.Session.Calls[^1]);
        await stage.Model.RetryAsync(row.Item);
        Assert.Equal((1, "claro"), stage.Session.LastLine);
    });

    [Theory]
    [InlineData("work", "Work · 5678 is no longer in the phone", "en-US")]
    [InlineData("work", "O chip Work · 5678 não está mais no celular", "pt-BR")]
    public void Says_that_the_line_left_the_phone(string simId, string caption, string language) => UiThread.Run(async () =>
    {
        var stage = new Stage(language);
        stage.Model.Start();
        await stage.ShowAsync(Texts.Inbox(
            [Texts.Claro, Texts.Work with { Slot = null }], [],
            Texts.Sending("k", Texts.Marina, "On my way", CommandState.Failed, "sim_missing", 2, simId)));
        var row = Assert.Single(new RowBuilder(stage.Model).Thread(stage.Model.Inbox.Conversations[0]).OfType<BubbleRow>());
        Assert.Equal((caption, "claro"), (row.Caption, Assert.Single(row.Offers).Line.Id));
    });

    [Fact]
    public void A_conversation_says_the_line_when_it_changes() => UiThread.Run(async () =>
    {
        PlainMessage In(string id, int minute, int sim, string body = "Hi") =>
            Texts.In(id, Texts.Bank, body, Texts.Noon.AddMinutes(minute), sim: sim, simId: sim == 1 ? "claro" : "work");
        var stage = await ShowAsync(
            [Texts.Claro, Texts.Work], In("1", 0, 1), In("2", 1, 1), In("3", 2, 2), In("4", 3, 1, "Your code: 111-222"));
        var rows = new RowBuilder(stage.Model);
        var thread = rows.Thread(stage.Model.Inbox.Conversations[0]);
        Assert.Equal(["Claro · 1234", null, "Work · 5678", null], thread.OfType<BubbleRow>().Select(row => row.Line?.Name));
        Assert.Equal(new LineMark("Claro · 1234", SimColor.Blue), Assert.Single(thread.OfType<CodeCardRow>()).Line);
        Assert.Contains("SIM: Work · 5678", thread.OfType<BubbleRow>().ElementAt(2).Label, StringComparison.Ordinal);

        var row = Assert.IsType<ConversationRow>(Assert.Single(rows.List(stage.Time.GetUtcNow())));
        Assert.Equal("Claro · 1234", row.Line?.Name);
        Assert.Contains("SIM: Claro · 1234", row.Label, StringComparison.Ordinal);
        stage.Model.Section = AppSection.Codes;
        Assert.StartsWith("40404, to Claro · 1234, ", Assert.IsType<CodeRow>(Assert.Single(rows.List(stage.Time.GetUtcNow()))).Caption, StringComparison.Ordinal);
    });

    [Fact]
    public void The_card_of_a_code_names_the_line() => UiThread.Run(async () =>
    {
        var stage = await ShowAsync([Texts.Claro, Texts.Work], Texts.In("1", Texts.Bank, "Your code: 111-222", sim: 2, simId: "work"));
        stage.Session.Emit(new SyncEvent.Arrived(stage.Model.Inbox.Conversations[0].Last!, "40404"));
        await UiThread.UntilAsync(() => stage.Popup.Content is not null);
        Assert.Equal(new PopupContent.Code("111222", "40404, to Work · 5678"), stage.Popup.Content);
    });

    private static async Task<Stage> ShowAsync(PhoneLine[] lines, params PlainMessage[] messages)
    {
        var stage = new Stage();
        stage.Model.Start();
        await stage.ShowAsync(Texts.Inbox(lines, messages));
        return stage;
    }
}
