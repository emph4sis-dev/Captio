using System.Security;

namespace Captio.Core.Notifications;

/// <summary>
/// What the notification after a capture says.
/// </summary>
/// <param name="SavedPath">The saved file, opened when the notification is clicked; null when only copied.</param>
public sealed record CaptureNotice(string Title, string Body, string? SavedPath)
{
    public static CaptureNotice Saved(string path) =>
        new("Captura guardada", Path.GetFileName(path), path);

    /// <param name="savedPath">Set when "also save when copying" kept a copy in the capture folder.</param>
    public static CaptureNotice Copied(string? savedPath) => savedPath is null
        ? new("Captura copiada", "Pégala donde quieras con Ctrl+V.", null)
        : new("Captura copiada y guardada", Path.GetFileName(savedPath), savedPath);

    /// <summary>
    /// Toast XML with the text and, when given, the preview as a full-width image under it.
    /// A click activates the app in the foreground; the app opens <see cref="SavedPath"/>.
    /// </summary>
    public string ToToastXml(string? previewPath)
    {
        var image = previewPath is null ? "" : $"<image src=\"{Escape(new Uri(previewPath).AbsoluteUri)}\"/>";
        return "<toast activationType=\"foreground\" launch=\"capture\">" +
               "<visual><binding template=\"ToastGeneric\">" +
               $"<text>{Escape(Title)}</text><text>{Escape(Body)}</text>{image}" +
               "</binding></visual>" +
               "</toast>";
    }

    private static string Escape(string text) => SecurityElement.Escape(text);
}
