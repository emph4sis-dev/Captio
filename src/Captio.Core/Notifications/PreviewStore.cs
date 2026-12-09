namespace Captio.Core.Notifications;

/// <summary>
/// Small preview images shown in capture notifications. Windows reads a notification's image
/// from a file, so each preview lives in a private folder for as long as its notification can
/// still be seen in the notification center, and is deleted after that.
/// </summary>
public sealed class PreviewStore(string root)
{
    /// <summary>How long a notification stays in the notification center, and so its preview on disk.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    /// <summary>Older previews are deleted beyond this count, even within their lifetime.</summary>
    public const int MaxCount = 20;

    public string Root { get; } = root;

    /// <summary>Writes a preview and returns its full path. Removes expired previews first.</summary>
    public string Write(ReadOnlySpan<byte> png, DateTimeOffset now)
    {
        Directory.CreateDirectory(Root);
        DeleteExpired(now, keep: MaxCount - 1);
        var path = Path.Combine(Root, $"{now.UtcDateTime:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.png");
        using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write)) file.Write(png);
        File.SetLastWriteTimeUtc(path, now.UtcDateTime);
        return path;
    }

    /// <summary>
    /// Deletes previews older than <see cref="Lifetime"/> and all but the newest <paramref name="keep"/>.
    /// Never throws: a preview still in use is simply left for the next cleanup.
    /// </summary>
    public void DeleteExpired(DateTimeOffset now, int keep = MaxCount)
    {
        FileInfo[] files;
        try
        {
            if (!Directory.Exists(Root)) return;
            files = new DirectoryInfo(Root).GetFiles("*.png");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return;
        }

        var newestFirst = files.OrderByDescending(f => f.LastWriteTimeUtc).ToList();
        for (var i = 0; i < newestFirst.Count; i++)
        {
            var file = newestFirst[i];
            if (i < keep && now.UtcDateTime - file.LastWriteTimeUtc < Lifetime) continue;
            try
            {
                file.Delete();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
