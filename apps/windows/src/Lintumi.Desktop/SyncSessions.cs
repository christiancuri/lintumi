using Lintumi.Core;

namespace Lintumi.Desktop;

/// <summary>The real thing: the server and the encrypted records of this PC.</summary>
public sealed class SyncSessions(IAccountStore accounts, string directory, Action<string> log) : ISessionSource, IDisposable
{
    private readonly HttpTransport _transport = new();

    public ISession Open(Account account, Uri server) =>
        new Session(new SyncEngine(account, new ApiClient(server, _transport, accounts, account), directory, log: log));

    public async Task<ShownCode> OfferAsync(Uri server, string deviceName, CancellationToken cancellation)
    {
        var linker = new Linker(server, _transport, accounts);
        var offer = await linker.OfferAsync(deviceName, cancellation);
        return new ShownCode(offer.Link.Text, offer.ExpiresAt, token => linker.ClaimAsync(offer, token));
    }

    public void Dispose() => _transport.Dispose();

    private sealed class Session(SyncEngine engine) : ISession
    {
        public IAsyncEnumerable<SyncEvent> Events => engine.Events;

        public Task RunAsync(CancellationToken cancellation) => engine.RunAsync(cancellation);

        public void Reconnect() => engine.Reconnect();

        public Task UnlinkAsync() => engine.UnlinkAsync();

        public Task<string> SendAsync(IReadOnlyList<string> addresses, string body, int? sim, string? simId) => engine.SendAsync(addresses, body, sim, simId);

        public Task CancelAsync(string commandId) => engine.CancelAsync(commandId);

        public Task DismissAsync(string commandId) => engine.DismissAsync(commandId);

        public Task MarkReadAsync(string conversationId) => engine.MarkReadAsync(conversationId);

        public Task DeleteConversationAsync(string conversationId) => engine.DeleteConversationAsync(conversationId);

        public Task DeleteMessageAsync(string messageId) => engine.DeleteMessageAsync(messageId);

        public Task SetArchivedAsync(bool archived, string conversationId) => engine.SetArchivedAsync(archived, conversationId);

        public Task<byte[]> AttachmentAsync(string attachmentId) => engine.AttachmentAsync(attachmentId);

        public ValueTask DisposeAsync() => engine.DisposeAsync();
    }
}
