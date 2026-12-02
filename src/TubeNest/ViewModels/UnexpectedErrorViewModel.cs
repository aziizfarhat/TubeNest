using System.Text.RegularExpressions;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>
/// Backs the global unexpected-error dialog. It shows a friendly localized message, the log
/// folder and a copyable technical detail block that is scrubbed of key-like values.
/// </summary>
public sealed partial class UnexpectedErrorViewModel : ViewModelBase
{
    private const int MaxDetailsLength = 6000;

    private static readonly Regex SecretPattern = new(
        @"(?i)\b(x-goog-api-key|api[_-]?key|key)\b\s*[=:]\s*\S+",
        RegexOptions.Compiled);

    private readonly string _copiedMessage;
    private readonly string _copyFailedMessage;
    private readonly string _clearMessage = string.Empty;

    public UnexpectedErrorViewModel(
        ILocalizationService localization,
        Exception exception,
        string dataDirectory)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        Title = localization.Get("Error.Unexpected.Title");
        Body = localization.Get("Error.Unexpected.Body");
        DetailsLabel = localization.Get("Error.Unexpected.DetailsLabel");
        CopyDetailsLabel = localization.Get("Error.Unexpected.CopyDetails");
        LogFolderLabel = localization.Get("Error.Unexpected.LogFolder");
        OpenLogFolderLabel = localization.Get("Error.Unexpected.OpenLogFolder");
        _copiedMessage = localization.Get("Error.Unexpected.Copied");
        _copyFailedMessage = localization.Get("Error.Unexpected.CopyFailed");

        LogFolder = dataDirectory;
        Details = BuildDetails(exception);
        DiagnosticText = Details;
    }

    public string Title { get; }

    public string Body { get; }

    public string DetailsLabel { get; }

    public string CopyDetailsLabel { get; }

    public string LogFolderLabel { get; }

    public string OpenLogFolderLabel { get; }

    public string LogFolder { get; }

    /// <summary>Sanitized exception type, message and stack; never contains the API key.</summary>
    public string Details { get; }

    /// <summary>Text placed on the clipboard by "Copy details".</summary>
    public string DiagnosticText { get; }

    /// <summary>Feedback shown after a copy attempt; empty until the user copies.</summary>
    public string CopyStatus { get; private set; } = string.Empty;

    public void MarkCopied(bool success)
    {
        CopyStatus = success ? _copiedMessage : _copyFailedMessage;
        OnPropertyChanged(nameof(CopyStatus));
    }

    public void ClearCopyStatus()
    {
        if (CopyStatus.Length == 0)
        {
            return;
        }

        CopyStatus = _clearMessage;
        OnPropertyChanged(nameof(CopyStatus));
    }

    private static string BuildDetails(Exception exception)
    {
        var text = exception.ToString();
        text = SecretPattern.Replace(text, "$1=<redacted>");

        if (text.Length > MaxDetailsLength)
        {
            text = text[..MaxDetailsLength] + "…";
        }

        return text;
    }
}
