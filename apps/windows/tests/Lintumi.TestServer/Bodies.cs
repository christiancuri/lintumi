using Lintumi.Core;

namespace Lintumi.TestServer;

// What requests carry, as in docs/api.md.

internal sealed record RegisterBody(string Email, string Password, RegisterBody.Phone Device)
{
    internal sealed record Phone(string Kind, string Name, string InstallId);
}

internal sealed record RefreshBody(string RefreshToken);

internal sealed record PasswordBody(string? Password = null);

internal sealed record PairingBody(string PublicKey, string Kind, string Name);

internal sealed record ClaimBody(string PollToken);

internal sealed record RotateBody(int Epoch, IReadOnlyList<RotateBody.Entry> Entries)
{
    internal sealed record Entry(string DeviceId, string PublicKey, string Wrapped);
}

internal sealed record MessagesBody(IReadOnlyList<Message> Messages, IReadOnlyList<string> Deleted);

internal sealed record ContactsBody(IReadOnlyList<Contact> Contacts, IReadOnlyList<string> Deleted);

internal sealed record SimsBody(IReadOnlyList<SimRecord> Sims, IReadOnlyList<string> Deleted);

internal sealed record CommandBody(string Id, CommandType Type, string Payload, long ExpiresAt);

internal sealed record StateBody(CommandState State, string? ErrorCode = null, string? MessageId = null);
