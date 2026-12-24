using QRCoder;

namespace Lintumi.Desktop;

/// <summary>The squares of a QR code, without the quiet zone.</summary>
public sealed class QrCode
{
    private const int QuietZone = 4;

    private readonly bool[,] _squares;

    private QrCode(bool[,] squares) => _squares = squares;

    public int Size => _squares.GetLength(0);

    public bool IsDark(int x, int y) => _squares[y, x];

    /// <summary>The highest correction level: the mark covers the middle.</summary>
    public static QrCode Encode(string text)
    {
        using var data = QRCodeGenerator.GenerateQrCode(text, QRCodeGenerator.ECCLevel.H);
        var size = data.ModuleMatrix.Count - (2 * QuietZone);
        var squares = new bool[size, size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                squares[y, x] = data.ModuleMatrix[y + QuietZone][x + QuietZone];
            }
        }

        return new QrCode(squares);
    }
}
