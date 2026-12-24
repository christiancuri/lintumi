using System.ComponentModel;
using Lintumi.Desktop;
using Microsoft.UI.Xaml;

namespace Lintumi.App.Controls;

internal static class Follow
{
    /// <summary>
    /// Calls <paramref name="show"/> now, and while the element is on the screen whenever the model changes, with the name of
    /// what did, or null when everything is to be written again: another language, or half a minute gone by, which makes
    /// "just now" old.
    /// </summary>
    public static void While(FrameworkElement element, AppModel model, Action<string?> show)
    {
        var clock = element.DispatcherQueue.CreateTimer();
        clock.Interval = TimeSpan.FromSeconds(30);
        clock.Tick += (_, _) => show(null);
        var isFollowing = false;
        element.Loaded += (_, _) =>
        {
            if (!isFollowing)
            {
                isFollowing = true;
                model.PropertyChanged += OnModelChanged;
                model.T.Changed += OnLanguageChanged;
                clock.Start();
                show(null);
            }
        };
        element.Unloaded += (_, _) =>
        {
            // The two events may come in the other order when an element moves in the tree.
            if (isFollowing && !element.IsLoaded)
            {
                isFollowing = false;
                model.PropertyChanged -= OnModelChanged;
                model.T.Changed -= OnLanguageChanged;
                clock.Stop();
            }
        };
        show(null);

        void OnModelChanged(object? sender, PropertyChangedEventArgs e) => show(e.PropertyName);

        void OnLanguageChanged(object? sender, EventArgs e) => show(null);
    }
}
