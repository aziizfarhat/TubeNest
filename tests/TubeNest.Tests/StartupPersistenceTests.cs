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
    public void A_region_qualified_saved_language_resolves_on_startup()
    {
        using var temp = new TempDirectory();
        var options = Options(temp);

        using (var first = CompositionRoot.Build(options))
        {
            first.GetRequiredService<ISettingsService>().Update(current => current with { Language = "es-MX" });
            first.GetRequiredService<ISettingsService>().FlushAsync().GetAwaiter().GetResult();
        }

        using var second = CompositionRoot.Build(options);

        Assert.Equal("es", second.GetRequiredService<ILocalizationService>().CurrentLanguage);
    }

    [AvaloniaFact]
    public void A_saved_cjk_language_resolves_with_its_font_chain_on_startup()
    {
        using var temp = new TempDirectory();
        var options = Options(temp);

        using (var first = CompositionRoot.Build(options))
        {
            first.GetRequiredService<ISettingsService>().Update(current => current with { Language = "ja-JP" });
            first.GetRequiredService<ISettingsService>().FlushAsync().GetAwaiter().GetResult();
        }

        using var second = CompositionRoot.Build(options);
        var localization = second.GetRequiredService<ILocalizationService>();

        Assert.Equal("ja", localization.CurrentLanguage);
        Assert.Contains("Yu Gothic UI", LanguageRegistry.FontFallbackChainFor(localization.CurrentLanguage));
    }

    [AvaloniaFact]
    public void A_saved_traditional_chinese_language_keeps_the_english_fallback_on_startup()
    {
        using var temp = new TempDirectory();
        var options = Options(temp);

        using (var first = CompositionRoot.Build(options))
        {
            first.GetRequiredService<ISettingsService>().Update(current => current with { Language = "zh-Hant" });
            first.GetRequiredService<ISettingsService>().FlushAsync().GetAwaiter().GetResult();
        }

        using var second = CompositionRoot.Build(options);

        Assert.Equal("en", second.GetRequiredService<ILocalizationService>().CurrentLanguage);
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

    [AvaloniaFact]
    public void Custom_categories_and_their_order_survive_a_restart()
    {
        using var temp = new TempDirectory();
        var options = Options(temp);
        var channelId = Guid.NewGuid();
        string categoryId;

        using (var first = CompositionRoot.Build(options))
        {
            var manager = first.GetRequiredService<CategoryManager>();

            var created = manager.Create(new CategoryDraft
            {
                BaseName = "Photography",
                Icon = "tag",
                Color = "#112233",
                Translations = new Dictionary<string, string> { ["fr"] = "Photographie" },
            });
            Assert.True(created.IsValid);

            categoryId = manager.Categories[^1].Id;
            Assert.True(manager.Move(categoryId, 0).IsValid);

            first.GetRequiredService<ChannelLibrary>().Add(new Channel
            {
                Id = channelId,
                Name = "Photo Channel",
                Url = "https://www.youtube.com/@photo",
                CategoryId = categoryId,
            });

            manager.FlushAsync().GetAwaiter().GetResult();
        }

        Assert.True(File.Exists(Path.Combine(temp.Path, "categories.json")));

        using var second = CompositionRoot.Build(options);
        var catalog = second.GetRequiredService<CategoryCatalog>();

        Assert.Equal(categoryId, catalog.Categories[0].Id);
        Assert.Equal("Photography", catalog.Categories[0].GetDisplayName("en"));
        Assert.Equal("Photographie", catalog.Categories[0].GetDisplayName("fr"));
        Assert.Equal("#112233", catalog.Categories[0].Color);

        var restored = second.GetRequiredService<ChannelLibrary>().Single(channel => channel.Id == channelId);
        Assert.Equal(categoryId, restored.CategoryId);
    }

    [AvaloniaFact]
    public void Startup_does_not_create_a_categories_file_by_itself()
    {
        using var temp = new TempDirectory();

        using (var services = CompositionRoot.Build(Options(temp)))
        {
            services.GetRequiredService<CategoryManager>().FlushAsync().GetAwaiter().GetResult();
        }

        Assert.False(File.Exists(Path.Combine(temp.Path, "categories.json")));
    }

    [AvaloniaFact]
    public void A_corrupted_categories_file_falls_back_to_the_built_ins_and_keeps_the_original()
    {
        using var temp = new TempDirectory();
        var categoriesPath = Path.Combine(temp.Path, "categories.json");
        File.WriteAllText(categoriesPath, "{ not categories");

        using var services = CompositionRoot.Build(Options(temp));

        var catalog = services.GetRequiredService<CategoryCatalog>();
        Assert.Equal(BuiltInCategories.Create().Count, catalog.Categories.Count);
        Assert.All(catalog.Categories, category => Assert.True(category.IsBuiltIn));
        Assert.Single(Directory.GetFiles(temp.Path, "*.invalid-json-*.bak"));
        Assert.Equal("{ not categories", File.ReadAllText(categoriesPath));
    }

    [AvaloniaFact]
    public void An_inconsistent_categories_file_is_backed_up_and_repaired()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(
            Path.Combine(temp.Path, "categories.json"),
            """
            {
              "schemaVersion": 1,
              "categoryOrder": ["custom-photo"],
              "customCategories": [
                { "id": "custom-photo", "baseName": "Photography", "icon": "tag", "color": "#112233" }
              ]
            }
            """);

        using var services = CompositionRoot.Build(Options(temp));

        var catalog = services.GetRequiredService<CategoryCatalog>();
        // No built-in was present in the stored order, so the built-ins are restored as a block
        // ahead of the custom entry; the custom category itself is kept, never dropped.
        Assert.Equal(BuiltInCategories.GamingId, catalog.Categories[0].Id);
        Assert.Equal("custom-photo", catalog.Categories[^1].Id);
        Assert.Equal(BuiltInCategories.Create().Count + 1, catalog.Categories.Count);
        Assert.Single(Directory.GetFiles(temp.Path, "*.inconsistent-*.bak"));
    }

    [AvaloniaFact]
    public void A_missing_data_folder_starts_with_defaults_without_creating_files()
    {
        using var temp = new TempDirectory();
        var missing = Path.Combine(temp.Path, "not-created-yet");

        using var services = CompositionRoot.Build(new CompositionRootOptions
        {
            DataDirectory = missing,
            UseDevelopmentSeedData = false,
        });

        Assert.Empty(services.GetRequiredService<ChannelLibrary>());
        Assert.Equal(AppSettings.DefaultLanguage, services.GetRequiredService<ISettingsService>().Current.Language);

        services.GetRequiredService<ISettingsService>().FlushAsync().GetAwaiter().GetResult();
        Assert.False(File.Exists(Path.Combine(missing, "settings.json")));
        Assert.False(File.Exists(Path.Combine(missing, "channels.json")));
    }

    [AvaloniaFact]
    public void An_empty_data_folder_starts_with_defaults()
    {
        using var temp = new TempDirectory();

        using var services = CompositionRoot.Build(Options(temp));

        Assert.Empty(services.GetRequiredService<ChannelLibrary>());
        Assert.Equal(BuiltInCategories.Create().Count, services.GetRequiredService<CategoryCatalog>().Categories.Count);
        Assert.False(File.Exists(Path.Combine(temp.Path, "channels.json")));
    }

    [AvaloniaFact]
    public void A_data_folder_that_cannot_be_written_still_starts_read_only()
    {
        using var temp = new TempDirectory();
        var pathThatIsAFile = Path.Combine(temp.Path, "occupied");
        File.WriteAllText(pathThatIsAFile, "not a folder");

        using var services = CompositionRoot.Build(new CompositionRootOptions
        {
            DataDirectory = pathThatIsAFile,
            UseDevelopmentSeedData = false,
        });

        Assert.Empty(services.GetRequiredService<ChannelLibrary>());
        Assert.Equal(AppSettings.DefaultLanguage, services.GetRequiredService<ISettingsService>().Current.Language);
    }

    [AvaloniaFact]
    public void Channels_pointing_at_a_missing_category_become_uncategorized_with_a_backup()
    {
        using var temp = new TempDirectory();
        var channelId = Guid.NewGuid();

        // A complete, consistent category file. Only the channel reference is stale, which is
        // what the startup consistency pass repairs.
        new CategoryStore(temp.Combine("categories.json"))
            .SaveAsync(CategoryDocument.From(BuiltInCategories.Create()))
            .GetAwaiter()
            .GetResult();

        File.WriteAllText(
            Path.Combine(temp.Path, "channels.json"),
            $$"""
            {
              "schemaVersion": 1,
              "channels": [
                {
                  "id": "{{channelId}}",
                  "name": "Orphan",
                  "url": "https://www.youtube.com/@orphan",
                  "categoryId": "custom-gone"
                }
              ]
            }
            """);

        using var services = CompositionRoot.Build(Options(temp));

        var channel = services.GetRequiredService<ChannelLibrary>().Single(item => item.Id == channelId);
        Assert.Null(channel.CategoryId);
        Assert.Single(Directory.GetFiles(temp.Path, "*.inconsistent-references-*.bak"));
    }
}
