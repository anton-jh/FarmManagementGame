namespace FarmGame.Desktop.Errors;

/// <summary>Appends failures with full exception details to a log file next to the executable, and to stderr.</summary>
public static class ErrorLog
{
    public static string FilePath { get; } = Path.Combine(AppContext.BaseDirectory, "farmgame.log");

    public static void Write(string context, Exception exception)
    {
        var entry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {context}{Environment.NewLine}{exception}{Environment.NewLine}";
        Console.Error.Write(entry);
        try
        {
            File.AppendAllText(FilePath, entry);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not write to {FilePath}: {ex.Message}");
        }
    }
}
