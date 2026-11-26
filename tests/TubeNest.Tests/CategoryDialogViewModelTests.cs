using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

public class CategoryDialogViewModelTests
{
    private static Category Custom(
        string id = "custom-photo",
        string name = "Photography") => new()
    {
        Id = id,
        BaseName = name,
        Icon = "tag",
        Color = "#112233",
        Translations = new Dictionary<string, string> { ["fr"] = "Photographie" },
    };

    [Fact]
    public void A_new_editor_starts_empty_with_a_default_icon_and_palette_color()
    {
        var viewModel = new CategoryEditorViewModel(
            TestData.CreateLocalization(),
            existing: null,
            _ => CategoryValidationResult.Success);

        Assert.False(viewModel.IsEditing);
        Assert.Equal("New category", viewModel.Title);
        Assert.Equal(string.Empty, viewModel.BaseName);
        Assert.NotNull(viewModel.SelectedIcon);
        Assert.Equal(CategoryIcons.DefaultKey, viewModel.SelectedIcon!.Key);
        Assert.NotNull(viewModel.SelectedColor);
        Assert.Equal(CategoryColors.Palette[0], viewModel.SelectedColor!.Value);
        Assert.Contains(viewModel.Translations, item => item.Code == "en");
        Assert.Contains(viewModel.Translations, item => item.Code == "fr");
    }

    [Fact]
    public void An_existing_editor_loads_the_stored_values()
    {
        var category = Custom();
        category.Color = "#ABCDEF";

        var viewModel = new CategoryEditorViewModel(
            TestData.CreateLocalization(),
            category,
            _ => CategoryValidationResult.Success);

        Assert.True(viewModel.IsEditing);
        Assert.Equal("Edit category", viewModel.Title);
        Assert.Equal("Photography", viewModel.BaseName);
        Assert.Equal("tag", viewModel.SelectedIcon!.Key);
        Assert.Null(viewModel.SelectedColor);
        Assert.Equal("#ABCDEF", viewModel.CustomColor);
        Assert.Equal("Photographie", viewModel.Translations.Single(item => item.Code == "fr").Value);
        Assert.NotNull(viewModel.ColorPreviewBrush);
    }

    [Fact]
    public void Saving_passes_the_edited_values_to_the_manager_and_closes()
    {
        CategoryDraft? captured = null;
        var viewModel = new CategoryEditorViewModel(
            TestData.CreateLocalization(),
            existing: null,
            draft =>
            {
                captured = draft;
                return CategoryValidationResult.Success;
            })
        {
            BaseName = "Photography",
            CustomColor = "#AABBCC",
        };

        viewModel.Translations.Single(item => item.Code == "fr").Value = "Photographie";

        bool? closedWith = null;
        viewModel.CloseRequested += (_, saved) => closedWith = saved;

        viewModel.SaveCommand.Execute(null);

        Assert.NotNull(captured);
        Assert.Equal("Photography", captured!.BaseName);
        Assert.Equal("#AABBCC", captured.Color);
        Assert.Equal("Photographie", captured.Translations["fr"]);
        Assert.False(captured.Translations.ContainsKey("en"));
        Assert.True(closedWith);
    }

    [Fact]
    public void A_rejected_save_keeps_the_dialog_open_with_a_localized_error()
    {
        var viewModel = new CategoryEditorViewModel(
            TestData.CreateLocalization(),
            existing: null,
            _ => CategoryValidationResult.Fail(CategoryValidationError.NameRequired));

        var closed = false;
        viewModel.CloseRequested += (_, _) => closed = true;

        viewModel.SaveCommand.Execute(null);

        Assert.False(closed);
        Assert.True(viewModel.HasError);
        Assert.Equal("Enter a category name.", viewModel.ErrorMessage);
    }

    [Fact]
    public void Choosing_a_palette_color_clears_a_typed_custom_color()
    {
        var viewModel = new CategoryEditorViewModel(
            TestData.CreateLocalization(),
            existing: null,
            _ => CategoryValidationResult.Success);

        viewModel.CustomColor = "#123456";
        viewModel.SelectedColor = viewModel.Colors[2];

        Assert.Equal(string.Empty, viewModel.CustomColor);
        Assert.Same(viewModel.Colors[2].Brush, viewModel.ColorPreviewBrush);
    }

    [Fact]
    public void Cancel_closes_without_saving()
    {
        var saved = false;
        var viewModel = new CategoryEditorViewModel(
            TestData.CreateLocalization(),
            existing: null,
            _ =>
            {
                saved = true;
                return CategoryValidationResult.Success;
            });

        bool? closedWith = null;
        viewModel.CloseRequested += (_, result) => closedWith = result;

        viewModel.CancelCommand.Execute(null);

        Assert.False(saved);
        Assert.False(closedWith);
    }

    [Fact]
    public void The_delete_dialog_offers_uncategorized_and_every_other_category()
    {
        var catalog = TestData.CreateCatalog();
        var deleted = Custom();
        var other = Custom("custom-other", "Other");
        Assert.True(catalog.Add(deleted));
        Assert.True(catalog.Add(other));

        var viewModel = new CategoryDeleteViewModel(
            TestData.CreateLocalization(),
            deleted,
            channelCount: 2,
            catalog.Categories,
            _ => CategoryValidationResult.Success);

        Assert.True(viewModel.HasChannels);
        Assert.Null(viewModel.Targets[0].CategoryId);
        Assert.Contains(viewModel.Targets, target => target.CategoryId == other.Id);
        Assert.DoesNotContain(viewModel.Targets, target => target.CategoryId == deleted.Id);
        Assert.Equal("Delete \"Photography\"?", viewModel.Title);
        Assert.Equal("2 channels are in this category and will be moved.", viewModel.Summary);
    }

    [Fact]
    public void An_empty_category_uses_the_no_channels_message()
    {
        var category = Custom();
        var viewModel = new CategoryDeleteViewModel(
            TestData.CreateLocalization(),
            category,
            channelCount: 0,
            new[] { category },
            _ => CategoryValidationResult.Success);

        Assert.False(viewModel.HasChannels);
        Assert.Equal("This category has no channels.", viewModel.Summary);
    }

    [Fact]
    public void Deleting_uses_the_selected_target_and_closes()
    {
        var category = Custom();
        var catalog = TestData.CreateCatalog();
        Assert.True(catalog.Add(category));

        string? target = "not-called";
        var viewModel = new CategoryDeleteViewModel(
            TestData.CreateLocalization(),
            category,
            channelCount: 1,
            catalog.Categories,
            id =>
            {
                target = id;
                return CategoryValidationResult.Success;
            });

        viewModel.SelectedTarget = viewModel.Targets.Single(item =>
            item.CategoryId == BuiltInCategories.ScienceId);

        bool? closedWith = null;
        viewModel.CloseRequested += (_, deleted) => closedWith = deleted;

        viewModel.DeleteCommand.Execute(null);

        Assert.Equal(BuiltInCategories.ScienceId, target);
        Assert.True(closedWith);
    }

    [Fact]
    public void A_rejected_delete_keeps_the_dialog_open_with_an_error()
    {
        var category = Custom();
        var viewModel = new CategoryDeleteViewModel(
            TestData.CreateLocalization(),
            category,
            channelCount: 1,
            new[] { category },
            _ => CategoryValidationResult.Fail(CategoryValidationError.InvalidReassignment));

        var closed = false;
        viewModel.CloseRequested += (_, _) => closed = true;

        viewModel.DeleteCommand.Execute(null);

        Assert.False(closed);
        Assert.True(viewModel.HasError);
        Assert.Equal("Choose another category or Uncategorized.", viewModel.ErrorMessage);
    }
}
