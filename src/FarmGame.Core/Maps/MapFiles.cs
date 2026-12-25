namespace FarmGame.Core.Maps;

/// <summary>File helpers for map folders.</summary>
public static class MapFiles
{
    /// <summary>
    /// Has <paramref name="write"/> make a temporary file next to <paramref name="path"/>, then moves it into place.
    /// A failure leaves any file already at <paramref name="path"/> as it was and removes the temporary file.
    /// </summary>
    public static void WriteAtomically(string path, Action<string> write)
    {
        var temp = path + ".tmp";
        try
        {
            if (File.Exists(temp)) File.Delete(temp);
            write(temp);
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                throw new IOException($"Writing '{path}' failed, and the temporary file '{temp}' couldn't be removed.", new AggregateException(ex, cleanup));
            }
            throw;
        }
    }
}
