using System.Collections.Concurrent;

namespace Lintumi.Desktop.Tests;

/// <summary>Runs a test on one thread, as the models run on the UI thread.</summary>
internal sealed class UiThread : SynchronizationContext
{
    private readonly BlockingCollection<Action> _work = [];

    public static void Run(Func<Task> test)
    {
        var (before, thread) = (Current, new UiThread());
        SetSynchronizationContext(thread);
        try
        {
            var running = test();
            var end = DateTime.UtcNow.AddSeconds(20);
            while (!running.IsCompleted)
            {
                Assert.True(DateTime.UtcNow < end, "Timed out.");
                if (thread._work.TryTake(out var work, 20))
                {
                    work();
                }
            }

            running.GetAwaiter().GetResult();
        }
        finally
        {
            SetSynchronizationContext(before);
        }
    }

    /// <summary>Lets everything that waits for the thread run.</summary>
    public static async Task UntilAsync(Func<bool> condition)
    {
        for (var turn = 0; turn < 400 && !condition(); turn++)
        {
            await Task.Delay(5);
        }

        Assert.True(condition(), "It did not happen.");
    }

    public override void Post(SendOrPostCallback d, object? state) => _work.Add(() => d(state));
}
