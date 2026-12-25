using Lintumi.Core;

namespace Lintumi.TestServer;

/// <summary>
/// lintumi-test-server [--port 3100] [--pt] [--empty] [--verbose]
/// </summary>
public static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var port = 3100;
        var portAt = Array.IndexOf(args, "--port");
        if (portAt >= 0 && (!int.TryParse(args.ElementAtOrDefault(portAt + 1), out port) || port is < 1 or > 65535))
        {
            await Console.Error.WriteLineAsync("--port needs a number");
            return 2;
        }

        Host host;
        try
        {
            host = await Host.StartAsync(port, args.Contains("--verbose") ? Console.WriteLine : null);
        }
        catch (IOException)
        {
            await Console.Error.WriteLineAsync($"Port {port} is taken.");
            return 1;
        }

        await using (host)
        {
            using var transport = new HttpTransport();
            using var phone = await PretendPhone.RegisterAsync(new($"http://localhost:{port}"), transport);
            phone.Pace = TimeSpan.FromMilliseconds(400);
            if (!args.Contains("--empty"))
            {
                await phone.PutLinesAsync(SampleData.Lines);
                await phone.AddAsync(SampleData.Conversations(args.Contains("--pt")));
            }

            phone.GoOnline();
            var controls = new Controls(host, phone);
            host.Controls = controls.RunAsync;
            Console.WriteLine($"Ready on http://localhost:{port}. Type a line, or: curl -s localhost:{port}/test -d 'code --sim 2'");
            Console.WriteLine(Controls.Help);
            await ReadLinesAsync(controls, host.Stopping);
            await phone.GoOfflineAsync();
        }

        return 0;
    }

    /// <summary>Until "quit" or Ctrl+C. Without a terminal it goes on, and only /test drives it.</summary>
    private static async Task ReadLinesAsync(Controls controls, CancellationToken stopping)
    {
        var stop = new TaskCompletionSource();
        using var ending = stopping.Register(() => stop.TrySetResult());
        _ = Task.Run(async () =>
        {
            while (Console.ReadLine() is { } line)
            {
                if (line.Trim() == "quit")
                {
                    stop.TrySetResult();
                    return;
                }

                try
                {
                    Console.WriteLine(await controls.RunAsync(line));
                }
                catch (Exception error) when (error is ArgumentException or ApiException)
                {
                    Console.WriteLine(error.Message);
                }
            }
        }, stopping);
        await stop.Task;
    }
}
