namespace TubeNest.Services.Categories;

/// <summary>Why a category change was rejected.</summary>
public enum CategoryValidationError
{
    None = 0,
    NameRequired,
    NameTooLong,
    NameDuplicate,
    TranslationTooLong,
    ColorInvalid,
    IconUnknown,
    NotFound,
    BuiltInNotEditable,
    InvalidReassignment,
}

/// <summary>Outcome of validating a category draft or a category operation.</summary>
public sealed record CategoryValidationResult(bool IsValid, CategoryValidationError Error)
{
    public static CategoryValidationResult Success { get; } = new(true, CategoryValidationError.None);

    public static CategoryValidationResult Fail(CategoryValidationError error) => new(false, error);

    /// <summary>True when the change is allowed.</summary>
    public bool Succeeded => IsValid;
}
