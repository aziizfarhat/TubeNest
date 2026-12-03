using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
        Func<ChannelDraft, ChannelMetadata?, Task<ChannelSaveResult>>? save = null) =>
        new(
            localization,
            BuiltInCategories.Create(),
            existing: null,
            save ?? ((_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.Duplicate))));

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
    public void The_editor_fields_follow_the_text_direction()
    {
        var localization = PrepareLocalization();
        var viewModel = NewEditor(localization);
        viewModel.Name = "قرية الجدة";
        viewModel.Handle = "@قريةالجدة";
        viewModel.Description = "قناة عربية";

        var dialog = new ChannelEditorDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(FlowDirection.RightToLeft, dialog.FindControl<TextBox>("ChannelNameBox")!.FlowDirection);
        Assert.Equal(FlowDirection.RightToLeft, dialog.FindControl<TextBox>("ChannelHandleBox")!.FlowDirection);
        Assert.Equal(
            FlowDirection.RightToLeft,
            dialog.GetVisualDescendants()
                .OfType<TextBox>()
                .Single(box => box.AcceptsReturn && box.Height == 72 && box.Text == "قناة عربية")
                .FlowDirection);

        viewModel.Name = "Deep Field";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(FlowDirection.LeftToRight, dialog.FindControl<TextBox>("ChannelNameBox")!.FlowDirection);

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
    public void The_editor_form_sits_in_a_framed_panel_with_a_distinct_surface()
    {
        var localization = PrepareLocalization();
        var viewModel = new ChannelEditorViewModel(
            localization,
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))));

        var dialog = new ChannelEditorDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        var scroll = dialog.FindControl<ScrollViewer>("EditorScroll");
        Assert.NotNull(scroll);
        var panel = scroll!.GetVisualAncestors()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("formPanel"));
        Assert.NotNull(panel);
        Assert.True(panel!.BorderThickness.Left >= 1);
        Assert.True(panel.Padding.Left >= 12);

        var background = Assert.IsAssignableFrom<ISolidColorBrush>(panel.Background);
        Assert.True(
            Avalonia.Application.Current!.TryGetResource(
                "FormPanelBrush",
                dialog.ActualThemeVariant,
                out var expected),
            "Missing FormPanelBrush.");
        Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(expected).Color, background.Color);

        // The scrollbar lives inside the panel; the form leaves a gutter so fields never run
        // underneath it.
        var form = scroll.Content as Control;
        Assert.NotNull(form);
        Assert.True(form!.Margin.Right >= 4);

        dialog.Close();
    }

    [AvaloniaFact]
    public void The_validation_banner_is_outside_the_scroll_area_and_visible_on_error()
    {
        var localization = PrepareLocalization();
        var viewModel = new ChannelEditorViewModel(
            localization,
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(
                ChannelSaveResult.Fail(ChannelValidationError.Duplicate, "Deep Field")));

        var dialog = new ChannelEditorDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        var scroll = dialog.FindControl<ScrollViewer>("EditorScroll");
        var banner = dialog.FindControl<Border>("ValidationBanner");
        var footer = dialog.FindControl<StackPanel>("EditorFooter");
        Assert.NotNull(scroll);
        Assert.NotNull(banner);
        Assert.NotNull(footer);
        Assert.False(banner!.IsVisible);
        Assert.DoesNotContain(scroll, banner.GetVisualAncestors());
        Assert.DoesNotContain(scroll, footer!.GetVisualAncestors());

        viewModel.SaveCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(banner.IsVisible);
        var bannerText = dialog.FindControl<TextBlock>("ValidationBannerText");
        Assert.NotNull(bannerText);
        Assert.Equal("This channel already exists: \"Deep Field\".", bannerText!.Text);

        var urlError = dialog.FindControl<TextBlock>("ChannelUrlError");
        Assert.NotNull(urlError);
        Assert.True(urlError!.IsVisible);
        Assert.Equal(viewModel.ErrorMessage, urlError.Text);

        var urlBox = dialog.FindControl<TextBox>("ChannelUrlBox");
        Assert.NotNull(urlBox);
        Assert.True(urlBox!.IsFocused);

        dialog.Close();
    }

    [AvaloniaFact]
    public void The_category_picker_filters_and_commits_the_selected_option()
    {
        var localization = PrepareLocalization();
        var viewModel = NewEditor(localization);

        var dialog = new ChannelEditorDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        var picker = dialog.FindControl<CategoryPicker>("ChannelCategoryPicker");
        Assert.NotNull(picker);
        Assert.Same(viewModel.Categories, picker!.Options);
        Assert.Same(viewModel.SelectedCategory, picker.SelectedOption);

        picker.Open();
        picker.FilterText = "sci";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new[] { "Science" }, picker.FilteredOptions.Select(option => option.Name));

        picker.CommitHighlighted();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(BuiltInCategories.ScienceId, viewModel.SelectedCategory!.Id);
        Assert.Same(viewModel.SelectedCategory, picker.SelectedOption);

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

        var picker = dialog.FindControl<CategoryPicker>("ChannelCategoryPicker");
        Assert.NotNull(picker);
        Assert.Same(viewModel.Categories, picker!.Options);
        Assert.Same(viewModel.SelectedCategory, picker.SelectedOption);

        var science = viewModel.Categories.Single(option => option.Id == BuiltInCategories.ScienceId);
        picker.Open();
        picker.FilterText = "sci";
        Dispatcher.UIThread.RunJobs();
        picker.CommitHighlighted();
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
    public void The_refresh_dialog_lists_exactly_the_changing_fields_and_closes_with_the_choice()
    {
        var localization = PrepareLocalization();
        var preview = new ChannelRefreshPreview(
            Guid.NewGuid(),
            "Deep Field",
            new ChannelMetadata { Name = "New name" },
            new[]
            {
                new ChannelRefreshFieldChange(ChannelRefreshField.Name, "Old name", "New name"),
                new ChannelRefreshFieldChange(ChannelRefreshField.ChannelId, "UCold", "UCnew"),
            });
        var viewModel = new ChannelRefreshViewModel(localization, preview);
        var dialog = new ChannelRefreshDialog(viewModel);
        bool? choice = null;
        viewModel.CloseRequested += (_, confirmed) => choice = confirmed;

        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Same(viewModel, dialog.DataContext);
        Assert.Equal("Replace existing details for \"Deep Field\"?", dialog.Title);
        var list = dialog.FindControl<ItemsControl>("RefreshChanges");
        Assert.NotNull(list);
        Assert.Same(viewModel.Changes, list!.ItemsSource);
        Assert.Equal(2, viewModel.Changes.Count);
        Assert.Equal("Name", viewModel.Changes[0].FieldLabel);
        Assert.Equal("Old name", viewModel.Changes[0].CurrentValue);
        Assert.Equal("New name", viewModel.Changes[0].NewValue);
        Assert.Equal("Channel ID", viewModel.Changes[1].FieldLabel);

        viewModel.ConfirmCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(choice);
        Assert.False(dialog.IsVisible);

        choice = null;
        var second = new ChannelRefreshDialog(viewModel);
        second.Show();
        Dispatcher.UIThread.RunJobs();
        viewModel.CancelCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(choice);
        Assert.False(second.IsVisible);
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
