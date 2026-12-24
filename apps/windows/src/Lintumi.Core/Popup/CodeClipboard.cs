namespace Lintumi.Core;

/// <summary>The clipboard of the system. Called on the thread that called <see cref="CodeClipboard"/>, or on its context.</summary>
public interface IClipboardBoard
{
    /// <summary>Grows with every change of the clipboard, by anyone.</summary>
    long ChangeCount { get; }

    /// <summary>Puts a secret text there, kept out of the clipboard history, the cloud and clipboard managers.</summary>
    void SetSecret(string text);

    /// <summary>Empties the clipboard if its change count still is this one. False when another program is using it now.</summary>
    bool TryClear(long changeCount);
}

/// <summary>Puts a code on the clipboard, and clears it later if nothing else was copied.</summary>
public sealed class CodeClipboard(IClipboardBoard board, TimeProvider? time = null)
{
    public static readonly TimeSpan Life = TimeSpan.FromSeconds(90);

    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(500);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Lock _lock = new();
    private Pending? _pending;

    /// <summary>With <paramref name="clears"/> false it stays there. Call it on the UI thread: the clearing comes back to it.</summary>
    public void Copy(string code, bool clears = true, TimeSpan? after = null)
    {
        Pending? pending = null;
        lock (_lock)
        {
            _pending?.Source.Cancel();
            _pending = null;
            board.SetSecret(code);
            if (clears)
            {
                _pending = pending = new(board.ChangeCount, new());
            }
        }

        if (pending is not null)
        {
            _ = ClearLaterAsync(pending, after ?? Life);
        }
    }

    /// <summary>Also for when the app quits before the time is up.</summary>
    public void ClearNow() => _ = TryClear(null);

    private async Task ClearLaterAsync(Pending pending, TimeSpan delay)
    {
        try
        {
            await Task.Delay(delay, _time, pending.Source.Token);
            while (!TryClear(pending))
            {
                await Task.Delay(RetryDelay, _time, pending.Source.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // Another code took its place, or it was cleared already.
        }
    }

    /// <summary>True when there is nothing left to do. <paramref name="only"/> is the copy it is about, or null for any.</summary>
    private bool TryClear(Pending? only)
    {
        lock (_lock)
        {
            if (_pending is not { } pending || (only is not null && only != pending))
            {
                return true;
            }

            if (!board.TryClear(pending.ChangeCount))
            {
                return false;
            }

            _pending = null;
            pending.Source.Cancel();
            return true;
        }
    }

    private sealed record Pending(long ChangeCount, CancellationTokenSource Source);
}
