using Avalonia.Headless.XUnit;
using Microsoft.Extensions.DependencyInjection;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// Boots the real composition root twice against the same temporary folder to prove that
/// preferences and channels survive a restart, and that startup itself writes nothing.
/// </summary>
public class StartupPersistenceTests
{
    private static CompositionRootOptions Options(TempDirectory temp) => new()
    {
        DataDirectory = temp.Path,
        UseDevelopmentSeedData = false,
    };

    [AvaloniaFact]
    public void Settings_and_channels_are_restored_after_a_restart()
    {
        using var temp = new TempDirectory();
        var options = Options(temp);
        var channelId = Guid.NewGuid();

        using (var first = CompositionRoot.Build(options))
        {
            var library = first.GetRequiredService<ChannelLibrary>();
            library.Add(new Channel
            {
                Id = channelId,
                Name = "Persisted Channel",
                Url = "https://www.youtube.com/@persisted",
                CategoryId = BuiltInCategories.ScienceId,
            });

            first.GetRequiredService<ISettingsService>().Update(current => current with
            {
                Language = "fr",
                Theme = AppTheme.Dark,
                AccentColor = "#123ABC",
                DefaultView = LibraryViewMode.List,
                CardSize = CardSize.Large,
            });

            first.GetRequiredService<ISettingsService>().FlushAsync().GetAwaiter().GetResult();
            first.GetRequiredService<ChannelLibraryPersistence>().FlushAsync().GetAwaiter().GetResult();
        }

        Assert.True(File.Exists(Path.Combine(temp.Path, "settings.json")));
        Assert.True(File.Exists(Path.Combine(temp.Path, "channels.json")));

        using var second = CompositionRoot.Build(options);

        Assert.Equal("fr", second.GetRequiredService<ILocalizationService>().CurrentLanguage);
        Assert.Equal(AppTheme.Dark, second.GetRequiredService<IThemeService>().Current);

        var restoredSettings = second.GetRequiredService<ISettingsService>().Current;
        Assert.Equal("fr", restoredSettings.Language);
        Assert.Equal(AppTheme.Dark, restoredSettings.Theme);
        Assert.Equal("#123ABC", restoredSettings.AccentColor);
        Assert.Equal(LibraryViewMode.List, restoredSettings.DefaultView);
        Assert.Equal(CardSize.Large, restoredSettings.CardSize);

        var restoredLibrary = second.GetRequiredService<ChannelLibrary>();
        Assert.Contains(restoredLibrary, channel => channel.Id == channelId);
        Assert.Equal(
            "Persisted Channel",
            restoredLibrary.Single(channel => channel.Id == channelId).Name);

        var viewModel = second.GetRequiredService<MainWindowViewModel>();
        Assert.Equal(LibraryViewMode.List, viewModel.ViewMode);
    }

    [AvaloniaFact]
    public void Startup_never_writes_the_development_sample_library()
    {
        using var temp = new TempDirectory();

        using (var services = CompositionRoot.Build(new CompositionRootOptions
        {
            DataDirectory = temp.Path,
            UseDevelopmentSeedData = true,
        }))
        {
            services.GetRequiredService<ChannelLibraryPersistence>().FlushAsync().GetAwaiter().GetResult();
            services.GetRequiredService<ISettingsService>().FlushAsync().GetAwaiter().GetResult();
        }

        Assert.False(File.Exists(Path.Combine(temp.Path, "channels.json")));
        Assert.False(File.Exists(Path.Combine(temp.Path, "settings.json")));
    }

    [AvaloniaFact]
    public void A_corrupted_settings_file_starts_with_defaults_and_keeps_the_original()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "settings.json"), "{ definitely broken");

        using var services = CompositionRoot.Build(Options(temp));

        Assert.Equal(AppSettings.DefaultLanguage, services.GetRequiredService<ILocalizationService>().CurrentLanguage);
        Assert.Equal(AppTheme.System, services.GetRequiredService<IThemeService>().Current);
        Assert.Single(Directory.GetFiles(temp.Path, "*.invalid-json-*.bak"));
    }

    [AvaloniaFact]
    public void A_corrupted_channels_file_starts_empty_without_overwriting_the_original()
    {
        using var temp = new TempDirectory();
        var channelsPath = Path.Combine(temp.Path, "channels.json");
        File.WriteAllText(channelsPath, "not a channel library");

        using var services = CompositionRoot.Build(Options(temp));

        Assert.Empty(services.GetRequiredService<ChannelLibrary>());
        Assert.Single(Directory.GetFiles(temp.Path, "*.invalid-json-*.bak"));
        Assert.Equal("not a channel library", File.ReadAllText(channelsPath));
    }
}
