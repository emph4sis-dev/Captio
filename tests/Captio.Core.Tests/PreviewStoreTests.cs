using Captio.Core.Notifications;

namespace Captio.Core.Tests;

public sealed class PreviewStoreTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    private readonly string _dir = TempDir.Create();

    private string Root => Path.Combine(_dir, "Previews");

    public void Dispose() => TempDir.Delete(_dir);

    [Fact]
    public void Writing_creates_the_folder_and_a_new_file_each_time()
    {
        var store = new PreviewStore(Root);
        var png = TestPng.Create(4, 3);

        var first = store.Write(png, Now);
        var second = store.Write(png, Now);

        Assert.NotEqual(first, second);
        Assert.Equal(png, File.ReadAllBytes(first));
        Assert.Equal(Root, Path.GetDirectoryName(first));
    }

    [Fact]
    public void Previews_older_than_their_lifetime_are_deleted()
    {
        var store = new PreviewStore(Root);
        var old = store.Write(TestPng.Create(1, 1), Now - PreviewStore.Lifetime - TimeSpan.FromMinutes(1));
        var recent = store.Write(TestPng.Create(1, 1), Now - TimeSpan.FromHours(1));

        store.DeleteExpired(Now);

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(recent));
    }

    [Fact]
    public void Only_the_newest_previews_are_kept()
    {
        var store = new PreviewStore(Root);
        var paths = Enumerable.Range(0, PreviewStore.MaxCount + 5)
            .Select(i => store.Write(TestPng.Create(1, 1), Now + TimeSpan.FromSeconds(i)))
            .ToList();

        Assert.Equal(PreviewStore.MaxCount, Directory.GetFiles(Root).Length);
        Assert.All(paths.TakeLast(PreviewStore.MaxCount), p => Assert.True(File.Exists(p)));
    }

    [Fact]
    public void Cleaning_a_missing_folder_does_nothing()
    {
        new PreviewStore(Root).DeleteExpired(Now);

        Assert.False(Directory.Exists(Root));
    }

    [Fact]
    public void A_preview_that_cannot_be_deleted_is_left_for_later()
    {
        var store = new PreviewStore(Root);
        var old = store.Write(TestPng.Create(1, 1), Now - PreviewStore.Lifetime - TimeSpan.FromHours(1));

        using (new FileStream(old, FileMode.Open, FileAccess.Read, FileShare.None))
            store.DeleteExpired(Now); // must not throw

        Assert.True(File.Exists(old));
    }
}
