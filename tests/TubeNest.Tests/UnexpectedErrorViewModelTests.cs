using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// The global error dialog must be localized, actionable and safe: details may be copied, but a
/// key or a key-bearing request URL must never reach the clipboard or the log folder hint.
/// </summary>
public class UnexpectedErrorViewModelTests
{
    [Fact]
    public void The_dialog_is_localized_and_points_at_the_data_folder()
    {
        var localization = TestData.CreateLocalization();
        var viewModel = new UnexpectedErrorViewModel(
            localization,
            new InvalidOperationException("boom"),
            "/tmp/tubenest");

        Assert.Equal("Something went wrong", viewModel.Title);
        Assert.Contains("saved data is safe", viewModel.Body, StringComparison.Ordinal);
        Assert.Equal("/tmp/tubenest", viewModel.LogFolder);
        Assert.Contains("System.InvalidOperationException", viewModel.Details, StringComparison.Ordinal);

        localization.SetLanguage("fr");
        var french = new UnexpectedErrorViewModel(
            localization,
            new InvalidOperationException("boom"),
            "/tmp/tubenest");

        Assert.Equal("Une erreur inattendue est survenue", french.Title);
        Assert.Equal("Dossier des journaux", french.LogFolderLabel);
    }

    [Fact]
    public void Copied_details_redact_key_like_values()
    {
        var exception = new InvalidOperationException(
            "request failed for https://www.googleapis.com/youtube/v3/channels?key=AIzaSecretValue");
        var viewModel = new UnexpectedErrorViewModel(
            TestData.CreateLocalization(),
            exception,
            "/tmp/tubenest");

        Assert.DoesNotContain("AIzaSecretValue", viewModel.DiagnosticText, StringComparison.Ordinal);
        Assert.Contains("redacted", viewModel.DiagnosticText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Copy_feedback_is_localized_and_starts_empty()
    {
        var viewModel = new UnexpectedErrorViewModel(
            TestData.CreateLocalization(),
            new InvalidOperationException("boom"),
            "/tmp/tubenest");

        Assert.Empty(viewModel.CopyStatus);

        viewModel.MarkCopied(success: true);
        Assert.Equal("Details copied to the clipboard.", viewModel.CopyStatus);

        viewModel.MarkCopied(success: false);
        Assert.Equal("Could not copy the details.", viewModel.CopyStatus);
    }
}
