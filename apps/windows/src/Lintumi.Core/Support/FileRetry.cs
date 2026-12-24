namespace Lintumi.Core;

/// <summary>On Windows an antivirus or a backup can hold a file for a moment.</summary>
internal static class FileRetry
{
    private const int Attempts = 6;

    public static void Run(Action work)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                work();
                return;
            }
            catch (Exception error) when (attempt < Attempts && error is (IOException or UnauthorizedAccessException))
            {
                Thread.Sleep(20 << attempt);
            }
        }
    }
}
