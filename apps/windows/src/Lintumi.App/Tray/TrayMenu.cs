using Lintumi.App.Platform;
using Lintumi.Desktop;

namespace Lintumi.App.Tray;

/// <summary>The menu of the bird, drawn by Windows.</summary>
internal static class TrayMenu
{
    public static void Show(nint owner, int x, int y, AppModel model, UpdatesModel updates, Action check, Action quit)
    {
        var t = model.T;
        var actions = new List<Action>();
        var menu = Native.CreatePopupMenu();
        try
        {
            Add(t["Open lintumi"], model.ShowMain);
            _ = Native.SetMenuDefaultItem(menu, 0, 1);
            if (model.Phase == AppPhase.Linked)
            {
                Add(t["New text"], () => model.WriteNew());
            }

            Separate();
            if (updates.IsAvailable)
            {
                Add(updates.ReadyVersion is { } version ? t.Format("Update to {0}", version) : t["Check for updates…"], check);
            }

            Add(t["Settings…"], () => model.ShowSettings());
            Separate();
            Add(t["Quit lintumi"], quit);

            // Without the focus, a click elsewhere would not close it.
            _ = Native.SetForegroundWindow(owner);
            var chosen = Native.TrackPopupMenuEx(menu, Native.MenuReturnsCommand | Native.MenuRightButton, x, y, owner, 0);
            _ = Native.PostMessage(owner, Native.WmNull, 0, 0);
            if (chosen > 0)
            {
                actions[chosen - 1]();
            }
        }
        finally
        {
            _ = Native.DestroyMenu(menu);
        }

        void Add(string text, Action action)
        {
            actions.Add(action);
            _ = Native.AppendMenu(menu, 0, (nuint)actions.Count, text.Replace("&", "&&", StringComparison.Ordinal));
        }

        void Separate() => Native.AppendMenu(menu, Native.MenuSeparator, 0, null);
    }
}
