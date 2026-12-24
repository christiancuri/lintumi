using System.Globalization;

namespace Lintumi.Core;

public enum InboxFilter
{
    All,
    Unread,
    People,
    Codes,
}

/// <param name="Item">The newest text that matches, when it was not the name or the number.</param>
public sealed record SearchHit(Conversation Conversation, ChatItem? Item = null)
{
    public string Id => Conversation.Id;
}

public sealed partial record Inbox
{
    public IReadOnlyList<SearchHit> Hits(InboxFilter filter, bool archived = false, string query = "")
    {
        query = query.Trim();
        // Searching looks everywhere, the archive too.
        var pool = Conversations.Where(conversation => (query.Length > 0 || conversation.IsArchived == archived) && Passes(conversation, filter));
        if (query.Length == 0)
        {
            return [.. pool.Select(conversation => new SearchHit(conversation))];
        }

        var digits = Core.Addresses.Digits(query);
        var isNumber = digits.Length >= 3 && !Core.Addresses.HasLetter(query);
        var hits = new List<SearchHit>();
        foreach (var conversation in pool)
        {
            if (Matches(conversation.Title, query) || (isNumber && conversation.Addresses.Any(address => HasDigits(address, digits))))
            {
                hits.Add(new(conversation));
            }
            else if (conversation.Items.LastOrDefault(item => Matches(item.Body, query)) is { } item)
            {
                hits.Add(new(conversation, item));
            }
        }

        return hits;
    }

    public IReadOnlyList<Person> PeopleMatching(string query)
    {
        query = query.Trim();
        var digits = Core.Addresses.Digits(query);
        return query.Length == 0
            ? People
            : [.. People.Where(person => Matches(person.Name, query) || (digits.Length >= 3 && HasDigits(person.Address, digits)))];
    }

    private static bool Passes(Conversation conversation, InboxFilter filter) => filter switch
    {
        InboxFilter.Unread => conversation.Unread > 0,
        InboxFilter.People => conversation.IsPerson && conversation.LastCode is null,
        InboxFilter.Codes => conversation.LastCode is not null,
        _ => true,
    };

    private static bool HasDigits(string address, string digits) => Core.Addresses.Digits(address).Contains(digits, StringComparison.Ordinal);

    /// <summary>Ignores case and accents, so "tomas" finds "Tomás".</summary>
    private static bool Matches(string text, string query) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
