using System.Text;

namespace Lintumi.Core.Tests;

public sealed class VectorTests
{
    private readonly Vectors _vectors = Vectors.Load();

    [Fact]
    public void Hkdf()
    {
        Assert.NotEmpty(_vectors.Hkdf);
        Assert.All(_vectors.Hkdf, v =>
            Assert.Equal(v.Okm, Base64Url.Encode(KeyRing.Hkdf(Base64Url.Decode(v.Ikm), Base64Url.Decode(v.Salt), v.Info))));
    }

    [Fact]
    public void Envelopes()
    {
        Assert.NotEmpty(_vectors.Envelopes);
        Assert.All(_vectors.Envelopes, v =>
        {
            var kind = Kind(v.Kind);
            var plain = Encoding.UTF8.GetBytes(v.Plaintext);
            Assert.Equal(v.Aad, kind.Aad(v.Id));
            Assert.Equal(v.Envelope, Ring(v.Epoch).Seal(plain, kind, v.Id, Base64Url.Decode(v.Nonce)));
            Assert.Equal(plain, Ring(2).Open(v.Envelope, kind, v.Id));
            Fails(CryptoError.CannotOpen, () => Ring(2).Open(v.Envelope, kind, v.Id + "x"));
        });
    }

    [Fact]
    public void Attachments()
    {
        Assert.NotEmpty(_vectors.Attachments);
        Assert.All(_vectors.Attachments, v =>
        {
            var plain = Base64Url.Decode(v.Plaintext);
            var body = Ring(v.Epoch).SealAttachment(plain, v.Id, Base64Url.Decode(v.Nonce));
            Assert.Equal(v.Body, Base64Url.Encode(body));
            Assert.Equal(v.Aad, EnvelopeKind.Attachment.Aad(v.Id));
            Assert.Equal(plain, Ring(2).OpenAttachment(body, v.Id, v.Epoch));
        });
    }

    [Fact]
    public void Ids()
    {
        Assert.NotEmpty(_vectors.Ids.Cases);
        Assert.All(_vectors.Ids.Cases, v =>
        {
            var text = v.Kind switch
            {
                "conversation" => RecordId.ConversationText(v.Addresses!),
                "message" => RecordId.MessageText(v.InstallId!, v.Provider!, v.RowId!),
                "sim" => RecordId.SimText(v.InstallId!, v.SubscriptionId!),
                _ => RecordId.ContactText(v.Address!),
            };
            Assert.Equal(v.Text, text);
            Assert.Equal(v.Id, RecordId.Make(_vectors.Ids.ConvKey, text));
        });
    }

    [Fact]
    public void Ids_sort_by_utf8_bytes_and_not_by_utf16_units() =>
        // U+FF21 comes after the first half of an emoji in UTF-16, and before the emoji in UTF-8.
        Assert.Equal("conv|\uFF21,\U0001F426", RecordId.ConversationText(["\U0001F426", "\uFF21"]));

    [Fact]
    public void Pairing()
    {
        var v = _vectors.Pairing;
        var secret = Base64Url.Decode(v.Secret!);
        Assert.Equal(v.Link, new PairingLink(v.PairingId!, v.DevicePublicKey, secret).Text);
        var context = WrapContext.Pair(v.PairingId!, secret);
        Assert.Equal(v.Info, context.Info);
        using var phone = v.Phone();
        using var device = v.Device();
        var json = Encoding.UTF8.GetBytes(v.BundleJson);
        var wrapped = Wrap.Seal(json, v.DevicePublicKey, context, phone, Base64Url.Decode(v.Nonce));
        Assert.Equal(new WrappedBundle(v.PhonePublicKey, v.Wrapped), wrapped);
        Assert.Equal(v.DevicePublicKey, Base64Url.Encode(device.PublicKey));
        Assert.Equal(AccountBundle.Parse(json), Wrap.Open(wrapped, device, context));
        // A server that does not know the QR code's secret cannot stand in the middle.
        Fails(CryptoError.CannotOpen, () => Wrap.Open(wrapped, device, WrapContext.Pair(v.PairingId!, new byte[32])));
    }

    [Fact]
    public void Rotation()
    {
        var v = _vectors.Rotation;
        var context = WrapContext.Rotate(v.DeviceId!, v.Epoch);
        Assert.Equal(v.Info, context.Info);
        using var phone = v.Phone();
        using var device = v.Device();
        var wrapped = Wrap.Seal(Encoding.UTF8.GetBytes(v.BundleJson), v.DevicePublicKey, context, phone, Base64Url.Decode(v.Nonce));
        Assert.Equal(new WrappedBundle(v.PhonePublicKey, v.Wrapped), wrapped);
        Assert.Equal(_vectors.Bundle, Wrap.Open(wrapped, device, context));
    }

    [Fact]
    public void A_rotated_bundle_must_continue_the_old_one()
    {
        var bundle = _vectors.Bundle;
        var old = First(bundle);
        Assert.True(bundle.Continues(old));
        Assert.False(old.Continues(bundle));
        Assert.False(old.Continues(old));
        Assert.False((bundle with { Keys = new Dictionary<string, string>(bundle.Keys) { ["1"] = bundle.Keys["2"] } }).Continues(old));
        Assert.False((bundle with { ConvKey = Base64Url.Encode(new byte[32]) }).Continues(old));
    }

    [Fact]
    public void A_missing_epoch_says_so()
    {
        var envelope = _vectors.Envelopes.First(v => v.Epoch == 2);
        var error = Fails(CryptoError.MissingEpoch, () => new KeyRing(First(_vectors.Bundle)).Open(envelope.Envelope, EnvelopeKind.Contact, envelope.Id));
        Assert.Equal(2, error.Epoch);
    }

    [Fact]
    public void The_device_key_survives_storing()
    {
        using var key = AgreementKey.Create();
        using var again = AgreementKey.FromPkcs8(key.ExportPkcs8());
        using var other = AgreementKey.Create();
        Assert.Equal(key.PublicKey, again.PublicKey);
        Assert.Equal(32, key.SharedSecret(other.PublicKey).Length);
        Assert.Equal(key.SharedSecret(other.PublicKey), other.SharedSecret(again.PublicKey));
        Fails(CryptoError.Malformed, () => AgreementKey.FromPkcs8([1, 2, 3]));
    }

    [Fact]
    public void A_public_key_outside_the_curve_is_refused()
    {
        using var key = AgreementKey.Create();
        using var other = AgreementKey.Create();
        var bent = other.PublicKey.ToArray();
        bent[64] ^= 1;
        byte[] compressed = [3, .. other.PublicKey[1..]];
        foreach (var bad in (byte[][])[bent, compressed, [4, .. new byte[64]], other.PublicKey[..64], []])
        {
            Fails(CryptoError.CannotOpen, () => key.SharedSecret(bad));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("v1.1.AAAAAAAAAAAAAAAA")]
    [InlineData("v2.1.AAAAAAAAAAAAAAAA.AAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("v1.0.AAAAAAAAAAAAAAAA.AAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("v1.+1.AAAAAAAAAAAAAAAA.AAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("v1.01.AAAAAAAAAAAAAAAA.AAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("v1.1.AAAA.AAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("v1.1.AAAAAAAAAAAAAAAA.AAAA")]
    [InlineData("v1.1.AAAAAAAAAAAAAAAA.AAAAAAAAAAAAAAAAAAAAAA==")]
    [InlineData("v1.1.AAAAAAAAAAAAAAAA.AAAAAAAAAAAAAAAAAA AAAA")]
    [InlineData("v1.1.AAAAAAAAAAAAAAAA.AAAAAAAAAAAAAAAAAAAAA")]
    public void An_odd_envelope_is_malformed(string envelope) =>
        Fails(CryptoError.Malformed, () => Ring(2).Open(envelope, EnvelopeKind.Message, "id"));

    [Theory]
    [InlineData("""{"v":2,"epoch":1,"keys":{"1":"KEY"},"convKey":"KEY"}""")]
    [InlineData("""{"v":1,"epoch":2,"keys":{"1":"KEY"},"convKey":"KEY"}""")]
    [InlineData("""{"v":1,"epoch":1,"keys":{"1":"AAAA"},"convKey":"KEY"}""")]
    [InlineData("""{"v":1,"epoch":1,"keys":{"1":null},"convKey":"KEY"}""")]
    [InlineData("""{"v":1,"epoch":1,"keys":{"1":"KEY"}}""")]
    [InlineData("[]")]
    public void An_odd_bundle_is_malformed(string json) => Fails(
        CryptoError.Malformed,
        () => AccountBundle.Parse(Encoding.UTF8.GetBytes(json.Replace("KEY", Base64Url.Encode(new byte[32]), StringComparison.Ordinal))));

    [Fact]
    public void Nothing_secret_is_in_a_text_for_logs()
    {
        var account = Samples.Account();
        var key = account.Bundle.Keys["1"];
        var link = new PairingLink("p", "k", new byte[32]);
        Assert.DoesNotContain(key, account.ToString() + account.Bundle, StringComparison.Ordinal);
        Assert.DoesNotContain(account.DeviceKey, account.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("r1", account.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Base64Url.Encode(link.Secret), link.ToString(), StringComparison.Ordinal);
    }

    private static CryptoException Fails(CryptoError expected, Func<object> work)
    {
        var error = Assert.Throws<CryptoException>(work);
        Assert.Equal(expected, error.Error);
        return error;
    }

    private static AccountBundle First(AccountBundle bundle) =>
        bundle with { Epoch = 1, Keys = new Dictionary<string, string> { ["1"] = bundle.Keys["1"] } };

    private static EnvelopeKind Kind(string text) => text.Split(':') switch
    {
        ["message"] => EnvelopeKind.Message,
        ["contact"] => EnvelopeKind.Contact,
        ["sim"] => EnvelopeKind.Sim,
        [_, var type, var expiresAt] =>
            EnvelopeKind.Command(Wire<CommandType>.Parse(type)!.Value, long.Parse(expiresAt, System.Globalization.CultureInfo.InvariantCulture)),
        _ => throw new ArgumentException("unknown kind", nameof(text)),
    };

    private KeyRing Ring(int epoch) => new(_vectors.Bundle with { Epoch = epoch });
}
