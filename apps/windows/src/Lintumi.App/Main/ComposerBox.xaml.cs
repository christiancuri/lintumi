using System.Globalization;
using Lintumi.App.Controls;
using Lintumi.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

namespace Lintumi.App.Main;

public sealed partial class ComposerBox : UserControl
{
    private Conversation? _conversation;

    public ComposerBox() => InitializeComponent();

    /// <summary>The user wants it to go out.</summary>
    public event EventHandler? Sending;

    /// <param name="conversation">Null for a new text.</param>
    internal void Show(Conversation? conversation, string prompt)
    {
        _conversation = conversation;
        var (model, t) = (App.Model, App.Model.T);
        Box.PlaceholderText = prompt;
        AutomationProperties.SetName(Box, t["Message"]);
        Look.Name(SendButton, t["Send"]);
        var draft = model.Draft(conversation);
        if (Lines(Box.Text) != draft)
        {
            Box.Text = draft;
            Box.SelectionStart = Box.Text.Length;
        }

        SendButton.IsEnabled = draft.Trim().Length > 0;
        var sim = model.Sim(conversation);
        SimButton.Visibility = Look.ShownIf(sim is not null);
        if (sim is { } number)
        {
            SimButton.Content = "SIM " + number.ToString(CultureInfo.InvariantCulture);
            Look.Name(SimButton, t.Format("Sends from SIM {0}. Click to change", number));
        }
    }

    internal void FocusBox() => Box.Focus(FocusState.Programmatic);

    /// <summary>A text box gives a lone carriage return for a new line.</summary>
    private static string Lines(string text) => text.ReplaceLineEndings("\n");

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        App.Model.SetDraft(_conversation, Lines(Box.Text));
        SendButton.IsEnabled = Box.Text.Trim().Length > 0;
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var isShift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);
        if (e.Key == VirtualKey.Enter && !isShift)
        {
            e.Handled = true;
            Send();
        }
    }

    private void OnSim(object sender, RoutedEventArgs e) => App.Model.SwapSim(_conversation);

    private void OnSend(object sender, RoutedEventArgs e) => Send();

    private void Send()
    {
        Sending?.Invoke(this, EventArgs.Empty);
        FocusBox(); // The button may have just gone out.
    }
}
