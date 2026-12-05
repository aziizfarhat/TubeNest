using TubeNest.Helpers;
using TubeNest.Services.Channels;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

public class TextNormalizationTests
{
    [Theory]
    [InlineData("ÉCLAIR", "eclair")]
    [InlineData("Cœur", "coeur")]
    [InlineData("Straße", "strasse")]
    [InlineData("Aeræ", "aerae")]
    [InlineData("Smørrebrød", "smorrebrod")]
    public void Latin_accents_and_ligatures_are_folded(string input, string expected) =>
        Assert.Equal(expected, TextNormalization.NormalizeForSearch(input));

    [Theory]
    [InlineData("مُحَمَّد", "محمد")]
    [InlineData("قُرْآن", "قرآن")]
    [InlineData("الْعَرَبِيَّة", "العربية")]
    public void Arabic_harakat_are_removed(string input, string expected) =>
        Assert.Equal(expected, TextNormalization.NormalizeForSearch(input));

    [Fact]
    public void Arabic_hamza_and_madda_letters_keep_their_identity()
    {
        Assert.Equal("قرآن", TextNormalization.NormalizeForSearch("قُرْآن"));
        Assert.Equal("أحمد", TextNormalization.NormalizeForSearch("أَحْمَد"));
        Assert.Equal("إسلام", TextNormalization.NormalizeForSearch("إِسْلَام"));
        Assert.Equal("مؤمن", TextNormalization.NormalizeForSearch("مُؤْمِن"));
    }

    [Fact]
    public void Japanese_voiced_and_semi_voiced_marks_are_preserved()
    {
        Assert.Equal("がっこう", TextNormalization.NormalizeForSearch("がっこう"));
        Assert.Equal("ぱん", TextNormalization.NormalizeForSearch("ぱん"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("か"),
            TextNormalization.NormalizeForSearch("が"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("は"),
            TextNormalization.NormalizeForSearch("ば"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("は"),
            TextNormalization.NormalizeForSearch("ぱ"));
    }

    [Fact]
    public void Hangul_is_preserved() =>
        Assert.Equal("한국어", TextNormalization.NormalizeForSearch("한국어"));

    [Fact]
    public void Cyrillic_breve_and_diaeresis_are_preserved()
    {
        Assert.Equal("й", TextNormalization.NormalizeForSearch("Й"));
        Assert.Equal("ё", TextNormalization.NormalizeForSearch("Ё"));
        Assert.Equal("ї", TextNormalization.NormalizeForSearch("Ї"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("и"),
            TextNormalization.NormalizeForSearch("й"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("е"),
            TextNormalization.NormalizeForSearch("ё"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("і"),
            TextNormalization.NormalizeForSearch("ї"));
    }

    [Theory]
    [InlineData("città", "citta")]
    [InlineData("perché", "perche")]
    [InlineData("più", "piu")]
    [InlineData("Größe", "grosse")]
    [InlineData("Mädchen", "madchen")]
    [InlineData("Über", "uber")]
    [InlineData("Español", "espanol")]
    [InlineData("canción", "cancion")]
    [InlineData("pingüino", "pinguino")]
    [InlineData("Português", "portugues")]
    [InlineData("ação", "acao")]
    [InlineData("coração", "coracao")]
    [InlineData("não", "nao")]
    [InlineData("põe", "poe")]
    public void Latin_accents_used_by_the_new_languages_are_folded(string input, string expected) =>
        Assert.Equal(expected, TextNormalization.NormalizeForSearch(input));

    [Theory]
    [InlineData("Йошкар-Ола", "йошкар-ола")]
    [InlineData("Ёлка", "ёлка")]
    [InlineData("Тёплый", "тёплый")]
    [InlineData("Ґанок", "ґанок")]
    [InlineData("Єдність", "єдність")]
    [InlineData("Їжак", "їжак")]
    [InlineData("Іграшка", "іграшка")]
    public void Russian_and_Ukrainian_letters_keep_their_identity(string input, string expected)
    {
        Assert.Equal(expected, TextNormalization.NormalizeForSearch(input));

        // These pairs differ by a single Ukrainian/Russian letter and must never collapse.
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("г"),
            TextNormalization.NormalizeForSearch("ґ"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("е"),
            TextNormalization.NormalizeForSearch("є"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("и"),
            TextNormalization.NormalizeForSearch("і"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("и"),
            TextNormalization.NormalizeForSearch("ї"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("е"),
            TextNormalization.NormalizeForSearch("ё"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("и"),
            TextNormalization.NormalizeForSearch("й"));
    }

    [Theory]
    [InlineData("Città di Roma", "citta")]
    [InlineData("Größe und Maß", "grosse und mass")]
    [InlineData("Español para niños", "espanol para ninos")]
    [InlineData("Coração da cidade", "coracao")]
    public void Channel_search_matches_accented_names_in_the_new_languages(string name, string query) =>
        Assert.True(ChannelSearch.Matches(new TubeNest.Models.Channel { Name = name }, query));

    [Fact]
    public void Comparison_normalization_strips_latin_accents_but_keeps_cyrillic_identity()
    {
        Assert.Equal("astrofecond", TextNormalization.NormalizeForComparison("@AstroFécond"));
        Assert.Equal("й", TextNormalization.NormalizeForComparison("Й"));
        Assert.NotEqual(
            TextNormalization.NormalizeForComparison("и"),
            TextNormalization.NormalizeForComparison("й"));
    }

    [Fact]
    public void Strip_diacritics_preserves_case_and_other_scripts()
    {
        Assert.Equal("AstroFecond", TextNormalization.StripDiacritics("AstroFécond"));
        Assert.Equal("Й", TextNormalization.StripDiacritics("Й"));
        Assert.Equal("が", TextNormalization.StripDiacritics("が"));
    }

    [Theory]
    [InlineData("ＡＢＣ", "abc")]
    [InlineData("１２３", "123")]
    [InlineData("＠ＨＡＮＤＬＥ", "@handle")]
    [InlineData("ｆｕｌｌ　ｗｉｄｔｈ", "full width")]
    [InlineData("Ｃｈａｎｎｅｌ　１２３", "channel 123")]
    public void Full_width_ascii_forms_fold_to_their_plain_forms(string input, string expected) =>
        Assert.Equal(expected, TextNormalization.NormalizeForSearch(input));

    [Fact]
    public void Full_width_folding_does_not_touch_kana_han_or_hangul()
    {
        Assert.Equal("がっこう", TextNormalization.NormalizeForSearch("がっこう"));
        Assert.Equal("ガッコウ", TextNormalization.NormalizeForSearch("ガッコウ"));
        Assert.Equal("한국어", TextNormalization.NormalizeForSearch("한국어"));
        Assert.Equal("漢字", TextNormalization.NormalizeForSearch("漢字"));

        // Half-width katakana are a presentation form of kana, not of ASCII, so they must not
        // be folded into full-width kana or into Latin letters.
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("がっこう"),
            TextNormalization.NormalizeForSearch("ｶﾞｯｺｳ"));
        Assert.Equal("ｶﾞｯｺｳ", TextNormalization.NormalizeForSearch("ｶﾞｯｺｳ"));
    }

    [Fact]
    public void Simplified_and_traditional_han_remain_distinct()
    {
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("汉字"),
            TextNormalization.NormalizeForSearch("漢字"));
        Assert.NotEqual(
            TextNormalization.NormalizeForSearch("频道"),
            TextNormalization.NormalizeForSearch("頻道"));
    }

    [Theory]
    [InlineData("Channel 123", "１２３")]
    [InlineData("Channel １２３", "123")]
    [InlineData("ＡＩ Weekly", "ai weekly")]
    [InlineData("AI Weekly", "ａｉ ｗｅｅｋｌｙ")]
    public void Channel_and_category_search_match_full_width_input(string name, string query)
    {
        Assert.True(ChannelSearch.Matches(new TubeNest.Models.Channel { Name = name }, query));
        Assert.True(CategoryFilter.Matches(name, query));
    }

    [Fact]
    public void Comparison_normalization_folds_a_full_width_handle_prefix()
    {
        Assert.Equal("handle", TextNormalization.NormalizeForComparison("＠ＨＡＮＤＬＥ"));
        Assert.Equal("channel123", TextNormalization.NormalizeForComparison("ｃｈａｎｎｅｌ１２３"));
    }

    [Fact]
    public void Search_and_picker_share_the_script_aware_normalization()
    {
        Assert.Equal("محمد", ChannelSearch.Normalize("مُحَمَّد"));
        Assert.True(CategoryFilter.Matches("مُحَمَّد", "محمد"));
        Assert.True(CategoryFilter.Matches("がっこう", "がっこう"));
        Assert.False(CategoryFilter.Matches("かっこう", "がっこう"));
        Assert.True(CategoryFilter.Matches("Йошкар", "йошкар"));
    }
}
