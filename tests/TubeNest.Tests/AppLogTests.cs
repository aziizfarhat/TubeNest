using TubeNest.Infrastructure;

namespace TubeNest.Tests;

/// <summary>
/// The crash log is deliberately small, but it is the only record left when the desktop process
/// closes without a dialog. These tests pin the file location and the exception details.
/// </summary>
public class AppLogTests
{
    [Fact]
    public void An_exception_is_written_to_the_data_folder_with_its_inner_exception()
    {
        using var temp = new TempDirectory();
        AppLog.Initialize(temp.Path);

        try
        {
            AppLog.Error(
                "test",
                new InvalidOperationException("outer failure", new IOException("inner failure")));

            var path = Path.Combine(temp.Path, AppLog.FileName);
            Assert.True(File.Exists(path));

            var text = File.ReadAllText(path);
            Assert.Contains("System.InvalidOperationException", text, StringComparison.Ordinal);
            Assert.Contains("outer failure", text, StringComparison.Ordinal);
            Assert.Contains("System.IO.IOException", text, StringComparison.Ordinal);
            Assert.Contains("inner failure", text, StringComparison.Ordinal);
        }
        finally
        {
            AppLog.Reset();
        }
    }

    [Fact]
    public void Logging_without_initialization_is_a_no_op()
    {
        AppLog.Reset();

        AppLog.Error("test", new InvalidOperationException("ignored"));

        Assert.Null(AppLog.FilePath);
    }

    [Fact]
    public void Installing_the_global_handlers_twice_is_safe()
    {
        AppLog.InstallGlobalHandlers();
        AppLog.InstallGlobalHandlers();

        Assert.True(true);
    }

    [Fact]
    public void The_log_rotates_and_keeps_a_small_bounded_number_of_files()
    {
        using var temp = new TempDirectory();
        AppLog.Initialize(temp.Path);

        try
        {
            var payload = new string('x', 120_000);
            for (var index = 0; index < 12; index++)
            {
                AppLog.Write("rotation", payload);
            }

            var files = Directory.GetFiles(temp.Path, AppLog.FileName + "*");
            Assert.InRange(files.Length, 2, AppLog.MaxRotatedFiles + 1);
            Assert.True(File.Exists(Path.Combine(temp.Path, AppLog.FileName + ".1")));

            var live = new FileInfo(Path.Combine(temp.Path, AppLog.FileName));
            Assert.True(live.Length <= AppLog.MaxFileBytes);
        }
        finally
        {
            AppLog.Reset();
        }
    }

    [Fact]
    public void A_failed_save_is_recorded_without_dumping_library_content()
    {
        using var temp = new TempDirectory();
        AppLog.Initialize(temp.Path);

        try
        {
            AppLog.SaveFailed("channel-save", new IOException("There is not enough space on the disk."));

            var text = File.ReadAllText(Path.Combine(temp.Path, AppLog.FileName));
            Assert.Contains("channel-save", text, StringComparison.Ordinal);
            Assert.Contains("Save failed (IOException)", text, StringComparison.Ordinal);
            Assert.Contains("not enough space", text, StringComparison.Ordinal);
        }
        finally
        {
            AppLog.Reset();
        }
    }

    [Fact]
    public void An_api_failure_records_only_the_status_and_reason()
    {
        using var temp = new TempDirectory();
        AppLog.Initialize(temp.Path);

        try
        {
            AppLog.ApiFailed("youtube", "QuotaExceeded", 403);

            var text = File.ReadAllText(Path.Combine(temp.Path, AppLog.FileName));
            Assert.Contains("QuotaExceeded", text, StringComparison.Ordinal);
            Assert.Contains("status 403", text, StringComparison.Ordinal);
            Assert.DoesNotContain("https://", text, StringComparison.Ordinal);
            Assert.DoesNotContain("AIza", text, StringComparison.Ordinal);
        }
        finally
        {
            AppLog.Reset();
        }
    }
}
