using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>One entry of the category picker. A <c>null</c> id means Uncategorized.</summary>
public sealed record ChannelCategoryOption(string? Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Field that produced a validation error, used to place the inline message.</summary>
public enum ChannelEditorField
{
    None,
    Name,
    Url,
    Handle,
    Category,
    Avatar,
}

/// <summary>
/// Drives the add/edit channel dialog. Validation, duplicate detection, avatar import and
/// persistence are delegated to <see cref="ChannelManager"/>, so a rejected save never mutates
/// the library.
/// </summary>
public sealed partial class ChannelEditorViewModel : ViewModelBase
{
    private readonly ILocalizationService _localization;
    private readonly Func<ChannelDraft, Task<ChannelSaveResult>> _save;
    private readonly Channel? _existing;

    private bool _removeAvatar;
    private bool _ownsPreview;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _url = string.Empty;

    [ObservableProperty]
    private string _handle = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _notes = string.Empty;

    [ObservableProperty]
    private ChannelCategoryOption? _selectedCategory;

    [ObservableProperty]
    private Bitmap? _avatarPreview;

    [ObservableProperty]
    private bool _hasAvatar;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private ChannelEditorField _errorField;

    [ObservableProperty]
    private string _nameError = string.Empty;

    [ObservableProperty]
    private string _urlError = string.Empty;

    [ObservableProperty]
    private string _handleError = string.Empty;

    [ObservableProperty]
    private string _categoryError = string.Empty;

    [ObservableProperty]
    private string _avatarError = string.Empty;

    [ObservableProperty]
    private bool _isSaving;

    /// <summary>Raised when a rejected save should scroll to and focus a field.</summary>
    public event EventHandler<ChannelEditorField>? ValidationFailed;

    public bool HasNameError => !string.IsNullOrEmpty(NameError);

    public bool HasUrlError => !string.IsNullOrEmpty(UrlError);

    public bool HasHandleError => !string.IsNullOrEmpty(HandleError);

    public bool HasCategoryError => !string.IsNullOrEmpty(CategoryError);

    public bool HasAvatarError => !string.IsNullOrEmpty(AvatarError);

    partial void OnNameErrorChanged(string value) => OnPropertyChanged(nameof(HasNameError));

    partial void OnUrlErrorChanged(string value) => OnPropertyChanged(nameof(HasUrlError));

    partial void OnHandleErrorChanged(string value) => OnPropertyChanged(nameof(HasHandleError));

    partial void OnCategoryErrorChanged(string value) => OnPropertyChanged(nameof(HasCategoryError));

    partial void OnAvatarErrorChanged(string value) => OnPropertyChanged(nameof(HasAvatarError));

    public ChannelEditorViewModel(
        ILocalizationService localization,
        IReadOnlyList<Category> categories,
        Channel? existing,
        Func<ChannelDraft, Task<ChannelSaveResult>> save,
        IAvatarImageProvider? avatars = null)
    {
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        ArgumentNullException.ThrowIfNull(categories);
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _existing = existing;

        var options = new List<ChannelCategoryOption>
        {
            new(null, localization.Get("Nav.Uncategorized")),
        };
        options.AddRange(categories.Select(category => new ChannelCategoryOption(
            category.Id,
            category.GetDisplayName(localization.CurrentLanguage))));

        Categories = options;

        if (existing is not null)
        {
            Name = existing.Name;
            Url = existing.Url;
            Handle = existing.Handle ?? string.Empty;
            Description = existing.Description ?? string.Empty;
            Notes = existing.CustomNotes ?? string.Empty;
            SelectedCategory = Categories.FirstOrDefault(option =>
                                  string.Equals(option.Id, existing.CategoryId, StringComparison.Ordinal))
                              ?? Categories[0];

            if (!string.IsNullOrWhiteSpace(existing.ThumbnailPath))
            {
                AvatarPreview = avatars?.Get(existing.ThumbnailPath);
                HasAvatar = true;
            }
        }

        SelectedCategory ??= Categories.FirstOrDefault(option => option.Id is null);
    }

    /// <summary>Raised when the dialog should close; the flag tells whether a save happened.</summary>
    public event EventHandler<bool>? CloseRequested;

    /// <summary>Raised when the user asks to pick a local image. The view owns the file picker.</summary>
    public event EventHandler? PickAvatarRequested;

    public IReadOnlyList<ChannelCategoryOption> Categories { get; }

    public bool IsEditing => _existing is not null;

    public string Title => _localization.Get(IsEditing ? "Channel.EditTitle" : "Channel.AddTitle");

    public string SaveLabel => _localization.Get(IsEditing ? "Channel.Save" : "Channel.Add");

    /// <summary>Localized title of the image picker opened by the view.</summary>
    public string ChooseImageLabel => _localization.Get("Channel.ChooseImage");

    /// <summary>
    /// Accepts a local image chosen by the view. Loading the preview here only keeps the dialog
    /// responsive; the manager validates the bytes again before copying anything.
    /// </summary>
    public bool SetAvatarSource(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        Bitmap? preview;
        try
        {
            using var stream = File.OpenRead(path);
            preview = new Bitmap(stream);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or ArgumentException or NotSupportedException
                                              or InvalidOperationException)
        {
            ShowError("Channel.Error.AvatarNotImage", ChannelEditorField.Avatar);
            return false;
        }

        DisposeOwnedPreview();
        AvatarPreview = preview;
        _ownsPreview = true;
        _removeAvatar = false;
        HasAvatar = true;
        AvatarSourcePath = path;
        ClearErrorFor(ChannelEditorField.Avatar);
        return true;
    }

    /// <summary>Absolute path of a newly chosen image, or <c>null</c> when the current one is kept.</summary>
    public string? AvatarSourcePath { get; private set; }

    partial void OnAvatarPreviewChanged(Bitmap? value)
    {
        if (value is null)
        {
            HasAvatar = false;
        }
    }

    [RelayCommand]
    private void PickAvatar() => PickAvatarRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void RemoveAvatar()
    {
        _removeAvatar = true;
        AvatarSourcePath = null;
        DisposeOwnedPreview();
        AvatarPreview = null;
        HasAvatar = false;
        ClearErrorFor(ChannelEditorField.Avatar);
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsSaving)
        {
            return;
        }

        IsSaving = true;
        try
        {
            var draft = new ChannelDraft
            {
                Name = Name,
                Url = Url,
                Handle = Handle,
                Description = Description,
                Notes = Notes,
                CategoryId = SelectedCategory?.Id,
                AvatarSourcePath = AvatarSourcePath,
                RemoveAvatar = _removeAvatar,
            };

            var result = await _save(draft).ConfigureAwait(true);
            if (result.IsSuccess)
            {
                DisposeOwnedPreview();
                CloseRequested?.Invoke(this, true);
                return;
            }

            var failure = DescribeError(result.Error, result.ExistingChannelName);
            ShowError(failure.Key, failure.Field, result.ExistingChannelName);
            ValidationFailed?.Invoke(this, failure.Field);
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        DisposeOwnedPreview();
        CloseRequested?.Invoke(this, false);
    }

    private void ShowError(
        string key,
        ChannelEditorField field,
        string? existingChannelName = null)
    {
        var message = _localization.Get(key);
        if (key == "Channel.Error.NameTooLong")
        {
            message = string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                message,
                ChannelManager.MaxNameLength);
        }
        else if (key == "Channel.Error.DuplicateNamed")
        {
            message = string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                message,
                existingChannelName ?? string.Empty);
        }

        ClearFieldErrors();
        ErrorMessage = message;
        HasError = true;
        ErrorField = field;

        switch (field)
        {
            case ChannelEditorField.Name:
                NameError = message;
                break;
            case ChannelEditorField.Url:
                UrlError = message;
                break;
            case ChannelEditorField.Handle:
                HandleError = message;
                break;
            case ChannelEditorField.Category:
                CategoryError = message;
                break;
            case ChannelEditorField.Avatar:
                AvatarError = message;
                break;
        }
    }

    private void ClearError()
    {
        ClearFieldErrors();
        ErrorMessage = string.Empty;
        HasError = false;
        ErrorField = ChannelEditorField.None;
    }

    private void ClearErrorFor(ChannelEditorField field)
    {
        if (ErrorField != field)
        {
            return;
        }

        ClearError();
    }

    private void ClearFieldErrors()
    {
        NameError = string.Empty;
        UrlError = string.Empty;
        HandleError = string.Empty;
        CategoryError = string.Empty;
        AvatarError = string.Empty;
    }

    partial void OnNameChanged(string value) => ClearErrorFor(ChannelEditorField.Name);

    partial void OnUrlChanged(string value) => ClearErrorFor(ChannelEditorField.Url);

    partial void OnHandleChanged(string value) => ClearErrorFor(ChannelEditorField.Handle);

    partial void OnSelectedCategoryChanged(ChannelCategoryOption? value) =>
        ClearErrorFor(ChannelEditorField.Category);

    private readonly record struct ValidationFailure(string Key, ChannelEditorField Field);

    private ValidationFailure DescribeError(
        ChannelValidationError error,
        string? existingChannelName)
    {
        var key = error switch
        {
            ChannelValidationError.NameRequired => "Channel.Error.NameRequired",
            ChannelValidationError.NameTooLong => "Channel.Error.NameTooLong",
            ChannelValidationError.UrlRequired => "Channel.Error.UrlRequired",
            ChannelValidationError.UrlNotYouTube => "Channel.Error.UrlNotYouTube",
            ChannelValidationError.UrlUnsupportedScheme => "Channel.Error.UrlScheme",
            ChannelValidationError.UrlMalformed => "Channel.Error.UrlMalformed",
            ChannelValidationError.UrlShortLink => "Channel.Error.UrlShortLink",
            ChannelValidationError.UrlVideo => "Channel.Error.UrlVideo",
            ChannelValidationError.UrlPlaylist => "Channel.Error.UrlPlaylist",
            ChannelValidationError.UrlUnsupported => "Channel.Error.UrlUnsupported",
            ChannelValidationError.UrlInvalidHandle => "Channel.Error.UrlHandle",
            ChannelValidationError.UrlInvalidChannelId => "Channel.Error.UrlChannelId",
            ChannelValidationError.UrlInvalidUserName => "Channel.Error.UrlUser",
            ChannelValidationError.Duplicate => existingChannelName is null
                ? "Channel.Error.Duplicate"
                : "Channel.Error.DuplicateNamed",
            ChannelValidationError.CategoryNotFound => "Channel.Error.Category",
            ChannelValidationError.InvalidHandle => "Channel.Error.Handle",
            ChannelValidationError.AvatarMissing => "Channel.Error.AvatarMissing",
            ChannelValidationError.AvatarNotAnImage => "Channel.Error.AvatarNotImage",
            ChannelValidationError.AvatarTooLarge => "Channel.Error.AvatarTooLarge",
            ChannelValidationError.AvatarCopyFailed => "Channel.Error.AvatarCopy",
            ChannelValidationError.SampleLocked => "Channel.Error.SampleLocked",
            ChannelValidationError.NotFound => "Channel.Error.NotFound",
            _ => "Channel.Error.SaveFailed",
        };

        var field = error switch
        {
            ChannelValidationError.NameRequired or ChannelValidationError.NameTooLong =>
                ChannelEditorField.Name,
            ChannelValidationError.UrlRequired
                or ChannelValidationError.UrlNotYouTube
                or ChannelValidationError.UrlUnsupportedScheme
                or ChannelValidationError.UrlMalformed
                or ChannelValidationError.UrlShortLink
                or ChannelValidationError.UrlVideo
                or ChannelValidationError.UrlPlaylist
                or ChannelValidationError.UrlUnsupported
                or ChannelValidationError.UrlInvalidHandle
                or ChannelValidationError.UrlInvalidChannelId
                or ChannelValidationError.UrlInvalidUserName
                or ChannelValidationError.Duplicate => ChannelEditorField.Url,
            ChannelValidationError.InvalidHandle => ChannelEditorField.Handle,
            ChannelValidationError.CategoryNotFound => ChannelEditorField.Category,
            ChannelValidationError.AvatarMissing
                or ChannelValidationError.AvatarNotAnImage
                or ChannelValidationError.AvatarTooLarge
                or ChannelValidationError.AvatarCopyFailed => ChannelEditorField.Avatar,
            _ => ChannelEditorField.None,
        };

        return new ValidationFailure(key, field);
    }

    private void DisposeOwnedPreview()
    {
        if (!_ownsPreview)
        {
            return;
        }

        AvatarPreview?.Dispose();
        _ownsPreview = false;
    }
}
