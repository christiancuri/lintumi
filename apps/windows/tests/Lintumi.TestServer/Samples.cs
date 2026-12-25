using System.IO.Compression;
using System.Text;
using Lintumi.Core;

namespace Lintumi.TestServer;

/// <param name="From">In a group, who wrote it.</param>
internal sealed record SampleText(bool IsMine, string Body, int MinutesAgo, bool IsUnread = false, string? From = null);

/// <param name="People">Without a name: not a contact.</param>
internal sealed record SampleConversation(IReadOnlyList<Person> People, int? Sim, IReadOnlyList<SampleText> Texts);

/// <summary>Invented people and texts, with numbers that belong to nobody.</summary>
internal static class SampleData
{
    public const string Marina = "+551155500118";
    public const string Bank = "BancoAurora";

    private const string Tomas = "+552155500177";
    private const int Day = 24 * 60;

    public static SimPayload[] Lines { get; } =
    [
        new(1, null, "Claro", "+5511555501234", SimColor.Blue),
        new(2, "Work", "Vivo", "+5511555500162", SimColor.Violet),
    ];

    public static IReadOnlyList<SampleConversation> Conversations(bool portuguese)
    {
        string Say(string english, string brazilian) => portuguese ? brazilian : english;
        return
        [
            new([new("Marina Sales", Marina)], 1,
            [
                new(false, Say("Dinner tonight? Just us, nothing fancy", "Jantar hoje? Só a gente, nada demais"), 66),
                new(true, Say("Yes! Your place or mine?", "Sim! Na sua casa ou na minha?"), 65),
                new(false, Say("Can you bring the good olive oil?", "Você traz aquele azeite bom?"), 63),
                new(true, Say("Already in the bag", "Já está na sacola"), 62),
                new(false, Say("Perfect, see you at 7 then", "Perfeito, até as 7 então"), 61, IsUnread: true),
            ]),
            new([new("Banco Aurora", Bank)], 1,
            [
                new(false, Say("Banco Aurora: purchase of R$ 64,90 approved at Padaria Central.", "Banco Aurora: compra de R$ 64,90 aprovada na Padaria Central."), 95),
                new(false, Say("Banco Aurora: 482 913 is your access code. We never call to ask for it.", "Banco Aurora: 482 913 é o seu código de acesso. Nunca ligamos para pedir."), 90, IsUnread: true),
            ]),
            new([new("", "Pixwave")], 1, [new(false, Say("Use code 7305 to sign in to Pixwave.", "Pixwave: use o código 7305 para entrar."), 170)]),
            new([new("Tomás Rey", Tomas)], 2,
            [
                new(false, Say("Can you send me the floor plan?", "Você me manda a planta do apartamento?"), 271),
                new(true, Say("I will send it tonight", "Mando hoje à noite"), 270),
            ]),
            new([new("Correio Express", "5552")], null, [new(false, Say("Your parcel arrives today, 2 to 6 pm", "Sua encomenda chega hoje, das 14h às 18h"), 320)]),
            new([new("", "+551155500142")], 1, [new(false, Say("Hi, is the bike still available?", "Oi, a bicicleta ainda está à venda?"), 2 * Day)]),
            new([new("Marina Sales", Marina), new("Tomás Rey", Tomas)], 2,
            [
                new(false, Say("Who is bringing the cake?", "Quem leva o bolo?"), (4 * Day) + 2, From: Tomas),
                new(false, Say("I am!", "Eu levo!"), 4 * Day, From: Marina),
            ]),
        ];
    }

    /// <summary>A small picture, made here: a sunset of two colors.</summary>
    public static PhoneFile Photo()
    {
        const int Width = 320, Height = 240;
        var rows = new byte[Height * (1 + (Width * 3))];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var at = (y * (1 + (Width * 3))) + 1 + (x * 3);
                rows[at] = (byte)(255 - (y / 3));
                rows[at + 1] = (byte)(170 - (y / 2));
                rows[at + 2] = (byte)(90 + (x / 4));
            }
        }

        using var file = new MemoryStream();
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        // 8 bits for each color, no transparency.
        Chunk(file, "IHDR", [0, 0, Width >> 8, Width & 0xFF, 0, 0, 0, Height, 8, 2, 0, 0, 0]);
        using var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(rows);
        }

        Chunk(file, "IDAT", packed.ToArray());
        Chunk(file, "IEND", []);
        return new("sunset.png", "image/png", file.ToArray());
    }

    public static PhoneFile Document() => new("notes.txt", "text/plain", "Invented notes.\n"u8.ToArray());

    private static void Chunk(MemoryStream file, string name, byte[] data)
    {
        byte[] body = [.. Encoding.ASCII.GetBytes(name), .. data];
        var crc = 0xFFFFFFFF;
        foreach (var value in body)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xEDB88320;
            }
        }

        file.Write(BigEndian((uint)data.Length));
        file.Write(body);
        file.Write(BigEndian(~crc));
    }

    private static byte[] BigEndian(uint value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
}
