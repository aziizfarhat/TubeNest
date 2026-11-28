using Avalonia.Controls;
using Avalonia.Platform.Storage;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>Modal add/edit channel dialog. The view model validates and saves.</summary>
public partial class ChannelEditorDialog : Window
{
    private static readonly FilePickerFileType ImageFileType = new("Images")
    {
        Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.gif", "*.bmp", "*.webp" },
        MimeTypes = new[] { "image/png", "image/jpeg", "image/gif", "image/bmp", "image/webp" },
    };

    private ChannelEditorViewModel? _viewModel;

    public ChannelEditorDialog()
    {
        InitializeComponent();
    }

    public ChannelEditorDialog(ChannelEditorViewModel viewModel)
        : this()
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.CloseRequested += OnCloseRequested;
        viewModel.PickAvatarRequested += OnPickAvatarRequested;
        viewModel.ValidationFailed += OnValidationFailed;
        Closed += OnClosed;
    }

    private void OnCloseRequested(object? sender, bool saved) => Close(saved);

    /// <summary>Brings the first invalid field into view and focuses it after a rejected save.</summary>
    private void OnValidationFailed(object? sender, ChannelEditorField field)
    {
        Control? target = field switch
        {
            ChannelEditorField.Name => this.FindControl<TextBox>("ChannelNameBox"),
            ChannelEditorField.Url => this.FindControl<TextBox>("ChannelUrlBox"),
            ChannelEditorField.Handle => this.FindControl<TextBox>("ChannelHandleBox"),
            ChannelEditorField.Category => this.FindControl<CategoryPicker>("ChannelCategoryPicker"),
            ChannelEditorField.Avatar => this.FindControl<Button>("ChannelAvatarButton"),
            _ => null,
        };

        if (target is null)
        {
            return;
        }

        target.BringIntoView();
        target.Focus();

        if (target is CategoryPicker picker)
        {
            picker.FocusSearch();
        }
    }

    private async void OnPickAvatarRequested(object? sender, EventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = _viewModel.ChooseImageLabel,
                AllowMultiple = false,
                FileTypeFilter = new[] { ImageFileType },
            });

            if (files.Count == 0)
            {
                return;
            }

            var path = files[0].TryGetLocalPath();
            if (!string.IsNullOrWhiteSpace(path))
            {
                _viewModel.SetAvatarSource(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A picker failure leaves the dialog open with its current avatar.
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        _viewModel.CloseRequested -= OnCloseRequested;
        _viewModel.PickAvatarRequested -= OnPickAvatarRequested;
        _viewModel.ValidationFailed -= OnValidationFailed;
        _viewModel = null;
    }
}
