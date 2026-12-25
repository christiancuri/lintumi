using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace Lintumi.Core.Tests;

public sealed class StoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "lintumi-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Only_one_copy_holds_the_lock()
    {
        var path = Path.Combine(_directory, "instance.lock");
        using (var first = InstanceLock.TryAcquire(path))
        {
            Assert.NotNull(first);
            Assert.Null(InstanceLock.TryAcquire(path));
        }

        using var second = InstanceLock.TryAcquire(path);
        Assert.NotNull(second);
    }

    [Fact]
    public void The_account_comes_back_as_it_was()
    {
        var accounts = new AccountStore(new MemorySecretStore());
        Assert.Null(accounts.Load());
        var account = Samples.Account();
        accounts.Save(account);
        Assert.Equal(account, accounts.Load());
        accounts.Delete();
        Assert.Null(accounts.Load());
    }

    [Fact]
    public void Records_of_another_link_are_dropped()
    {
        using (var store = new RecordStore(_directory, "device"))
        {
            store.Seq = 7;
            store.SetHasHistory(123);
            store.DeleteMessage("a");
            store.Put(new RecordStore.LocalState(5, 6), "c");
        }

        using (var store = new RecordStore(_directory, "device"))
        {
            Assert.Equal(7, store.Seq);
            Assert.Equal((true, 123), (store.HasHistory, store.HistoryEnd));
            Assert.Equal(["a"], store.Tombstones());
            Assert.Equal(new RecordStore.LocalState(5, 6), store.LocalStates()["c"]);
        }

        using var other = new RecordStore(_directory, "another");
        Assert.Equal(0, other.Seq);
        Assert.False(other.HasHistory);
        Assert.Empty(other.Tombstones());
        Assert.Empty(other.LocalStates());
    }

    [Fact]
    public void A_damaged_file_is_replaced()
    {
        using (var store = new RecordStore(_directory, "device"))
        {
            store.Seq = 7;
        }

        File.WriteAllText(Path.Combine(_directory, "records.sqlite"), new string('x', 5000));
        using var again = new RecordStore(_directory, "device");
        Assert.Equal(0, again.Seq);
        again.Seq = 1;
        Assert.Equal(1, again.Seq);
    }

    [Fact]
    public void The_newer_state_of_a_command_wins()
    {
        using var store = new RecordStore(null, "device");
        var command = new Command
        {
            Id = "k",
            Type = CommandType.MarkRead,
            Payload = "p",
            State = CommandState.Accepted,
            CreatedAt = 1,
            ExpiresAt = 2,
            DeviceId = "device",
            Seq = 9,
        };
        store.Put(command, isLocal: false);
        store.Put(command with { State = CommandState.Queued, Seq = 7 }, isLocal: false);
        Assert.Equal(new(command, false, false), Assert.Single(store.Commands("k")));
        store.DismissCommand("k");
        Assert.True(Assert.Single(store.Commands()).IsDismissed);
        Assert.Empty(store.Commands("other"));
    }

    [Fact]
    public void A_failed_transaction_changes_nothing()
    {
        using var store = new RecordStore(null, "device");
        Assert.Throws<InvalidOperationException>(() => store.Transaction(() =>
        {
            store.Seq = 5;
            throw new InvalidOperationException();
        }));
        Assert.Equal(0, store.Seq);
    }

    [WindowsFact]
    [SupportedOSPlatform("windows")]
    public void Windows_encrypts_the_secret()
    {
        var path = Path.Combine(_directory, "account.bin");
        var secrets = new DpapiSecretStore(path);
        Assert.Null(secrets.Load());
        secrets.Delete();
        secrets.Save("unmistakable-words"u8.ToArray());
        secrets.Save("unmistakable-words, again"u8.ToArray());
        Assert.Equal("unmistakable-words, again", Encoding.UTF8.GetString(secrets.Load()!));
        Assert.Equal(-1, File.ReadAllBytes(path).AsSpan().IndexOf("unmistakable"u8));
        Assert.Equal(["account.bin"], Directory.GetFiles(_directory).Select(Path.GetFileName));
        File.WriteAllBytes(path, [1, 2, 3]);
        Assert.ThrowsAny<CryptographicException>(secrets.Load);
        secrets.Delete();
        Assert.Null(secrets.Load());
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}

[AttributeUsage(AttributeTargets.Method)]
internal sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute() => Skip = OperatingSystem.IsWindows() ? null : "Needs Windows.";
}
