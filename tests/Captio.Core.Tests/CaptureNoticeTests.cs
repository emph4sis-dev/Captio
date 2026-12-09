using System.Xml.Linq;
using Captio.Core.Notifications;

namespace Captio.Core.Tests;

public sealed class CaptureNoticeTests
{
    [Fact]
    public void A_saved_capture_names_its_file_and_opens_it()
    {
        var notice = CaptureNotice.Saved(@"C:\Users\Ana\Pictures\Screenshots\Captura de pantalla 2026-12-09 101500.png");

        Assert.Equal("Captura guardada", notice.Title);
        Assert.Equal("Captura de pantalla 2026-12-09 101500.png", notice.Body);
        Assert.NotNull(notice.SavedPath);
    }

    [Fact]
    public void A_copied_capture_has_nothing_to_open()
    {
        var notice = CaptureNotice.Copied(savedPath: null);

        Assert.Equal("Captura copiada", notice.Title);
        Assert.Null(notice.SavedPath);
    }

    [Fact]
    public void A_copy_that_also_saved_says_so()
    {
        var notice = CaptureNotice.Copied(@"D:\Capturas\Screenshot 2026-12-09 101500.png");

        Assert.Equal("Captura copiada y guardada", notice.Title);
        Assert.Equal("Screenshot 2026-12-09 101500.png", notice.Body);
        Assert.Equal(@"D:\Capturas\Screenshot 2026-12-09 101500.png", notice.SavedPath);
    }

    [Fact]
    public void Toast_xml_is_well_formed_with_the_preview_as_a_file_uri()
    {
        var notice = CaptureNotice.Saved(@"D:\Capturas & más\<raro>.png");

        var xml = XDocument.Parse(notice.ToToastXml(@"C:\Users\Ana\AppData\Local\Captio\Previews\a b.png"));

        var texts = xml.Descendants("text").Select(t => t.Value).ToList();
        Assert.Equal(["Captura guardada", "<raro>.png"], texts);
        Assert.Equal("file:///C:/Users/Ana/AppData/Local/Captio/Previews/a%20b.png", xml.Descendants("image").Single().Attribute("src")!.Value);
        Assert.Equal("foreground", xml.Root!.Attribute("activationType")!.Value);
    }

    [Fact]
    public void Toast_xml_without_a_preview_has_no_image()
    {
        var xml = XDocument.Parse(CaptureNotice.Copied(null).ToToastXml(previewPath: null));

        Assert.Empty(xml.Descendants("image"));
    }
}
