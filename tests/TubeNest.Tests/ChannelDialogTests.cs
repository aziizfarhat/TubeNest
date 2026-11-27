using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

/// <summary>
/// Hosts the channel dialogs in a headless Avalonia application so the XAML compiles, the
/// localization extension resolves, and the bindings reach their view models.
/// </summary>
public class ChannelDialogTests
{
    private static LocalizationService PrepareLocalization()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        return localization;
    }

    private static IReadOnlyList<ChannelCategoryOption> CategoryOptions(LocalizationService localization) =>
        new[]
        {
            new ChannelCategoryOption(null, localization.Get("Nav.Uncategorized")),
            new ChannelCategoryOption(BuiltInCategories.ScienceId, "Science"),
        };

    private static ChannelEditorViewModel NewEditor(
        LocalizationService localization,
        Func<ChannelDraft, Task<ChannelSaveResult>>? save = null) =>
        new(
            localization,
            BuiltInCategories.Create(),
            existing: null,
            save ?? (_ => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.Duplicate))));

    [AvaloniaFact]
    public void The_editor_dialog_binds_the_name_and_url_boxes_both_ways()
    {
        var localization = PrepareLocalization();
        var viewModel = NewEditor(localization);

        var dialog = new ChannelEditorDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Same(viewModel, dialog.DataContext);
        Assert.Equal("Add channel", dialog.Title);

        var nameBox = dialog.FindControl<TextBox>("ChannelNameBox");
        var urlBox = dialog.FindControl<TextBox>("ChannelUrlBox");
        Assert.NotNull(nameBox);
        Assert.NotNull(urlBox);

        viewModel.Name = "Deep Field";
        viewModel.Url = "https://www.youtube.com/@deepfield";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Deep Field", nameBox!.Text);
        Assert.Equal("https://www.youtube.com/@deepfield", urlBox!.Text);

        nameBox.Text = "Deep Field Studios";
        urlBox.Text = "youtube.com/@deepfieldstudios";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Deep Field Studios", viewModel.Name);
        Assert.Equal("youtube.com/@deepfieldstudios", viewModel.Url);

        dialog.Close();
    }

    [AvaloniaFact]
    public void The_editor_dialog_shows_a_localized_duplicate_error()
    {
        var localization = PrepareLocalization();
        var viewModel = NewEditor(localization);

        var dialog = new ChannelEditorDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        viewModel.SaveCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.HasError);
        Assert.Equal("This channel is already in your library.", viewModel.ErrorMessage);

        dialog.Close();
    }

    [AvaloniaFact]
    public void Cancelling_the_editor_dialog_closes_it()
    {
        var localization = PrepareLocalization();
        var viewModel = NewEditor(localization);

        var dialog = new ChannelEditorDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.True(dialog.IsVisible);

        viewModel.CancelCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(dialog.IsVisible);
    }

    [AvaloniaFact]
    public void The_delete_dialog_shows_the_channel_name_in_its_title()
    {
        var localization = PrepareLocalization();
        var channel = TestData.CreateChannel("Deep Field");
        var viewModel = new ChannelDeleteViewModel(
            localization,
            channel,
            () => Task.FromResult(ChannelSaveResult.Success(channel)));

        var dialog = new ChannelDeleteDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Same(viewModel, dialog.DataContext);
        Assert.Equal("Delete \"Deep Field\"?", dialog.Title);

        dialog.Close();
    }

    [AvaloniaFact]
    public void The_category_dialog_binds_the_options_and_the_selection()
    {
        var localization = PrepareLocalization();
        var viewModel = new ChannelCategoryViewModel(
            localization,
            CategoryOptions(localization),
            currentCategoryId: null,
            "Deep Field",
            _ => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.CategoryNotFound)));

        var dialog = new ChannelCategoryDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Same(viewModel, dialog.DataContext);
        Assert.Equal("Change category", dialog.Title);

        var box = dialog.FindControl<ComboBox>("ChannelCategoryBox");
        Assert.NotNull(box);
        Assert.Same(viewModel.Categories, box!.ItemsSource);
        Assert.Same(viewModel.SelectedCategory, box.SelectedItem);

        var science = viewModel.Categories.Single(option => option.Id == BuiltInCategories.ScienceId);
        box.SelectedItem = science;
        Dispatcher.UIThread.RunJobs();

        Assert.Same(science, viewModel.SelectedCategory);

        dialog.Close();
    }

    [AvaloniaFact]
    public void A_failed_category_change_is_displayed_by_the_dialog()
    {
        var localization = PrepareLocalization();
        var viewModel = new ChannelCategoryViewModel(
            localization,
            CategoryOptions(localization),
            currentCategoryId: null,
            "Deep Field",
            _ => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.CategoryNotFound)));

        var dialog = new ChannelCategoryDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        viewModel.SaveCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.HasError);
        Assert.Equal("This category no longer exists.", viewModel.ErrorMessage);

        dialog.Close();
    }

    [AvaloniaFact]
    public void Closing_the_editor_dialog_detaches_the_close_listener()
    {
        var localization = PrepareLocalization();
        var viewModel = NewEditor(localization);

        var dialog = new ChannelEditorDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();
        dialog.Close();

        // After the window closed, a late request must not throw or close anything else.
        viewModel.CancelCommand.Execute(null);
    }
}
