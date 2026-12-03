using TubeNest.Persistence;

namespace TubeNest.Tests;

public class AppDataPathsTests
{
    [Fact]
    public void Release_and_development_builds_use_different_folders()
    {
        var release = AppDataPaths.ResolveRoot(isDevelopment: false);
        var development = AppDataPaths.ResolveRoot(isDevelopment: true);

        Assert.NotEqual(release, development);
        Assert.Equal(AppDataPaths.ProductFolderName, Path.GetFileName(release));
        Assert.Equal(AppDataPaths.DevelopmentFolderName, Path.GetFileName(development));
    }

    [Fact]
    public void The_root_is_absolute_and_below_an_operating_system_application_data_folder()
    {
        var root = AppDataPaths.ResolveRoot(isDevelopment: false);

        Assert.True(Path.IsPathRooted(root));

        var expectedBase = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(expectedBase))
        {
            expectedBase = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        Assert.StartsWith(Path.GetFullPath(expectedBase), Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void An_explicit_data_directory_override_is_used_and_ignores_the_build_flavour()
    {
        var overrideDirectory = Path.Combine(
            Path.GetTempPath(),
            "tubenest-data-override-" + Guid.NewGuid().ToString("N"));
        var previous = Environment.GetEnvironmentVariable(AppDataPaths.DataDirectoryEnvironmentVariable);

        try
        {
            Environment.SetEnvironmentVariable(
                AppDataPaths.DataDirectoryEnvironmentVariable,
                overrideDirectory);

            Assert.Equal(Path.GetFullPath(overrideDirectory), AppDataPaths.ResolveRoot(isDevelopment: false));
            Assert.Equal(Path.GetFullPath(overrideDirectory), AppDataPaths.ResolveRoot(isDevelopment: true));
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                AppDataPaths.DataDirectoryEnvironmentVariable,
                previous);
        }
    }

    [Fact]
    public void Persistence_paths_place_every_file_in_the_data_folder()
    {
        var paths = new PersistencePaths("unit-test-data");

        Assert.Equal(Path.Combine("unit-test-data", "settings.json"), paths.SettingsFile);
        Assert.Equal(Path.Combine("unit-test-data", "channels.json"), paths.ChannelsFile);
        Assert.Equal(Path.Combine("unit-test-data", "categories.json"), paths.CategoriesFile);
        Assert.Equal(Path.Combine("unit-test-data", "secrets.json"), paths.SecretsFile);
    }
}
