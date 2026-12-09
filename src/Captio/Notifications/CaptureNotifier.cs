using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Captio.Core.Notifications;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace Captio.Notifications;

/// <summary>
/// Shows the Windows notification after a capture, with its preview, like the system's own
/// screenshot tool. Captio is not a packaged app, so it registers its app identity (name and
/// icon) under HKCU itself; the installer gives the Start menu shortcut the same identity and
/// removes the registration on uninstall.
/// </summary>
internal sealed partial class CaptureNotifier
{
    /// <summary>App User Model ID shared by the process, the Start menu shortcut and the notifications.</summary>
    public const string AppId = "Captio.App";

    private const string RegistrationKey = @"Software\Classes\AppUserModelId\" + AppId;

    private readonly PreviewStore _previews;
    private readonly string _iconPath;
    private readonly Action<string> _fallback;
    // Activation events only arrive while the notification object is alive.
    private readonly Queue<ToastNotification> _recent = new();
    private ToastNotifier? _notifier;
    private bool _registered;

    /// <param name="dataFolder">Captio's local data folder, for the previews and the notification icon.</param>
    /// <param name="fallback">Text-only notice used when Windows cannot show a notification.</param>
    public CaptureNotifier(string dataFolder, Action<string> fallback)
    {
        _previews = new PreviewStore(Path.Combine(dataFolder, "Previews"));
        _iconPath = Path.Combine(dataFolder, "Captio.png");
        _fallback = fallback;
    }

    /// <summary>
    /// Must run before any window is shown, so the taskbar groups Captio's windows with its
    /// shortcut. Also removes previews whose notifications have expired.
    /// </summary>
    public void Initialize()
    {
        SetCurrentProcessExplicitAppUserModelID(AppId);
        _previews.DeleteExpired(DateTimeOffset.Now);
    }

    /// <param name="previewPng">Already flattened and redacted; wiped once written.</param>
    public void Show(CaptureNotice notice, byte[]? previewPng)
    {
        string? previewPath = null;
        try
        {
            var notifier = GetNotifier();
            // Turned off for Captio in Windows settings, or by policy: say nothing.
            if (!IsEnabled(notifier)) return;

            if (previewPng is not null) previewPath = TryWritePreview(previewPng);

            var xml = new XmlDocument();
            xml.LoadXml(notice.ToToastXml(previewPath));
            var toast = new ToastNotification(xml) { ExpirationTime = DateTimeOffset.Now + PreviewStore.Lifetime };
            if (notice.SavedPath is { } saved) toast.Activated += (_, _) => Open(saved);
            Remember(toast);
            notifier.Show(toast);
        }
        // WinRT failures surface as several exception types; a notification must never end a capture badly.
        catch (Exception)
        {
            if (previewPath is not null) TryDelete(previewPath);
            _fallback($"{notice.Title}: {notice.Body}");
        }
        finally
        {
            if (previewPng is not null) Array.Clear(previewPng);
        }
    }

    private ToastNotifier GetNotifier()
    {
        if (!_registered)
        {
            Register();
            _registered = true;
        }
        return _notifier ??= ToastNotificationManager.CreateToastNotifier(AppId);
    }

    /// <summary>
    /// An unpackaged app without a Start menu shortcut (a development build, for example) gets
    /// "element not found" here even though it can show notifications; then assume they are on
    /// and let Windows decide.
    /// </summary>
    private static bool IsEnabled(ToastNotifier notifier)
    {
        try
        {
            return notifier.Setting == NotificationSetting.Enabled;
        }
        catch (COMException)
        {
            return true;
        }
    }

    /// <summary>Name and icon Windows shows on the notification and in Settings → Notifications.</summary>
    private void Register()
    {
        WriteIcon();
        using var key = Registry.CurrentUser.CreateSubKey(RegistrationKey);
        key.SetValue("DisplayName", "Captio");
        key.SetValue("IconUri", _iconPath);
        key.SetValue("ShowInSettings", 1, RegistryValueKind.DWord);
    }

    /// <summary>The app icon as a PNG, from the same .ico as the executable and the tray.</summary>
    private void WriteIcon()
    {
        var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Captio;component/Assets/Captio.ico"));
        using var stream = resource.Stream;
        var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var largest = decoder.Frames.OrderByDescending(f => f.PixelWidth).First();

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(largest));
        using var png = new MemoryStream();
        encoder.Save(png);
        var bytes = png.ToArray();

        // Rewritten only when the icon changed, for example after an update.
        if (File.Exists(_iconPath) && File.ReadAllBytes(_iconPath).AsSpan().SequenceEqual(bytes)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(_iconPath)!);
        File.WriteAllBytes(_iconPath, bytes);
    }

    /// <summary>A notification without its image is still worth showing.</summary>
    private string? TryWritePreview(byte[] png)
    {
        try
        {
            return _previews.Write(png, DateTimeOffset.Now);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Remember(ToastNotification toast)
    {
        _recent.Enqueue(toast);
        while (_recent.Count > PreviewStore.MaxCount) _recent.Dequeue();
    }

    private static void Open(string path)
    {
        if (!File.Exists(path)) return;
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // No app is associated with PNG files; nothing else to do from a notification.
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SetCurrentProcessExplicitAppUserModelID(string appId);
}
