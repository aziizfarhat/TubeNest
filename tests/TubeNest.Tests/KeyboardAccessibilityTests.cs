using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Persistence;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

/// <summary>
/// Keyboard-only access to the shell: global shortcuts, card/row navigation and the dialog
/// focus contract. Every assertion drives real headless key events.
/// </summary>
public class KeyboardAccessibilityTests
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
            Window = new MainWindow(ViewModel, Settings);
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

    private static Border Card(Window window, int index = 0) =>
        window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelCard"))
            .ElementAt(index);

    private static Border Row(Window window, int index = 0) =>
        window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelRow"))
            .ElementAt(index);

    private static void Press(Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None) =>
        window.KeyPress(key, modifiers, PhysicalKey.None, null);

    [AvaloniaFact]
    public void Ctrl_F_focuses_the_search_box_from_anywhere()
    {
        using var shell = new ShellHost(TestData.CreateChannel("Alpha"));
        var card = Card(shell.Window);
        Assert.True(card.Focus());

        Press(shell.Window, Key.F, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();

        Assert.True(shell.Window.FindControl<ClearableSearchBox>("ChannelSearchBox")!.Input.IsFocused);
    }

    [AvaloniaFact]
    public void Escape_clears_the_search_without_touching_navigation()
    {
        using var shell = new ShellHost(TestData.CreateChannel("Alpha"));
        var search = shell.Window.FindControl<ClearableSearchBox>("ChannelSearchBox")!.Input;
        search.Focus();
        shell.ViewModel.SearchText = "alpha";
        Dispatcher.UIThread.RunJobs();
        Assert.True(shell.ViewModel.HasSearchText);

        Press(shell.Window, Key.Escape);
        Dispatcher.UIThread.RunJobs();

        Assert.False(shell.ViewModel.HasSearchText);
        Assert.Single(shell.ViewModel.VisibleChannels);
    }

    [AvaloniaFact]
    public void Escape_clears_the_focused_sidebar_category_filter()
    {
        using var shell = new ShellHost(TestData.CreateChannel("Alpha"));
        var filter = shell.Window.FindControl<ClearableSearchBox>("CategorySearchBox");
        Assert.NotNull(filter);

        filter!.Input.Focus();
        shell.ViewModel.CategorySearchText = "no-such-category";
        Dispatcher.UIThread.RunJobs();
        Assert.True(shell.ViewModel.HasCategorySearchText);

        Press(shell.Window, Key.Escape);
        Dispatcher.UIThread.RunJobs();

        Assert.False(shell.ViewModel.HasCategorySearchText);
        Assert.True(filter.Input.IsFocused);
    }

    [AvaloniaFact]
    public void Ctrl_N_requests_a_new_channel()
    {
        using var shell = new ShellHost(TestData.CreateChannel("Alpha"));
        var requested = 0;
        shell.ViewModel.AddChannelRequested += (_, _) => requested++;

        Press(shell.Window, Key.N, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, requested);
    }

    [AvaloniaFact]
    public void Enter_opens_and_Space_selects_the_focused_card()
    {
        using var shell = new ShellHost(
            TestData.CreateChannel("Alpha"),
            TestData.CreateChannel("Beta"));
        var opened = 0;
        shell.ViewModel.OpenChannelRequested += (_, _) => opened++;

        var card = Card(shell.Window, 1);
        Assert.True(card.Focus());

        Press(shell.Window, Key.Space);
        Dispatcher.UIThread.RunJobs();
        Assert.Same(shell.ViewModel.VisibleChannels[1], shell.ViewModel.SelectedChannel);

        Press(shell.Window, Key.Enter);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, opened);
    }

    [AvaloniaFact]
    public void Multi_selection_shortcuts_toggle_extend_select_all_and_clear()
    {
        using var shell = new ShellHost(
            TestData.CreateChannel("Alpha"),
            TestData.CreateChannel("Beta"),
            TestData.CreateChannel("Gamma"));
        var window = shell.Window;

        var first = Card(window, 0);
        Assert.True(first.Focus());

        Press(window, Key.Space);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, shell.ViewModel.SelectedCount);
        Assert.True(shell.ViewModel.IsSelected(shell.ViewModel.VisibleChannels[0].Channel.Id));

        // Shift+Right moves focus to the next card and extends the range from the anchor.
        Press(window, Key.Right, RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, shell.ViewModel.SelectedCount);
        Assert.True(shell.ViewModel.IsSelected(shell.ViewModel.VisibleChannels[1].Channel.Id));

        // Ctrl+Space toggles the focused card out again.
        Press(window, Key.Space, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, shell.ViewModel.SelectedCount);
        Assert.False(shell.ViewModel.IsSelected(shell.ViewModel.VisibleChannels[1].Channel.Id));

        Press(window, Key.A, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(3, shell.ViewModel.SelectedCount);

        Press(window, Key.Escape);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, shell.ViewModel.SelectedCount);
        Assert.False(shell.ViewModel.HasSelection);
    }

    [AvaloniaFact]
    public void Delete_uses_the_existing_delete_confirmation_and_Shift_F10_opens_the_menu()
    {
        using var shell = new ShellHost(TestData.CreateChannel("Alpha"));
        var deleted = 0;
        shell.ViewModel.DeleteChannelRequested += (_, _) => deleted++;

        var card = Card(shell.Window);
        Assert.True(card.Focus());

        Press(shell.Window, Key.F10, RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();
        Assert.True(Assert.IsAssignableFrom<FlyoutBase>(card.ContextFlyout).IsOpen);

        Assert.IsAssignableFrom<FlyoutBase>(card.ContextFlyout).Hide();
        Dispatcher.UIThread.RunJobs();

        Press(shell.Window, Key.Delete);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, deleted);
    }

    [AvaloniaFact]
    public void Arrow_keys_move_between_cards_in_the_grid_and_rows_in_the_list()
    {
        using var shell = new ShellHost(
            TestData.CreateChannel("Alpha"),
            TestData.CreateChannel("Beta"));
        var window = shell.Window;

        var first = Card(window, 0);
        var second = Card(window, 1);
        Assert.True(first.Focus());
        Press(window, Key.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.True(second.IsFocused);

        Press(window, Key.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.True(first.IsFocused);

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var firstRow = Row(window, 0);
        var secondRow = Row(window, 1);
        Assert.True(firstRow.Focus());
        Press(window, Key.Down);
        Dispatcher.UIThread.RunJobs();
        Assert.True(secondRow.IsFocused);

        Press(window, Key.Up);
        Dispatcher.UIThread.RunJobs();
        Assert.True(firstRow.IsFocused);
    }

    [AvaloniaFact]
    public void A_focused_card_shows_a_thicker_accent_focus_ring()
    {
        using var shell = new ShellHost(TestData.CreateChannel("Alpha"));
        var card = Card(shell.Window);

        Assert.True(card.Focus());
        Dispatcher.UIThread.RunJobs();

        Assert.True(card.BorderThickness.Left >= 2);
        Assert.True(Application.Current!.TryGetResource("AccentBrush", card.ActualThemeVariant, out var accent));
        Assert.Equal(
            Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(accent).Color,
            Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(card.BorderBrush).Color);
    }

    [AvaloniaFact]
    public void Dialogs_focus_their_first_field_and_destructive_dialogs_focus_cancel()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);

        var editor = new ChannelEditorDialog(new ChannelEditorViewModel(
            localization,
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha")))));
        editor.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.True(editor.FindControl<TextBox>("ChannelNameBox")!.IsFocused);
        editor.Close();

        var delete = new ChannelDeleteDialog(new ChannelDeleteViewModel(
            localization,
            TestData.CreateChannel("Alpha"),
            () => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha")))));
        delete.Show();
        Dispatcher.UIThread.RunJobs();
        var focused = delete.FocusManager?.GetFocusedElement() as Button;
        Assert.NotNull(focused);
        Assert.True(focused!.IsCancel);
        Assert.True(focused.IsDefault);
        delete.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public async Task Closing_a_dialog_restores_focus_to_its_invoker()
    {
        using var temp = new TempDirectory();
        using var services = CompositionRoot.Build(new CompositionRootOptions
        {
            DataDirectory = temp.Path,
            UseDevelopmentSeedData = false,
        });
        var window = services.GetRequiredService<MainWindow>();
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var invoker = window.FindControl<Button>("AddChannelButton")!;
        Assert.True(invoker.Focus());

        var dialog = new AboutWindow(new AboutViewModel(services.GetRequiredService<PersistencePaths>()));
        var showing = window.ShowDialogWithFocusRestoreAsync(dialog);
        Dispatcher.UIThread.RunJobs();

        dialog.Close();
        await showing;
        Dispatcher.UIThread.RunJobs();

        Assert.True(invoker.IsFocused);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Move_commands_reorder_only_in_the_personalized_order()
    {
        using var temp = new TempDirectory();
        using var services = CompositionRoot.Build(new CompositionRootOptions
        {
            DataDirectory = temp.Path,
            UseDevelopmentSeedData = false,
        });
        var window = services.GetRequiredService<MainWindow>();
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var viewModel = services.GetRequiredService<MainWindowViewModel>();
        var manager = services.GetRequiredService<ChannelManager>();
        var alpha = await manager.CreateAsync(
            new ChannelDraft { Name = "Alpha", Url = "https://www.youtube.com/@alpha" },
            TestContext.Current.CancellationToken);
        var beta = await manager.CreateAsync(
            new ChannelDraft { Name = "Beta", Url = "https://www.youtube.com/@beta" },
            TestContext.Current.CancellationToken);
        Assert.True(alpha.IsSuccess && beta.IsSuccess);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(
            new[] { "Alpha", "Beta" },
            viewModel.VisibleChannels.Select(channel => channel.DisplayName));
        Assert.True(viewModel.VisibleChannels[0].CanMoveDown);
        Assert.False(viewModel.VisibleChannels[0].CanMoveUp);
        Assert.True(viewModel.VisibleChannels[1].CanMoveUp);
        Assert.False(viewModel.VisibleChannels[1].CanMoveDown);

        viewModel.VisibleChannels[0].MoveDownCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(
            new[] { "Beta", "Alpha" },
            viewModel.VisibleChannels.Select(channel => channel.DisplayName));

        viewModel.SortByNameAscendingCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.All(viewModel.VisibleChannels, channel => Assert.False(channel.CanMoveUp));
        Assert.All(viewModel.VisibleChannels, channel => Assert.False(channel.CanMoveDown));

        window.Close();
    }
}
