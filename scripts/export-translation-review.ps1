# Exports every non-English catalog to a CSV that a native speaker can review.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/export-translation-review.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/export-translation-review.ps1 -Language de,ru
#
# Output goes to the git-ignored artifacts/i18n-review/ folder. The CSV columns are:
#   Key, English, Translation, Context, Status
#
# To import corrections:
#   1. Edit src/TubeNest/Resources/Languages/<code>.json with the reviewed text.
#   2. Run `dotnet test TubeNest.sln -c Debug` (the localization audits check key parity,
#      placeholders, plural variants, empty values, the English allow-list, mixed scripts and
#      brand names).
#   3. Re-run this script so the review file matches the corrected catalog.
#
# The Status column never claims that a translation was reviewed. It says "Machine-assisted -
# awaiting native review" until a native speaker changes it in the CSV.

[CmdletBinding()]
param(
    [string[]]$Language,
    [string]$LanguagesDirectory,
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'

# Windows PowerShell 5.1 does not always populate $PSScriptRoot inside a param default, so
# resolve the defaults after the script starts.
if (-not $LanguagesDirectory) {
    $LanguagesDirectory = Join-Path $PSScriptRoot '..\src\TubeNest\Resources\Languages'
}

if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $PSScriptRoot '..\artifacts\i18n-review'
}

$englishPath = Join-Path $LanguagesDirectory 'en.json'
if (-not (Test-Path -LiteralPath $englishPath)) {
    throw "English catalog not found: $englishPath"
}

$english = Get-Content -Raw -LiteralPath $englishPath | ConvertFrom-Json
$files = Get-ChildItem -LiteralPath $LanguagesDirectory -Filter '*.json' |
    Where-Object { $_.BaseName -ne 'en' } |
    Sort-Object Name

if ($Language) {
    $wanted = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    # powershell -File passes "-Language de,ru" as one string, so split each entry on commas.
    foreach ($entry in $Language) {
        foreach ($code in ($entry -split ',')) {
            if ($code.Trim()) { [void]$wanted.Add($code.Trim()) }
        }
    }
    $files = $files | Where-Object { $wanted.Contains($_.BaseName) }
}

if (-not $files) {
    throw "No catalogs matched the requested language filter."
}

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

function Get-TranslationContext([string]$key) {
    if ($key.StartsWith('App.') -or $key.StartsWith('Common.')) { return 'Application chrome' }
    if ($key.StartsWith('SingleInstance.')) { return 'Second-instance notice' }
    if ($key.StartsWith('Error.Unexpected.')) { return 'Unexpected-error window' }
    if ($key.StartsWith('Nav.CategorySort.')) { return 'Category sort menu' }
    if ($key.StartsWith('Nav.')) { return 'Sidebar navigation' }
    if ($key.StartsWith('Toolbar.')) { return 'Toolbar' }
    if ($key.StartsWith('Sort.')) { return 'Channel sort menu' }
    if ($key.StartsWith('Search.')) { return 'Search box' }
    if ($key.StartsWith('Count.')) { return 'Channel count (CLDR plural)' }
    if ($key.StartsWith('Empty.')) { return 'Empty-state message' }
    if ($key.StartsWith('Channel.Error.')) { return 'Channel validation or YouTube error' }
    if ($key.StartsWith('Channel.')) { return 'Channel actions and editor' }
    if ($key.StartsWith('Selection.')) { return 'Multi-selection bar' }
    if ($key.StartsWith('Tooltip.')) { return 'Tooltip or accessible hint' }
    if ($key.StartsWith('Category.Icon.')) { return 'Icon label in the category editor and picker' }
    if ($key.StartsWith('Category.Error.')) { return 'Category validation error' }
    if ($key.StartsWith('Category.')) { return 'Category dialog, sidebar and menu' }
    if ($key.StartsWith('Settings.YouTube.')) { return 'Settings: YouTube Data API section' }
    if ($key.StartsWith('Settings.Library.')) { return 'Settings: library backup section' }
    if ($key.StartsWith('Settings.Accent.')) { return 'Settings: custom accent color' }
    if ($key.StartsWith('Settings.')) { return 'Settings dialog' }
    if ($key.StartsWith('Theme.')) { return 'Theme name' }
    if ($key.StartsWith('Accent.')) { return 'Accent color name' }
    if ($key.StartsWith('About.')) { return 'About window' }
    if ($key.StartsWith('Library.Warning.')) { return 'Import validation warning' }
    if ($key.StartsWith('Library.')) { return 'Import/export and backup dialogs' }
    return 'General UI text'
}

# Japanese, Simplified Chinese and Korean only select the CLDR "other" category for an
# integer count, so their catalogs intentionally omit the unused variants. Report those rows as
# not applicable instead of missing.
$otherOnlyLanguages = @('ja', 'zh-CN', 'ko')

$written = @()
foreach ($file in $files) {
    $catalog = Get-Content -Raw -LiteralPath $file.FullName | ConvertFrom-Json
    $code = $catalog.language.code
    $rows = foreach ($property in $english.strings.PSObject.Properties) {
        $key = $property.Name
        $translation = $catalog.strings.PSObject.Properties[$key].Value

        $isUnusedPluralVariant = $otherOnlyLanguages -contains $code -and
            $key -match '^(Count\.Channels|Category\.DeleteChannels)\.(Zero|One|Two|Few|Many)$'

        $status = if ($isUnusedPluralVariant) {
            'Not applicable - this language only uses the CLDR other form'
        }
        elseif ([string]::IsNullOrWhiteSpace($translation)) {
            'Missing - translate before review'
        }
        elseif ($translation -eq $property.Value) {
            'Unchanged from English - verify it is intentional'
        }
        else {
            'Machine-assisted - awaiting native review'
        }

        [pscustomobject]@{
            Key         = $key
            English     = $property.Value
            Translation = $translation
            Context     = Get-TranslationContext $key
            Status      = $status
        }
    }

    $outPath = Join-Path $OutputDirectory ("translation-review-{0}.csv" -f $code)
    $rows | Export-Csv -LiteralPath $outPath -NoTypeInformation -Encoding UTF8
    $written += $outPath
    Write-Host ("Wrote {0} ({1} rows)" -f $outPath, @($rows).Count)
}

Write-Host ''
Write-Host 'Review notes:'
Write-Host '  - The pass L2 and L3 catalogs are machine-assisted and have not been reviewed by a native speaker.'
Write-Host '  - Japanese uses polite です/ます, Simplified Chinese is concise and neutral, Korean uses polite 합니다/하세요체.'
Write-Host '  - Correct the JSON catalog, then run the Debug test suite and this script again.'
Write-Host ("  - Output folder (git-ignored): {0}" -f (Resolve-Path -LiteralPath $OutputDirectory))
