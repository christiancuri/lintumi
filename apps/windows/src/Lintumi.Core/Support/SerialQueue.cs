namespace Lintumi.Core;

/// <summary>
/// Runs work one piece at a time, as a Swift actor does. Work that awaits lets other work in, and goes on here
/// afterwards. So code that runs here must not use <c>ConfigureAwait(false)</c>, and needs no locks.
/// </summary>
internal sealed class SerialQueue
{
    private readonly TaskFactory _factory = new(
        CancellationToken.None,
        TaskCreationOptions.DenyChildAttach,
        TaskContinuationOptions.DenyChildAttach,
        new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler);

    public Task RunAsync(Func<Task> work) => _factory.StartNew(work).Unwrap();

    public Task<T> RunAsync<T>(Func<Task<T>> work) => _factory.StartNew(work).Unwrap();

    public Task InvokeAsync(Action work) => _factory.StartNew(work);

    public Task<T> InvokeAsync<T>(Func<T> work) => _factory.StartNew(work);
}
