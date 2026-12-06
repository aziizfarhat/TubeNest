using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Channels;

namespace TubeNest.Services.Categories;

/// <summary>
/// Applies category changes to the in-memory catalog and persists them in order. All validation
/// happens before anything is mutated, so a rejected change leaves both the catalog and the file
/// untouched.
/// </summary>
public sealed class CategoryManager
{
    /// <summary>Prefix of generated custom IDs. The rest is a GUID, so renames never change it.</summary>
    public const string CustomIdPrefix = "custom-";

    private readonly CategoryCatalog _catalog;
    private readonly ChannelLibrary _library;
    private readonly ICategoryStore _store;
    private readonly ChannelLibraryPersistence _channelPersistence;
    private readonly HashSet<string>? _supportedLanguages;
    private readonly SerializedSaveQueue<CategoryDocument> _queue;
    private readonly object _gate = new();

    private bool _blockedPending;

    /// <param name="supportedLanguages">
    /// When provided, translations outside this set are dropped instead of stored.
    /// </param>
    public CategoryManager(
        CategoryCatalog catalog,
        ChannelLibrary library,
        ICategoryStore store,
        ChannelLibraryPersistence channelPersistence,
        IEnumerable<string>? supportedLanguages = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _channelPersistence = channelPersistence ?? throw new ArgumentNullException(nameof(channelPersistence));
        _supportedLanguages = supportedLanguages is null
            ? null
            : new HashSet<string>(supportedLanguages, StringComparer.OrdinalIgnoreCase);

        IsWriteBlocked = store.LastLoadStatus == StoreLoadStatus.Failed;
        _queue = new SerializedSaveQueue<CategoryDocument>(
            (document, _) => _store.SaveAsync(document),
            "category-save");
        _queue.StateChanged += (_, _) => SaveStateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>True when the startup load of <c>categories.json</c> failed and writes are disabled.</summary>
    public bool IsWriteBlocked { get; }

    /// <summary>True while the newest category document has not reached the disk.</summary>
    public bool HasUnsavedChanges
    {
        get
        {
            lock (_gate)
            {
                return _blockedPending || _queue.HasUnsavedChanges;
            }
        }
    }

    /// <summary>Raised when a category snapshot is queued, succeeds or fails.</summary>
    public event EventHandler? SaveStateChanged;

    /// <summary>The last failed category write, or <c>null</c>. Saves never throw at the caller.</summary>
    public Exception? LastError => _queue.LastError;

    /// <summary>Categories in display order (read-only view used by the delete dialog).</summary>
    public IReadOnlyList<Category> Categories => _catalog.Categories;

    public Category? FindCategory(string? categoryId) => _catalog.FindById(categoryId);

    /// <summary>Number of channels currently assigned to a category.</summary>
    public int CountChannels(string categoryId) =>
        _library.Count(channel =>
            string.Equals(channel.CategoryId, categoryId, StringComparison.Ordinal));

    /// <summary>Creates a custom category at the end of the list and queues a save.</summary>
    public CategoryValidationResult Create(CategoryDraft draft)
    {
        var normalized = Normalize(draft);
        var validation = CategoryValidator.Validate(normalized, _catalog);
        if (!validation.IsValid)
        {
            return validation;
        }

        var category = new Category
        {
            Id = CustomIdPrefix + Guid.NewGuid().ToString("N"),
            BaseName = normalized.BaseName,
            Translations = normalized.Translations,
            Icon = normalized.Icon,
            Color = normalized.Color,
            SortOrder = _catalog.Categories.Count,
            IsBuiltIn = false,
        };

        if (!_catalog.Add(category))
        {
            return CategoryValidationResult.Fail(CategoryValidationError.NotFound);
        }

        EnqueueSave();
        return CategoryValidationResult.Success;
    }

    /// <summary>Renames or restyles a custom category. Built-in categories are protected.</summary>
    public CategoryValidationResult Update(string categoryId, CategoryDraft draft)
    {
        var category = _catalog.FindById(categoryId);
        if (category is null)
        {
            return CategoryValidationResult.Fail(CategoryValidationError.NotFound);
        }

        if (category.IsBuiltIn)
        {
            return CategoryValidationResult.Fail(CategoryValidationError.BuiltInNotEditable);
        }

        var normalized = Normalize(draft);
        var validation = CategoryValidator.Validate(normalized, _catalog, excludeCategoryId: category.Id);
        if (!validation.IsValid)
        {
            return validation;
        }

        category.BaseName = normalized.BaseName;
        category.Translations = normalized.Translations;
        category.Icon = normalized.Icon;
        category.Color = normalized.Color;

        _catalog.NotifyChanged();
        EnqueueSave();
        return CategoryValidationResult.Success;
    }

    /// <summary>
    /// Deletes a custom category after moving its channels to <paramref name="reassignmentTargetId"/>
    /// (<c>null</c> = Uncategorized). The channel snapshot and the category list are both queued;
    /// no channel is ever deleted.
    /// </summary>
    public CategoryValidationResult Delete(string categoryId, string? reassignmentTargetId)
    {
        var category = _catalog.FindById(categoryId);
        if (category is null)
        {
            return CategoryValidationResult.Fail(CategoryValidationError.NotFound);
        }

        if (category.IsBuiltIn)
        {
            return CategoryValidationResult.Fail(CategoryValidationError.BuiltInNotEditable);
        }

        if (reassignmentTargetId is not null)
        {
            var target = _catalog.FindById(reassignmentTargetId);
            if (target is null ||
                string.Equals(target.Id, category.Id, StringComparison.Ordinal))
            {
                return CategoryValidationResult.Fail(CategoryValidationError.InvalidReassignment);
            }
        }

        var movedChannels = 0;
        foreach (var channel in _library)
        {
            if (string.Equals(channel.CategoryId, category.Id, StringComparison.Ordinal))
            {
                channel.CategoryId = reassignmentTargetId;
                movedChannels++;
            }
        }

        _catalog.Remove(category.Id);

        if (movedChannels > 0)
        {
            _ = _channelPersistence.SaveSnapshotAsync();
        }

        EnqueueSave();
        return CategoryValidationResult.Success;
    }

    /// <summary>Moves a category (built-in or custom) to a new position and queues a save.</summary>
    public CategoryValidationResult Move(string categoryId, int newIndex)
    {
        if (_catalog.FindById(categoryId) is null)
        {
            return CategoryValidationResult.Fail(CategoryValidationError.NotFound);
        }

        if (!_catalog.Move(categoryId, newIndex))
        {
            return CategoryValidationResult.Success;
        }

        EnqueueSave();
        return CategoryValidationResult.Success;
    }

    /// <summary>Waits for category writes and the channel reassignment writes they queued.</summary>
    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        await _queue.FlushAsync(cancellationToken).ConfigureAwait(false);
        await _channelPersistence.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Queues the newest category document again after a failed write.</summary>
    public Task RetryAsync(CancellationToken cancellationToken = default)
    {
        if (IsWriteBlocked)
        {
            return Task.CompletedTask;
        }

        var document = CategoryDocument.From(_catalog.Categories);
        return _queue.EnqueueAsync(document, cancellationToken);
    }

    private CategoryDraft Normalize(CategoryDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return CategoryValidator.Normalize(draft, _supportedLanguages);
    }

    private void EnqueueSave()
    {
        // The document is a deep copy built now, so a later edit cannot change this write.
        var document = CategoryDocument.From(_catalog.Categories);

        if (IsWriteBlocked)
        {
            lock (_gate)
            {
                _blockedPending = true;
            }

            SaveStateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        _ = _queue.EnqueueAsync(document);
    }
}
