using System.Collections.ObjectModel;

namespace Lintumi.Desktop.ViewModels;

/// <summary>What one line of a list shows. Two equal ones look the same, so nothing is drawn again.</summary>
public abstract record RowContent(string Id);

/// <summary>The place of a line in a list. It outlives its content, so an update keeps focus, selection and scroll.</summary>
public sealed class Row(RowContent content) : ObservableObject
{
    private RowContent _content = content;

    public string Id => _content.Id;

    public RowContent Content
    {
        get => _content;
        internal set => Set(ref _content, value);
    }
}

/// <summary>The lines of a list. An update reports only what changed.</summary>
public sealed class RowCollection : ObservableCollection<Row>
{
    /// <param name="contents">The new lines, in order. Ids are unique.</param>
    public void Update(IReadOnlyList<RowContent> contents)
    {
        var existing = this.ToDictionary(row => row.Id, StringComparer.Ordinal);
        var target = new List<Row>(contents.Count);
        foreach (var content in contents)
        {
            if (existing.Remove(content.Id, out var row))
            {
                row.Content = content;
            }

            target.Add(row ?? new Row(content));
        }

        for (var index = Count - 1; index >= 0; index--)
        {
            if (existing.ContainsKey(this[index].Id))
            {
                RemoveAt(index);
            }
        }

        for (var index = 0; index < target.Count; index++)
        {
            if (index < Count && ReferenceEquals(this[index], target[index]))
            {
                continue;
            }

            var from = IndexOf(target[index]);
            if (from >= 0)
            {
                Move(from, index);
            }
            else
            {
                Insert(index, target[index]);
            }
        }
    }
}
