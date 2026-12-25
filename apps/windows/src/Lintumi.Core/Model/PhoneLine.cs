using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lintumi.Core;

/// <summary>Of the contract. Each client picks its shades; orange is kept for codes.</summary>
[JsonConverter(typeof(SimColorConverter))]
public enum SimColor
{
    Gray,
    Blue,
    Violet,
    Pink,
    Green,
}

/// <summary>A SIM the phone has or had, after decryption.</summary>
/// <param name="Slot">Where it is now. Null when it is not in the phone.</param>
public sealed record PhoneLine(string Id, int? Slot, string? Label, string? Carrier, string? Number, SimColor Color)
{
    public bool IsInPhone => Slot is not null;

    /// <summary>
    /// The same in every client: the label, else the carrier, else its place, with the end of the number. Two lines in the phone
    /// that would read the same also say their place.
    /// </summary>
    /// <param name="all">Every line, this one too.</param>
    public string Name(IEnumerable<PhoneLine> all)
    {
        var name = ShortName;
        return IsInPhone && all.Any(other => other.Id != Id && other.IsInPhone && other.ShortName == name)
            ? FormattableString.Invariant($"{name} · SIM {Slot}")
            : name;
    }

    /// <summary>Without the name and the number, in case it ends in a log.</summary>
    public override string ToString() => $"PhoneLine({Id})";

    private string ShortName
    {
        get
        {
            var name = Words(Label) ?? Words(Carrier) ?? NameOf(Slot);
            var digits = Addresses.Digits(Number ?? "");
            return digits.Length == 0 ? name : $"{name} · {digits[^Math.Min(4, digits.Length)..]}";
        }
    }

    internal static string NameOf(int? slot) => slot is null ? "SIM" : FormattableString.Invariant($"SIM {slot}");

    private static string? Words(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>How a line shows beside a text: its name and its color.</summary>
public sealed record LineMark(string Name, SimColor Color)
{
    public override string ToString() => nameof(LineMark);
}

/// <summary>A color that this app does not know is gray.</summary>
internal sealed class SimColorConverter : JsonConverter<SimColor>
{
    public override SimColor Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString() switch
            {
                "blue" => SimColor.Blue,
                "violet" => SimColor.Violet,
                "pink" => SimColor.Pink,
                "green" => SimColor.Green,
                _ => SimColor.Gray,
            };
        }

        reader.Skip();
        return SimColor.Gray;
    }

    public override void Write(Utf8JsonWriter writer, SimColor value, JsonSerializerOptions options) => writer.WriteStringValue(value switch
    {
        SimColor.Blue => "blue",
        SimColor.Violet => "violet",
        SimColor.Pink => "pink",
        SimColor.Green => "green",
        _ => "gray",
    });
}
