using TubeNest.Infrastructure;

namespace TubeNest.Tests;

/// <summary>
/// The guard must prevent a second process from writing the same profile, survive a crashed
/// process that left the marker file behind, and never block startup in a read-only folder.
/// </summary>
public class SingleInstanceGuardTests
{
    [Fact]
    public void A_second_acquire_fails_while_the_first_guard_is_held()
    {
        using var temp = new TempDirectory();

        Assert.True(SingleInstanceGuard.TryAcquire(temp.Path, out var first));
        Assert.NotNull(first);

        Assert.False(SingleInstanceGuard.TryAcquire(temp.Path, out var second));
        Assert.Null(second);

        first!.Dispose();

        Assert.True(SingleInstanceGuard.TryAcquire(temp.Path, out var third));
        third!.Dispose();
    }

    [Fact]
    public void A_leftover_marker_from_a_crash_does_not_block_the_next_launch()
    {
        using var temp = new TempDirectory();
        var marker = Path.Combine(temp.Path, SingleInstanceGuard.LockFileName);
        File.WriteAllText(marker, "pid=999999");

        Assert.True(SingleInstanceGuard.TryAcquire(temp.Path, out var guard));
        Assert.NotNull(guard);
        guard!.Dispose();

        // The marker stays behind by design; the next launch simply opens it again.
        Assert.True(File.Exists(marker));
        Assert.True(SingleInstanceGuard.TryAcquire(temp.Path, out var next));
        next!.Dispose();
    }

    [Fact]
    public void An_unavailable_folder_still_allows_the_app_to_start()
    {
        using var temp = new TempDirectory();
        var pathThatIsAFile = Path.Combine(temp.Path, "not-a-folder");
        File.WriteAllText(pathThatIsAFile, "occupied");

        Assert.True(SingleInstanceGuard.TryAcquire(pathThatIsAFile, out var guard));
        Assert.Null(guard);
    }
}
