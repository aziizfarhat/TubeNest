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
}
