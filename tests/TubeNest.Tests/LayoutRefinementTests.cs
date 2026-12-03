using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TubeNest.Models;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

/// <summary>
/// Layout guarantees that protect the UI at the minimum window size, with very long names and
/// in both shipped languages. The tests are headless, so they prove measure/arrange behaviour,
/// not how a specific DPI scaling factor renders on screen.
/// </summary>
public class LayoutRefinementTests
{
    private sealed class ShellHost : IDisposable
    {
        public ShellHost(params Channel[] channels)
        {
            Localization = TestData.CreateLocalization();
            LocalizationHost.Initialize(Localization);
            ViewModel = TestData.CreateViewModel(
                TestData.CreateLibrary(channels),
                localization: Localization);
            Settings = new SettingsViewModel(
                Localization,
                new ThemeService(new RecordingThemeApplier()),
                TestData.CreateAccent(),
                new RecordingSettingsService(),
                new InMemorySecretsStore(),
                new FakeYouTubeService());
            Window = new MainWindow(ViewModel, Settings)
            {
                Width = 900,
                Height = 640,
            };
            Window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public MainWindow Window { get; }

        public MainWindowViewModel ViewModel { get; }

        public SettingsViewModel Settings { get; }

        public LocalizationService Localization { get; }

        public void Dispose()
        {
            Window.Close();
            ViewModel.Dispose();
        }
    }

    private static Border Card(Window window) =>
        window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelCard"));

    [AvaloniaFact]
    public void The_minimum_window_size_keeps_the_search_and_primary_actions_usable_in_both_languages()
    {
        using var shell = new ShellHost(TestData.CreateChannel("Alpha"));

        AssertMinimumSize(shell.Window);

        shell.Localization.SetLanguage("fr");
        Dispatcher.UIThread.RunJobs();

        AssertMinimumSize(shell.Window);
    }

    private static void AssertMinimumSize(Window window)
    {
        var search = window.FindControl<ClearableSearchBox>("ChannelSearchBox");
        var addChannel = window.FindControl<Button>("AddChannelButton");
        var addCategory = window.FindControl<Button>("AddCategoryButton");
        var settings = window.FindControl<Button>("SettingsButton");

        Assert.NotNull(search);
        Assert.NotNull(addChannel);
        Assert.NotNull(addCategory);
        Assert.NotNull(settings);

        Assert.True(search!.IsEffectivelyVisible);
        Assert.True(search.Bounds.Width >= 120, $"Search box is {search.Bounds.Width:0} px wide.");
        Assert.True(search.Bounds.Height >= 28, $"Search box is {search.Bounds.Height:0} px tall.");

        foreach (var control in new Control[] { addChannel!, addCategory!, settings! })
        {
            Assert.True(control.IsEffectivelyVisible, $"{control.Name} is hidden at the minimum size.");
            Assert.True(control.Bounds.Width >= 24, $"{control.Name} is {control.Bounds.Width:0} px wide.");
            Assert.True(control.Bounds.Height >= 24, $"{control.Name} is {control.Bounds.Height:0} px tall.");
        }

        var favorite = window.GetVisualDescendants()
            .OfType<Button>()
            .First(button => button.Classes.Contains("favoriteStar"));
        Assert.True(favorite.Bounds.Width >= 24 && favorite.Bounds.Height >= 24,
            $"Favorite button is {favorite.Bounds.Width:0}x{favorite.Bounds.Height:0}.");
    }

    [AvaloniaFact]
    public void Very_long_channel_names_are_trimmed_inside_the_fixed_card_width()
    {
        var longName = new string('W', 300);
        using var shell = new ShellHost(TestData.CreateChannel(longName));

        var card = Card(shell.Window);
        Assert.Equal(234d, card.Bounds.Width, precision: 0);

        var name = card.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(text => text.Text == longName);
        Assert.Equal(TextTrimming.CharacterEllipsis, name.TextTrimming);
        Assert.Equal(2, name.MaxLines);

        var rowName = card.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(text => text.Text == longName);
        Assert.Equal(2, rowName.MaxLines);

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var row = shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelRow"));
        var rowText = row.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(text => text.Text == longName);
        Assert.Equal(TextTrimming.CharacterEllipsis, rowText.TextTrimming);
    }
}
