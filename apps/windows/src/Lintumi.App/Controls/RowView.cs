using System.ComponentModel;
using Lintumi.Desktop.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Controls;

/// <summary>Draws one line of a list, again whenever its content changes.</summary>
public abstract partial class RowView : UserControl
{
    public static readonly DependencyProperty RowProperty = DependencyProperty.Register(
        nameof(Row), typeof(object), typeof(RowView), new PropertyMetadata(null, (view, e) => ((RowView)view).Follow(e.OldValue as Row, e.NewValue as Row)));

    protected RowView() => IsTabStop = false;

    /// <summary>A <see cref="Desktop.ViewModels.Row"/>.</summary>
    public object? Row
    {
        get => GetValue(RowProperty);
        set => SetValue(RowProperty, value);
    }

    protected abstract void Show(RowContent content);

    private void Follow(Row? old, Row? next)
    {
        if (old is not null)
        {
            old.PropertyChanged -= OnContentChanged;
        }

        if (next is not null)
        {
            next.PropertyChanged += OnContentChanged;
            Show(next.Content);
        }
    }

    private void OnContentChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Row is Row row)
        {
            Show(row.Content);
        }
    }
}
