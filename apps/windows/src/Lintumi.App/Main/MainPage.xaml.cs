using Lintumi.App.Controls;
using Lintumi.Desktop;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Main;

/// <summary>The three columns: sections, a list, and what is open.</summary>
public sealed partial class MainPage : UserControl
{
    private static readonly TimeSpan NoticeTime = TimeSpan.FromSeconds(8);

    private readonly AppModel _model = App.Model;
    private readonly DispatcherQueueTimer _noticeClock;

    public MainPage()
    {
        InitializeComponent();
        _noticeClock = DispatcherQueue.CreateTimer();
        _noticeClock.Interval = NoticeTime;
        _noticeClock.IsRepeating = false;
        _noticeClock.Tick += (_, _) => _model.Notice = null;
        Follow.While(this, _model, Show);
    }

    /// <summary>Escape gives up a new text.</summary>
    internal bool GoBack()
    {
        var isWriting = _model.IsWritingNew;
        _model.IsWritingNew = false;
        return isWriting;
    }

    private void Show(string? change)
    {
        if (change is null or nameof(AppModel.IsWritingNew) or nameof(AppModel.Selection) or nameof(AppModel.Inbox))
        {
            PlaceholderText.Text = _model.T["Choose a conversation"];
            var isOpen = !_model.IsWritingNew && _model.Current is not null;
            Placeholder.Visibility = Look.ShownIf(!_model.IsWritingNew && !isOpen);
            if (_model.IsWritingNew)
            {
                Host.Content = Host.Content as NewTextPane ?? new NewTextPane();
            }
            else
            {
                Host.Content = isOpen ? Host.Content as ThreadPane ?? new ThreadPane() : null;
            }
        }

        if (change is null or nameof(AppModel.Notice))
        {
            Look.Name(CloseButton, _model.T["Close"]);
            NoticeBar.Visibility = Look.ShownIf(_model.Notice is not null);
            Notice.Text = _model.Notice ?? "";
            _noticeClock.Stop();
            if (_model.Notice is not null)
            {
                Look.Announce(Notice);
                _noticeClock.Start();
            }
        }
    }

    private void OnCloseNotice(object sender, RoutedEventArgs e) => _model.Notice = null;
}
