using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Microsoft.Extensions.DependencyInjection;
using TubeNest.Infrastructure;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

/// <summary>
/// Boots the real shell in a headless Avalonia host. These tests prove that the
/// localization markup extension and theme resources work end to end, not just in theory.
/// </summary>
public class ShellTests
{
    [AvaloniaFact]
    public void Localized_text_updates_in_the_live_view_when_the_language_changes()
    {
        using var services = CompositionRoot.Build();
        var window = services.GetRequiredService<MainWindow>();
        window.Show();

        var title = window.FindControl<TextBlock>("WelcomeTitle");
        Assert.NotNull(title);
        Assert.Equal("Welcome to TubeNest", title!.Text);

        services.GetRequiredService<ILocalizationService>().SetLanguage("fr");

        Assert.Equal("Bienvenue dans TubeNest", title.Text);

        window.Close();
    }

    [AvaloniaFact]
    public void Language_selector_switches_the_whole_interface()
    {
        using var services = CompositionRoot.Build();
        var window = services.GetRequiredService<MainWindow>();
        window.Show();

        var viewModel = services.GetRequiredService<MainWindowViewModel>();
        var selector = window.FindControl<ComboBox>("LanguageSelector");
        Assert.NotNull(selector);

        viewModel.SelectedLanguage = viewModel.Languages.Single(option => option.Code == "fr");

        var title = window.FindControl<TextBlock>("WelcomeTitle");
        Assert.Equal("Bienvenue dans TubeNest", title!.Text);
        Assert.Equal("fr", services.GetRequiredService<ILocalizationService>().CurrentLanguage);

        window.Close();
    }

    [AvaloniaFact]
    public void Theme_selector_applies_the_variant_to_the_application()
    {
        using var services = CompositionRoot.Build();
        var viewModel = services.GetRequiredService<MainWindowViewModel>();

        viewModel.SelectedTheme = viewModel.Themes.Single(option => option.Theme == AppTheme.Dark);
        Assert.Same(ThemeVariant.Dark, Application.Current!.RequestedThemeVariant);

        viewModel.SelectedTheme = viewModel.Themes.Single(option => option.Theme == AppTheme.Light);
        Assert.Same(ThemeVariant.Light, Application.Current.RequestedThemeVariant);

        viewModel.SelectedTheme = viewModel.Themes.Single(option => option.Theme == AppTheme.System);
        Assert.Same(ThemeVariant.Default, Application.Current.RequestedThemeVariant);
    }

    [AvaloniaFact]
    public void Theme_brushes_resolve_for_both_variants()
    {
        using var services = CompositionRoot.Build();
        var application = Application.Current!;

        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            application.RequestedThemeVariant = variant;

            Assert.True(application.TryGetResource("SurfaceBrush", variant, out var surface));
            Assert.NotNull(surface);
            Assert.True(application.TryGetResource("TextPrimaryBrush", variant, out var text));
            Assert.NotNull(text);
        }

        application.RequestedThemeVariant = ThemeVariant.Default;
    }

    [AvaloniaFact]
    public void Window_opens_with_the_expected_minimum_size()
    {
        using var services = CompositionRoot.Build();
        var window = services.GetRequiredService<MainWindow>();

        Assert.True(window.MinWidth >= 800);
        Assert.True(window.MinHeight >= 560);
    }
}
