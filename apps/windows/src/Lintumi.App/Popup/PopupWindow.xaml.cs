using Lintumi.App.Controls;
using Lintumi.App.Platform;
using Lintumi.Core;
using Lintumi.Desktop.Popup;
using Lintumi.Desktop.Settings;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Lintumi.App.Popup;

/// <summary>
/// The card over every other app. It never takes the focus: what the user is typing goes on where it was. One window for all
/// the cards; a new one takes the place of the old one.
/// </summary>
public sealed partial class PopupWindow : Window, IPopup
{
    private const double CardWidth = 360;

    private readonly Preferences _preferences;
    private readonly FloatingFrame _frame;
    private readonly DispatcherQueueTimer _timer;
    private PopupClock _clock = new(DateTimeOffset.UtcNow);
    private Action? _action;
    private Uri? _link;
    private nint _screen;

    internal PopupWindow(Preferences preferences)
    {
        _preferences = preferences;
        InitializeComponent();
        _frame = new FloatingFrame(this, Root, preferences, takesFocus: false);
        _timer = DispatcherQueue.CreateTimer();
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => Dismiss();
        AutomationProperties.SetLiveSetting(Root, AutomationLiveSetting.Assertive);
        // Its first layout may come only once it is on the screen.
        Root.SizeChanged += (_, _) => Place();
    }

    void IPopup.Show(PopupContent content, Action? action, TimeSpan? duration)
    {
        Fill(content);
        _action = action;
        _frame.HidesFromCapture = _preferences.HidesFromSharing;
        // The screen the user is on, which may have changed since the last card.
        _screen = Native.MonitorFromWindow(Native.GetForegroundWindow(), 1);
        Place();
        _frame.ShowQuietly();
        Place();
        _clock = new PopupClock(DateTimeOffset.UtcNow, duration ?? TimeSpan.FromSeconds(_preferences.PopupSeconds));
        Schedule();
        Look.Announce(Root);
    }

    public void Dismiss()
    {
        _timer.Stop();
        _action = null;
        AppWindow.Hide();
    }

    private void Fill(PopupContent content)
    {
        var t = _preferences.Strings;
        _link = (content as PopupContent.Link)?.Url;
        var isWaiting = content is PopupContent.Waiting;
        CodeRing.Visibility = Look.ShownIf(!isWaiting);
        WaitingRing.Visibility = Look.ShownIf(isWaiting);
        KindIcon.Text = content switch
        {
            PopupContent.Code => Glyphs.Code,
            PopupContent.Copied => Glyphs.Check,
            PopupContent.Link => Glyphs.Link,
            _ => Glyphs.Clock,
        };
        Source.Text = content.Source.Replace(" · ", "\u00A0·\u00A0", StringComparison.Ordinal); // The name of a SIM stays in one piece.
        Source.Visibility = Look.ShownIf(!isWaiting);
        Code.Text = content is PopupContent.Code code ? CodeDetector.Display(code.Value) : "";
        Code.Visibility = Look.ShownIf(content is PopupContent.Code);
        Heading.Text = content switch
        {
            PopupContent.Copied => t["Code copied"],
            PopupContent.Link => t["Sign-in link"],
            PopupContent.Waiting => t["Not sent yet"],
            _ => "",
        };
        Heading.Visibility = Look.ShownIf(Heading.Text.Length > 0);
        Detail.Text = isWaiting ? content.Source : "";
        Detail.Visibility = Look.ShownIf(isWaiting);

        ActionButton.Visibility = Look.ShownIf(content is PopupContent.Code or PopupContent.Link);
        ActionIcon.Text = _link is null ? Glyphs.Copy : Glyphs.Open;
        ActionText.Text = t[_link is null ? "Copy Code" : "Open Link"];
        AutomationProperties.SetName(ActionButton, ActionText.Text);
        // Where a link goes, before it is opened.
        ToolTipService.SetToolTip(ActionButton, _link is { Host.Length: > 0 } link ? link.IdnHost : null);
        AutomationProperties.SetName(Root, string.Join(", ", new[] { Source.Text, Code.Text, Heading.Text }.Where(text => text.Length > 0)));
    }

    private void Place()
    {
        if (_screen == 0)
        {
            return;
        }

        var (area, scale) = Native.Screen(_screen);
        Root.Measure(new Windows.Foundation.Size(CardWidth, double.PositiveInfinity));
        double width = Math.Ceiling(CardWidth * scale), height = Math.Ceiling(Root.DesiredSize.Height * scale);
        var (x, y) = PopupPlacement.Origin(area, width, height, _preferences.Position, scale);
        _frame.Place(x, y, width, height);
    }

    private void Schedule()
    {
        _timer.Stop();
        _timer.Interval = _clock.Remaining(DateTimeOffset.UtcNow);
        _timer.Start();
    }

    private void OnPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _timer.Stop();
        _clock.Pause(DateTimeOffset.UtcNow);
    }

    private void OnPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _clock.Resume(DateTimeOffset.UtcNow);
        Schedule();
    }

    private void OnAction(object sender, RoutedEventArgs e) => _action?.Invoke();
}
