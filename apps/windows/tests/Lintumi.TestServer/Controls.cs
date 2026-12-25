using System.Security.Cryptography;
using System.Text;
using Lintumi.Core;

namespace Lintumi.TestServer;

/// <summary>Drives the server and the phone with one line at a time, from the terminal or <c>POST /test</c>.</summary>
internal sealed class Controls(Host host, PretendPhone phone)
{
    public const string Help = """
        lintumi://link?...     the phone scans this QR code
        text [options] <words> a text arrives, from Marina
        code [options] [code]  a text with a code arrives, from Banco Aurora; prints the code
           --sim 1|2|none   --from <number or name>   --photo   --file
        online, offline        the phone's connection
        deliver, fail, uncertain, expire, hold
                               what happens to texts from now on; +15550100099 always fails
        pace <ms>              between the steps of a text (400)
        rotate                 a new key for the linked devices
        forge                  a key that is not the phone's: the app must refuse it
        unlink                 the phone unlinks every device
        tokens                 the app's session runs out: it must refresh it
        server on|silent|down  silent takes requests and never answers; down says 503
        commands               what the app asked for, opened, as JSON
        state                  where things stand, as JSON
        """;

    /// <summary>Throws <see cref="ArgumentException"/> for a line it does not know.</summary>
    public async Task<string> RunAsync(string line)
    {
        line = line.Trim();
        if (line.StartsWith("lintumi://", StringComparison.Ordinal))
        {
            return "linked " + await phone.ApproveAsync(Parse(line));
        }

        var (word, rest) = Split(line);
        switch (word)
        {
            case "text":
                return await ReceiveAsync(rest, isCode: false);
            case "code":
                return await ReceiveAsync(rest, isCode: true);
            case "online":
                phone.GoOnline();
                break;
            case "offline":
                await phone.GoOfflineAsync();
                break;
            case "deliver" or "fail" or "uncertain" or "expire" or "hold":
                phone.Answer = Enum.Parse<SendAnswer>(word, ignoreCase: true);
                if (phone.IsOnline)
                {
                    await phone.WorkAsync();
                }

                break;
            case "pace" when int.TryParse(rest, out var pace) && pace is >= 0 and <= 60_000:
                phone.Pace = TimeSpan.FromMilliseconds(pace);
                break;
            case "rotate":
                await phone.RotateAsync();
                break;
            case "forge":
                await phone.ForgeAsync();
                break;
            case "unlink":
                foreach (var device in phone.LinkedDevices)
                {
                    await UnlinkAsync(device);
                }

                break;
            case "tokens":
                host.Api.ExpireAccess();
                break;
            case "server" when rest is "on" or "silent" or "down":
                host.Mode = Enum.Parse<ServerMode>(rest, ignoreCase: true);
                break;
            case "commands":
                return Json(Commands());
            case "state":
                return Json(new
                {
                    phoneOnline = phone.IsOnline,
                    answer = phone.Answer.ToString(),
                    server = host.Mode.ToString(),
                    epoch = phone.Bundle.Epoch,
                    devices = phone.LinkedDevices,
                });
            case "help":
                return Help;
            default:
                throw new ArgumentException("Not a command:\n" + Help);
        }

        return "ok";
    }

    private static (string Word, string Tail) Split(string text)
    {
        var parts = text.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return (parts.ElementAtOrDefault(0) ?? "", parts.ElementAtOrDefault(1) ?? "");
    }

    private static string Json(object value) => Encoding.UTF8.GetString(CoreJson.Encode(value));

    private static PairingLink Parse(string text)
    {
        var values = Uri.TryCreate(text, UriKind.Absolute, out var link)
            ? link.Query.TrimStart('?').Split('&').Select(pair => pair.Split('=', 2)).Where(pair => pair.Length == 2)
                .DistinctBy(pair => pair[0]).ToDictionary(pair => pair[0], pair => pair[1], StringComparer.Ordinal)
            : [];
        try
        {
            return new(values["id"], values["k"], Base64Url.Decode(values["s"]));
        }
        catch (Exception error) when (error is KeyNotFoundException or CryptoException)
        {
            throw new ArgumentException("Not the text of a QR code. It has &: put it in single quotes.");
        }
    }

    private async Task<string> ReceiveAsync(string rest, bool isCode)
    {
        int? sim = 1;
        var from = isCode ? SampleData.Bank : SampleData.Marina;
        PhoneFile? file = null;
        while (rest.StartsWith("--", StringComparison.Ordinal))
        {
            (var option, rest) = Split(rest);
            var value = "";
            if (option is "--sim" or "--from")
            {
                (value, rest) = Split(rest);
            }

            switch (option)
            {
                case "--sim" when value is "1" or "2" or "none":
                    sim = value == "none" ? null : value[0] - '0';
                    break;
                case "--from" when value.Length > 0:
                    from = value;
                    break;
                case "--photo":
                    file = SampleData.Photo();
                    break;
                case "--file":
                    file = SampleData.Document();
                    break;
                default:
                    throw new ArgumentException("Not an option: " + option);
            }
        }

        if (!isCode)
        {
            return "id " + await phone.ReceiveAsync(from, rest.Length > 0 || file is not null ? rest : "Can you call me?", sim, file);
        }

        var code = rest.Length > 0 ? rest : RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await phone.ReceiveAsync(from, $"{code} is your access code. We never call to ask for it.", sim, file);
        return code;
    }

    private async Task UnlinkAsync(string device)
    {
        try
        {
            await phone.UnlinkAsync(device);
        }
        catch (ApiException error) when (error.Status == 404)
        {
            // The app left by itself. Forgotten here too.
        }
    }

    private object Commands()
    {
        var states = host.Api.CommandStates();
        return phone.Done.Select(done => new { done.Id, done.Type, state = states[done.Id], done.Addresses, done.Body, done.Sim, done.SimId, done.ConversationId, done.UpTo, done.MessageIds })
            .ToArray();
    }
}
