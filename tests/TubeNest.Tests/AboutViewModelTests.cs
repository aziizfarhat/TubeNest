using TubeNest.Infrastructure;
using TubeNest.Persistence;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

public class AboutViewModelTests
{
    [Fact]
    public void Reports_the_assembly_version_configuration_runtime_and_data_folder()
    {
        using var temp = new TempDirectory();
        var viewModel = new AboutViewModel(new PersistencePaths(temp.Path));

        Assert.Equal(AppInfo.Version, viewModel.Version);
        Assert.Equal(temp.Path, viewModel.DataDirectory);
        Assert.Equal(AppInfo.RepositoryUrl, viewModel.RepositoryUri.AbsoluteUri);
        Assert.Equal(AppInfo.LicenseUrl, viewModel.LicenseUri.AbsoluteUri);
        Assert.EndsWith("/LICENSE", viewModel.LicenseUri.AbsoluteUri, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(viewModel.DotNetVersion));
        Assert.False(string.IsNullOrWhiteSpace(viewModel.AvaloniaVersion));
        Assert.False(string.IsNullOrWhiteSpace(viewModel.OperatingSystem));

#if DEBUG
        Assert.Equal("Debug", viewModel.BuildConfiguration);
#else
        Assert.Equal("Release", viewModel.BuildConfiguration);
#endif

        Assert.Contains(viewModel.Version, viewModel.DiagnosticText);
        Assert.Contains(viewModel.DotNetVersion, viewModel.DiagnosticText);
        Assert.Contains(viewModel.AvaloniaVersion, viewModel.DiagnosticText);
        Assert.Contains(viewModel.OperatingSystem, viewModel.DiagnosticText);
        Assert.Contains(viewModel.DataDirectory, viewModel.DiagnosticText);
    }

    [Fact]
    public void Diagnostic_text_contains_no_secrets_and_no_api_key()
    {
        using var temp = new TempDirectory();
        var viewModel = new AboutViewModel(new PersistencePaths(temp.Path));

        Assert.DoesNotContain("secret", viewModel.DiagnosticText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("api key", viewModel.DiagnosticText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("apikey", viewModel.DiagnosticText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(PersistencePaths.SecretsFileName, viewModel.DiagnosticText, StringComparison.OrdinalIgnoreCase);
    }
}
