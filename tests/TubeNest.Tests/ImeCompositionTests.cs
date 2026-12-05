using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

/// <summary>
/// IME behaviour around text fields. Avalonia keeps the composition (preedit) string inside the
/// TextBox's TextPresenter and only commits it to <see cref="TextBox.Text"/> when the input
/// method confirms. These tests push text through the presenter's PreeditText property and
/// prove that search, category filtering, the editor fields and the API key field never observe
/// or clear that in-progress text. The final commit still reaches the view model unchanged.
/// A native IME on Windows/macOS remains part of the manual owner check.
/// </summary>
public class ImeCompositionTests
{
    private static SettingsViewModel CreateSettings(LocalizationService localization) =>
        new(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            TestData.CreateAccent(),
            new RecordingSettingsService(),
            new InMemorySecretsStore(),
            new FakeYouTubeService());

    [AvaloniaFact]
    public void Channel_search_ignores_composition_until_the_ime_commits()
    {
        var localization = TestData.CreateLocalization();
        localization.SetLanguage("ja");
        LocalizationHost.Initialize(localization);

        var viewModel = TestData.CreateViewModel(
            TestData.CreateLibrary(
                TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId),
                TestData.CreateChannel("Beta", BuiltInCategories.GamingId)),
            localization: localization);
        var window = new MainWindow(viewModel, CreateSettings(localization));

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var search = window.FindControl<ClearableSearchBox>("ChannelSearchBox");
            Assert.NotNull(search);
            var input = search!.Input;
            var baseline = viewModel.VisibleChannels.Count;

            SetPreedit(input, "にほん");
            Assert.Equal(string.Empty, viewModel.SearchText);
            Assert.Equal(baseline, viewModel.VisibleChannels.Count);
            Assert.Equal(string.Empty, input.Text);

            // Committing the same characters must deliver them intact, exactly once.
            input.Text = "日本";
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("日本", viewModel.SearchText);
            Assert.Equal("日本", input.Text);
        }
        finally
        {
            window.Close();
            viewModel.Dispose();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Category_search_ignores_composition_and_keeps_the_committed_text()
    {
        var localization = TestData.CreateLocalization();
        localization.SetLanguage("zh-CN");
        LocalizationHost.Initialize(localization);

        var viewModel = TestData.CreateViewModel(
            TestData.CreateLibrary(TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId)),
            localization: localization);
        var window = new MainWindow(viewModel, CreateSettings(localization));

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var search = window.FindControl<ClearableSearchBox>("CategorySearchBox");
            Assert.NotNull(search);
            var input = search!.Input;
            var baseline = viewModel.VisibleCategories.Count;

            SetPreedit(input, "kexue");
            Assert.Equal(string.Empty, viewModel.CategorySearchText);
            Assert.Equal(baseline, viewModel.VisibleCategories.Count);
            Assert.False(viewModel.HasCategorySearchText);

            input.Text = "科学";
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("科学", viewModel.CategorySearchText);
            Assert.Equal("科学", input.Text);
            Assert.True(viewModel.HasCategorySearchText);
        }
        finally
        {
            window.Close();
            viewModel.Dispose();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Channel_editor_name_field_does_not_commit_during_composition()
    {
        var localization = TestData.CreateLocalization();
        localization.SetLanguage("ja");
        LocalizationHost.Initialize(localization);

        var viewModel = new ChannelEditorViewModel(
            localization,
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))));
        var dialog = new ChannelEditorDialog(viewModel);

        try
        {
            dialog.Show();
            Dispatcher.UIThread.RunJobs();

            var name = dialog.FindControl<TextBox>("ChannelNameBox");
            Assert.NotNull(name);

            SetPreedit(name!, "にほん");
            Assert.Equal(string.Empty, viewModel.Name);
            Assert.Equal(string.Empty, name!.Text);

            name.Text = "日本";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("日本", viewModel.Name);
        }
        finally
        {
            dialog.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Api_key_field_does_not_store_or_clear_composition_text()
    {
        var localization = TestData.CreateLocalization();
        localization.SetLanguage("ko");
        LocalizationHost.Initialize(localization);

        var viewModel = CreateSettings(localization);
        var dialog = new SettingsDialog(viewModel);

        try
        {
            dialog.Show();
            Dispatcher.UIThread.RunJobs();

            var key = dialog.FindControl<TextBox>("YouTubeApiKeyBox");
            Assert.NotNull(key);

            SetPreedit(key!, "AIza");
            Assert.Equal(string.Empty, viewModel.ApiKey);
            Assert.Equal(string.Empty, key!.Text);

            key.Text = "AIzaSyExample";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("AIzaSyExample", viewModel.ApiKey);
        }
        finally
        {
            dialog.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Category_picker_does_not_filter_or_select_during_composition()
    {
        var localization = TestData.CreateLocalization();
        localization.SetLanguage("zh-CN");
        LocalizationHost.Initialize(localization);

        var viewModel = new ChannelEditorViewModel(
            localization,
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))));
        var dialog = new ChannelEditorDialog(viewModel);

        try
        {
            dialog.Show();
            Dispatcher.UIThread.RunJobs();

            var picker = dialog.FindControl<CategoryPicker>("ChannelCategoryPicker");
            Assert.NotNull(picker);
            picker!.Open();
            Dispatcher.UIThread.RunJobs();

            var search = picker.FindControl<ClearableSearchBox>("CategorySearchBox");
            Assert.NotNull(search);

            var baseline = picker.FilteredOptions.Count;
            var selected = picker.SelectedOption;

            SetPreedit(search!.Input, "kexue");
            Assert.Equal(string.Empty, picker.FilterText);
            Assert.Equal(baseline, picker.FilteredOptions.Count);
            Assert.Same(selected, picker.SelectedOption);

            search.Input.Text = "科学";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("科学", picker.FilterText);
            Assert.True(picker.FilteredOptions.Count <= baseline);
            Assert.Same(selected, picker.SelectedOption);
        }
        finally
        {
            dialog.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void SetPreedit(TextBox textBox, string composition)
    {
        textBox.Focus();
        Dispatcher.UIThread.RunJobs();

        var presenter = textBox.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault();
        Assert.NotNull(presenter);

        // PreeditText is the composition string the input method draws above the caret. Its
        // public AvaloniaProperty can be set in the headless host without a native IME.
        presenter!.SetValue(TextPresenter.PreeditTextProperty, composition);
        Dispatcher.UIThread.RunJobs();
    }
}
