using Lintumi.Core;
using Lintumi.Desktop.ViewModels;

namespace Lintumi.Desktop.Rows;

/// <summary>What is wrong, or not over yet, with the last text of a conversation.</summary>
public enum Problem
{
    None,
    Waiting,
    Attention,
}

public sealed record ConversationRow(
    string Id, Avatar Avatar, string Title, string Date, string Preview, string? Code, Problem Problem, bool IsUnread, bool IsDeleting, string Label)
    : RowContent(Id);

/// <summary>One code with its sender: the tray panel and the list of codes.</summary>
public sealed record CodeRow(string Id, string ConversationId, string Caption, string Code, bool IsCopied, string CopyLabel) : RowContent(Id);

public sealed record PersonRow(string Id, Avatar Avatar, string Name, string Number, Person Person) : RowContent(Id);

public sealed record DayRow(string Id, string Text) : RowContent(Id);

public sealed record BubbleRow(
    string Id, ChatItem Item, string? Sender, string? Caption, Problem Problem, bool CanRetry, bool CanRemove, bool CanCancel, string Date, string Label)
    : RowContent(Id);

/// <summary>The code of the last text, large, with its button.</summary>
public sealed record CodeCardRow(string Id, ChatItem Item, string Code, bool IsCopied) : RowContent(Id);
