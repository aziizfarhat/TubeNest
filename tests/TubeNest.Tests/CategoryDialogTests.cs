using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

/// <summary>
/// Hosts the category dialogs in a headless Avalonia application so the XAML compiles, the
/// localization extension resolves, and the bindings reach their view models.
/// </summary>
public class CategoryDialogTests
{
    private static LocalizationService PrepareLocalization()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        return localization;
    }

    private static Category Custom(string id = "custom-photo", string name = "Photography") => new()
    {
        Id = id,
        BaseName = name,
        Icon = "tag",
        Color = "#112233",
        Translations = new Dictionary<string, string> { ["fr"] = "Photographie" },
    };

    [AvaloniaFact]
    public void The_editor_dialog_binds_the_name_box_to_the_view_model()
    {
        var localization = PrepareLocalization();
        var viewModel = new CategoryEditorViewModel(
            localization,
            existing: null,
            _ => CategoryValidationResult.Success);

        var dialog = new CategoryEditorDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Same(viewModel, dialog.DataContext);
        Assert.Equal("New category", dialog.Title);

        var nameBox = dialog.FindControl<TextBox>("CategoryNameBox");
        Assert.NotNull(nameBox);

        viewModel.BaseName = "Photography";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Photography", nameBox!.Text);

        nameBox.Text = "Cameras";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Cameras", viewModel.BaseName);

        dialog.Close();
    }

    [AvaloniaFact]
    public void The_editor_dialog_shows_a_localized_validation_error()
    {
        var localization = PrepareLocalization();
        var viewModel = new CategoryEditorViewModel(
            localization,
            existing: null,
            _ => CategoryValidationResult.Fail(CategoryValidationError.NameDuplicate));

        var dialog = new CategoryEditorDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        viewModel.SaveCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.HasError);
        Assert.Equal("Another category already uses this name.", viewModel.ErrorMessage);

        dialog.Close();
    }

    [AvaloniaFact]
    public void The_delete_dialog_lists_reassignment_targets_and_binds_the_selection()
    {
        var localization = PrepareLocalization();
        var catalog = TestData.CreateCatalog();
        var deleted = Custom();
        Assert.True(catalog.Add(deleted));

        var viewModel = new CategoryDeleteViewModel(
            localization,
            deleted,
            channelCount: 3,
            catalog.Categories,
            _ => CategoryValidationResult.Success);

        var dialog = new CategoryDeleteDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Same(viewModel, dialog.DataContext);
        Assert.Equal("Delete \"Photography\"?", dialog.Title);

        var targetBox = dialog.FindControl<ComboBox>("DeleteTargetBox");
        Assert.NotNull(targetBox);
        Assert.Same(viewModel.Targets, targetBox!.ItemsSource);
        Assert.Same(viewModel.SelectedTarget, targetBox.SelectedItem);

        var science = viewModel.Targets.Single(target =>
            target.CategoryId == BuiltInCategories.ScienceId);
        targetBox.SelectedItem = science;
        Dispatcher.UIThread.RunJobs();

        Assert.Same(science, viewModel.SelectedTarget);

        dialog.Close();
    }

    [AvaloniaFact]
    public void Closing_the_editor_dialog_detaches_the_close_listener()
    {
        var localization = PrepareLocalization();
        var viewModel = new CategoryEditorViewModel(
            localization,
            existing: null,
            _ => CategoryValidationResult.Success);

        var dialog = new CategoryEditorDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();
        dialog.Close();

        // After the window closed, a late request must not throw or close anything else.
        viewModel.CancelCommand.Execute(null);
    }
}
