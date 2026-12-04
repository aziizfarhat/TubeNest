using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using TubeNest.Services.Localization;

namespace TubeNest.Helpers;

/// <summary>
/// Applies the active language's writing direction to every open window and keeps it in sync
/// when the user switches language.
/// </summary>
/// <remarks>
/// <see cref="Visual.FlowDirection"/> is an inherited property, so setting it on a
/// <see cref="Window"/> mirrors its whole content tree: sidebar, toolbar, grids, dialogs and
/// fields. Popups, context menus, tooltips and flyouts inherit the value through their logical
/// parent (the <c>Popup</c> belongs to the window's logical tree and its <c>PopupRoot</c> is
/// parented to that popup), so they follow without a separate pass. Controls that show user text
/// keep their own content-based <c>FlowDirection</c>, which the framework composes with the
/// window mirror to keep mixed-direction strings readable.
/// </remarks>
public static class AppDirection
{
    // Windows are tracked weakly so a closed dialog is collectable even if it was never
    // removed explicitly. The list also makes live switching work in headless tests, where
    // there is no classic desktop lifetime to enumerate.
    private static readonly List<WeakReference<Window>> Windows = new();
    private static ILocalizationService? _localization;

    /// <summary>Direction of the active language, defaulting to left-to-right.</summary>
    public static FlowDirection Current
    {
        get
        {
            var localization = LocalizationHost.CurrentOrDefault ?? _localization;
            return localization?.Direction == LanguageDirection.RightToLeft
                ? FlowDirection.RightToLeft
                : FlowDirection.LeftToRight;
        }
    }

    /// <summary>Starts following <paramref name="localization"/> and updates every open window.</summary>
    public static void Initialize(ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(localization);

        if (ReferenceEquals(_localization, localization))
        {
            ApplyToOpenWindows();
            return;
        }

        if (_localization is not null)
        {
            _localization.LanguageChanged -= OnLanguageChanged;
        }

        _localization = localization;
        localization.LanguageChanged += OnLanguageChanged;
        ApplyToOpenWindows();
    }

    /// <summary>Applies the current direction to one window, including a dialog about to open.</summary>
    public static void Apply(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.FlowDirection = Current;
        Track(window);
    }

    private static void Track(Window window)
    {
        for (var index = Windows.Count - 1; index >= 0; index--)
        {
            if (!Windows[index].TryGetTarget(out var existing))
            {
                Windows.RemoveAt(index);
                continue;
            }

            if (ReferenceEquals(existing, window))
            {
                return;
            }
        }

        Windows.Add(new WeakReference<Window>(window));
        window.Closed += OnWindowClosed;
    }

    private static void OnWindowClosed(object? sender, EventArgs e)
    {
        if (sender is not Window window)
        {
            return;
        }

        window.Closed -= OnWindowClosed;
        for (var index = Windows.Count - 1; index >= 0; index--)
        {
            if (!Windows[index].TryGetTarget(out var existing) || ReferenceEquals(existing, window))
            {
                Windows.RemoveAt(index);
            }
        }
    }

    private static void OnLanguageChanged(object? sender, EventArgs e) => ApplyToOpenWindows();

    private static void ApplyToOpenWindows()
    {
        for (var index = Windows.Count - 1; index >= 0; index--)
        {
            if (!Windows[index].TryGetTarget(out var window))
            {
                Windows.RemoveAt(index);
                continue;
            }

            window.FlowDirection = Current;
        }

        // Cover framework-created windows that were never passed through Apply.
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            foreach (var window in desktop.Windows)
            {
                window.FlowDirection = Current;
            }
        }
    }
}
