using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;

#pragma warning disable xUnit1051

namespace TubeNest.Tests;

/// <summary>
/// Pins the opt-in guard that turns an off-UI-thread mutation of observable state into an
/// immediate, actionable exception. The same guard is used by the headless flow tests.
/// </summary>
public class UiThreadDiagnosticsTests
{
    [Fact]
    public void Observable_state_mutated_off_the_ui_thread_throws()
    {
        var uiThread = Environment.CurrentManagedThreadId;
        var library = new ChannelLibrary();
        var catalog = TestData.CreateCatalog();

        UiThreadDiagnostics.Enable(() => Environment.CurrentManagedThreadId == uiThread);
        try
        {
            library.Add(TestData.CreateChannel("OnUi"));
            catalog.NotifyChanged();

            var libraryFailure = RunOnDedicatedThread(
                () => library.Add(TestData.CreateChannel("OffUi")));
            var catalogFailure = RunOnDedicatedThread(catalog.NotifyChanged);

            Assert.IsType<InvalidOperationException>(libraryFailure);
            Assert.IsType<InvalidOperationException>(catalogFailure);
        }
        finally
        {
            UiThreadDiagnostics.Disable();
        }
    }

    /// <summary>
    /// A dedicated thread avoids xUnit's thread pool, where a queued delegate can occasionally run
    /// on the same managed thread id as the test and hide the violation.
    /// </summary>
    private static Exception? RunOnDedicatedThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });

        thread.Start();
        thread.Join();
        return failure;
    }

    [Fact]
    public async Task The_guard_is_inert_when_disabled()
    {
        UiThreadDiagnostics.Disable();
        var library = new ChannelLibrary();

        await Task.Run(() => library.Add(TestData.CreateChannel("OffUi")));

        Assert.Single(library);
    }

    [Fact]
    public void The_guard_reports_the_operation_that_violated_the_rule()
    {
        var library = new ChannelLibrary();
        UiThreadDiagnostics.Enable(() => false);

        try
        {
            var exception = Assert.Throws<InvalidOperationException>(
                () => library.Add(TestData.CreateChannel("OffUi")));

            Assert.Contains("ChannelLibrary", exception.Message, StringComparison.Ordinal);
            Assert.Contains("IUiDispatcher", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            UiThreadDiagnostics.Disable();
        }
    }
}
