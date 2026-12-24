using Lintumi.Core;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;

namespace Lintumi.Desktop;

/// <summary>Who a new text goes to: names and numbers, as they are typed.</summary>
public sealed class NewTextModel(AppModel model) : ObservableObject
{
    private string _typed = "";

    public string Typed
    {
        get => _typed;
        set => Set(ref _typed, value);
    }

    /// <summary>What was typed, when it is a number.</summary>
    public Person? Number
    {
        get
        {
            var text = Typed.Trim();
            return text.Any(char.IsAsciiDigit) && text.All(letter => char.IsAsciiDigit(letter) || " +-().".Contains(letter, StringComparison.Ordinal))
                ? new Person(Addresses.Format(text), text)
                : null;
        }
    }

    /// <summary>Nobody else is offered while the text already has somebody.</summary>
    public IReadOnlyList<PersonRow> Suggestions =>
        model.Recipients.Count > 0 && Typed.Length == 0 ? [] : [.. People().Select(RowBuilder.Person)];

    public void Add(Person person)
    {
        if (!model.Recipients.Contains(person))
        {
            model.Recipients.Add(person);
        }

        Typed = "";
    }

    public void AddTyped()
    {
        if (Typed.Trim().Length > 0 && (Number ?? People().FirstOrDefault()) is { } person)
        {
            Add(person);
        }
    }

    public Task SendAsync()
    {
        AddTyped();
        return model.SendNewAsync();
    }

    private IEnumerable<Person> People() =>
        model.Inbox.PeopleMatching(Typed).Where(person => Addresses.CanReply(person.Address) && !model.Recipients.Contains(person));
}
