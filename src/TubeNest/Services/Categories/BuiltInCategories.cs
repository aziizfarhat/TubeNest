using TubeNest.Models;

namespace TubeNest.Services.Categories;

/// <summary>
/// The 35 built-in categories. Their IDs are stable and must never change, because
/// channels reference categories by ID only. Custom categories are merged on top.
/// The last 15 were appended in a later release; existing IDs and order never move.
/// </summary>
public static class BuiltInCategories
{
    public const string GamingId = "gaming";
    public const string ArtificialIntelligenceId = "artificial-intelligence";
    public const string ScienceId = "science";
    public const string TechnologyId = "technology";
    public const string PoliticsId = "politics";
    public const string HistoryId = "history";
    public const string HumorId = "humor";
    public const string DocumentariesId = "documentaries";
    public const string NewsId = "news";
    public const string MusicId = "music";
    public const string EducationId = "education";
    public const string MiscellaneousId = "miscellaneous";
    public const string ShowsId = "shows";
    public const string MangaAnimeId = "manga-anime";
    public const string ReligionId = "religion";
    public const string DiyId = "diy";
    public const string NatureId = "nature";
    public const string AnimalsId = "animals";
    public const string CookingId = "cooking";
    public const string TutorialsId = "tutorials";

    public const string TravelId = "travel";
    public const string MoviesSeriesId = "movies-series";
    public const string DesignId = "design";
    public const string MythologyId = "mythology";
    public const string ThrillerCrimeId = "thriller-crime";
    public const string BooksStoriesId = "books-stories";
    public const string AsmrId = "asmr";
    public const string VlogsId = "vlogs";
    public const string AnimatedBackgroundsId = "animated-backgrounds";
    public const string PodcastsId = "podcasts";
    public const string ArtsId = "arts";
    public const string MagicTricksId = "magic-tricks";
    public const string AudiobooksId = "audiobooks";
    public const string PcConsolesId = "pc-consoles";
    public const string RestorationRepairId = "restoration-repair";

    /// <summary>Creates a fresh, ordered copy of the built-in categories.</summary>
    public static IReadOnlyList<Category> Create()
    {
        // Each built-in gets its own color from the shared palette, so every sidebar entry shows
        // the same kind of dot as a custom category. IDs, not colors, are the stable contract.
        return new List<Category>
        {
            Build(GamingId, "Gaming", "Gaming", "الألعاب", 0, "gamepad", CategoryColors.Palette[0],
                ("it", "Giochi"), ("de", "Spiele"), ("es", "Videojuegos"), ("pt-BR", "Jogos"), ("ru", "Игры"), ("uk", "Ігри")),
            Build(ArtificialIntelligenceId, "Artificial Intelligence", "Intelligence artificielle", "الذكاء الاصطناعي", 1, "sparkle", CategoryColors.Palette[10],
                ("it", "Intelligenza artificiale"), ("de", "Künstliche Intelligenz"), ("es", "Inteligencia artificial"), ("pt-BR", "Inteligência artificial"), ("ru", "Искусственный интеллект"), ("uk", "Штучний інтелект")),
            Build(ScienceId, "Science", "Science", "العلوم", 2, "flask", CategoryColors.Palette[2],
                ("it", "Scienza"), ("de", "Wissenschaft"), ("es", "Ciencia"), ("pt-BR", "Ciência"), ("ru", "Наука"), ("uk", "Наука")),
            Build(TechnologyId, "Technology", "Technologie", "التقنية", 3, "chip", CategoryColors.Palette[17],
                ("it", "Tecnologia"), ("de", "Technologie"), ("es", "Tecnología"), ("pt-BR", "Tecnologia"), ("ru", "Технологии"), ("uk", "Технології")),
            Build(PoliticsId, "Politics", "Politique", "السياسة", 4, "politics", CategoryColors.Palette[11],
                ("it", "Politica"), ("de", "Politik"), ("es", "Política"), ("pt-BR", "Política"), ("ru", "Политика"), ("uk", "Політика")),
            Build(HistoryId, "History", "Histoire", "التاريخ", 5, "history", CategoryColors.Palette[16],
                ("it", "Storia"), ("de", "Geschichte"), ("es", "Historia"), ("pt-BR", "História"), ("ru", "История"), ("uk", "Історія")),
            Build(HumorId, "Humor", "Humour", "الفكاهة", 6, "smile", CategoryColors.Palette[5],
                ("it", "Umorismo"), ("de", "Humor"), ("es", "Humor"), ("pt-BR", "Humor"), ("ru", "Юмор"), ("uk", "Гумор")),
            Build(DocumentariesId, "Documentaries", "Documentaires", "الأفلام الوثائقية", 7, "film", CategoryColors.Palette[9],
                ("it", "Documentari"), ("de", "Dokumentationen"), ("es", "Documentales"), ("pt-BR", "Documentários"), ("ru", "Документальное кино"), ("uk", "Документальне кіно")),
            Build(NewsId, "News", "Actualités", "الأخبار", 8, "news", CategoryColors.Palette[15],
                ("it", "Notizie"), ("de", "Nachrichten"), ("es", "Noticias"), ("pt-BR", "Notícias"), ("ru", "Новости"), ("uk", "Новини")),
            Build(MusicId, "Music", "Musique", "الموسيقى", 9, "music", CategoryColors.Palette[8],
                ("it", "Musica"), ("de", "Musik"), ("es", "Música"), ("pt-BR", "Música"), ("ru", "Музыка"), ("uk", "Музика")),
            Build(EducationId, "Education", "Éducation", "التعليم", 10, "book", CategoryColors.Palette[1],
                ("it", "Istruzione"), ("de", "Bildung"), ("es", "Educación"), ("pt-BR", "Educação"), ("ru", "Образование"), ("uk", "Освіта")),
            Build(MiscellaneousId, "Miscellaneous", "Divers", "متنوع", 11, "compass", CategoryColors.Palette[18],
                ("it", "Varie"), ("de", "Verschiedenes"), ("es", "Varios"), ("pt-BR", "Diversos"), ("ru", "Разное"), ("uk", "Різне")),
            Build(ShowsId, "Shows", "Spectacles", "العروض", 12, "play", CategoryColors.Palette[19],
                ("it", "Spettacoli"), ("de", "Shows"), ("es", "Programas"), ("pt-BR", "Programas"), ("ru", "Шоу"), ("uk", "Шоу")),
            Build(MangaAnimeId, "Manga / Anime", "Manga / Anime", "مانغا / أنمي", 13, "brush", CategoryColors.Palette[7],
                ("it", "Manga / Anime"), ("de", "Manga / Anime"), ("es", "Manga / Anime"), ("pt-BR", "Mangá / Anime"), ("ru", "Манга / Аниме"), ("uk", "Манґа / Аніме")),
            Build(ReligionId, "Religion", "Religion", "الدين", 14, "religion", CategoryColors.Palette[4],
                ("it", "Religione"), ("de", "Religion"), ("es", "Religión"), ("pt-BR", "Religião"), ("ru", "Религия"), ("uk", "Релігія")),
            Build(DiyId, "DIY", "DIY / Bricolage", "الأعمال اليدوية", 15, "tag", CategoryColors.Palette[13],
                ("it", "Fai da te"), ("de", "Heimwerken"), ("es", "Bricolaje"), ("pt-BR", "Faça você mesmo"), ("ru", "Своими руками"), ("uk", "Зроби сам")),
            Build(NatureId, "Nature", "Nature", "الطبيعة", 16, "leaf", CategoryColors.Palette[3],
                ("it", "Natura"), ("de", "Natur"), ("es", "Naturaleza"), ("pt-BR", "Natureza"), ("ru", "Природа"), ("uk", "Природа")),
            Build(AnimalsId, "Animals", "Animaux", "الحيوانات", 17, "paw", CategoryColors.Palette[12],
                ("it", "Animali"), ("de", "Tiere"), ("es", "Animales"), ("pt-BR", "Animais"), ("ru", "Животные"), ("uk", "Тварини")),
            Build(CookingId, "Cooking", "Cuisine", "الطبخ", 18, "pot", CategoryColors.Palette[6],
                ("it", "Cucina"), ("de", "Kochen"), ("es", "Cocina"), ("pt-BR", "Culinária"), ("ru", "Кулинария"), ("uk", "Кулінарія")),
            Build(TutorialsId, "Tutorials", "Tutoriels", "الدروس", 19, "graduation", CategoryColors.Palette[14],
                ("it", "Tutorial"), ("de", "Tutorials"), ("es", "Tutoriales"), ("pt-BR", "Tutoriais"), ("ru", "Уроки"), ("uk", "Уроки")),

            // Appended in release order after the original 20. Never reorder or reuse an ID.
            Build(TravelId, "Travel", "Voyages", "السفر", 20, "plane", CategoryColors.Palette[20],
                ("it", "Viaggi"), ("de", "Reisen"), ("es", "Viajes"), ("pt-BR", "Viagens"), ("ru", "Путешествия"), ("uk", "Подорожі")),
            Build(MoviesSeriesId, "Movies & Series", "Films et séries", "الأفلام والمسلسلات", 21, "clapper", CategoryColors.Palette[21],
                ("it", "Film e serie"), ("de", "Filme und Serien"), ("es", "Películas y series"), ("pt-BR", "Filmes e séries"), ("ru", "Фильмы и сериалы"), ("uk", "Фільми та серіали")),
            Build(DesignId, "Design", "Design", "التصميم", 22, "pen", CategoryColors.Palette[22],
                ("it", "Design"), ("de", "Design"), ("es", "Diseño"), ("pt-BR", "Design"), ("ru", "Дизайн"), ("uk", "Дизайн")),
            Build(MythologyId, "Mythology", "Mythologie", "الأساطير", 23, "temple", CategoryColors.Palette[23],
                ("it", "Mitologia"), ("de", "Mythologie"), ("es", "Mitología"), ("pt-BR", "Mitologia"), ("ru", "Мифология"), ("uk", "Міфологія")),
            Build(ThrillerCrimeId, "Thriller & Crime", "Thriller et crime", "الإثارة والجريمة", 24, "magnifier", CategoryColors.Palette[24],
                ("it", "Thriller e crime"), ("de", "Thriller und Krimi"), ("es", "Suspense y crimen"), ("pt-BR", "Suspense e crime"), ("ru", "Триллеры и криминал"), ("uk", "Трилери та кримінал")),
            Build(BooksStoriesId, "Books & Stories", "Livres et histoires", "الكتب والقصص", 25, "bookmark", CategoryColors.Palette[25],
                ("it", "Libri e storie"), ("de", "Bücher und Geschichten"), ("es", "Libros e historias"), ("pt-BR", "Livros e histórias"), ("ru", "Книги и истории"), ("uk", "Книги та історії")),
            Build(AsmrId, "ASMR", "ASMR", "ASMR", 26, "wave", CategoryColors.Palette[26],
                ("it", "ASMR"), ("de", "ASMR"), ("es", "ASMR"), ("pt-BR", "ASMR"), ("ru", "ASMR"), ("uk", "ASMR")),
            Build(VlogsId, "Vlogs", "Vlogs", "فلوقات", 27, "camera", CategoryColors.Palette[27],
                ("it", "Vlog"), ("de", "Vlogs"), ("es", "Vlogs"), ("pt-BR", "Vlogs"), ("ru", "Влоги"), ("uk", "Влоги")),
            Build(AnimatedBackgroundsId, "Animated Backgrounds", "Fonds animés", "خلفيات متحركة", 28, "image", CategoryColors.Palette[28],
                ("it", "Sfondi animati"), ("de", "Animierte Hintergründe"), ("es", "Fondos animados"), ("pt-BR", "Planos de fundo animados"), ("ru", "Анимированные фоны"), ("uk", "Анімовані фони")),
            Build(PodcastsId, "Podcasts", "Podcasts", "البودكاست", 29, "microphone", CategoryColors.Palette[29],
                ("it", "Podcast"), ("de", "Podcasts"), ("es", "Pódcast"), ("pt-BR", "Podcasts"), ("ru", "Подкасты"), ("uk", "Подкасти")),
            Build(ArtsId, "Arts", "Arts", "الفنون", 30, "palette", CategoryColors.Palette[30],
                ("it", "Arte"), ("de", "Kunst"), ("es", "Arte"), ("pt-BR", "Artes"), ("ru", "Искусство"), ("uk", "Мистецтво")),
            Build(MagicTricksId, "Magic & Tricks", "Magie et tours", "السحر والحيل", 31, "wand", CategoryColors.Palette[31],
                ("it", "Magia e trucchi"), ("de", "Magie und Tricks"), ("es", "Magia y trucos"), ("pt-BR", "Mágica e truques"), ("ru", "Магия и трюки"), ("uk", "Магія та трюки")),
            Build(AudiobooksId, "Audiobooks", "Livres audio", "الكتب الصوتية", 32, "headphones", CategoryColors.Palette[32],
                ("it", "Audiolibri"), ("de", "Hörbücher"), ("es", "Audiolibros"), ("pt-BR", "Audiolivros"), ("ru", "Аудиокниги"), ("uk", "Аудіокниги")),
            Build(PcConsolesId, "PC & Consoles", "PC et consoles", "الحاسوب وأجهزة الألعاب", 33, "monitor", CategoryColors.Palette[33],
                ("it", "PC e console"), ("de", "PC und Konsolen"), ("es", "PC y consolas"), ("pt-BR", "PC e consoles"), ("ru", "ПК и консоли"), ("uk", "ПК та консолі")),
            Build(RestorationRepairId, "Restoration & Repair", "Restauration et réparation", "الترميم والإصلاح", 34, "wrench", CategoryColors.Palette[34],
                ("it", "Restauro e riparazione"), ("de", "Restaurierung und Reparatur"), ("es", "Restauración y reparación"), ("pt-BR", "Restauração e reparos"), ("ru", "Реставрация и ремонт"), ("uk", "Реставрація та ремонт")),
        };
    }

    private static Category Build(
        string id,
        string englishName,
        string frenchName,
        string arabicName,
        int sortOrder,
        string icon,
        string color,
        params (string Code, string Name)[] additionalTranslations)
    {
        var translations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = englishName,
            ["fr"] = frenchName,
            ["ar"] = arabicName,
        };

        foreach (var (code, name) in additionalTranslations)
        {
            translations[code] = name;
        }

        return new Category
        {
            Id = id,
            BaseName = englishName,
            Translations = translations,
            Icon = icon,
            Color = color,
            SortOrder = sortOrder,
            IsBuiltIn = true,
        };
    }
}
