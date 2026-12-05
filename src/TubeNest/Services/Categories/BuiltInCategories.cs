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
                ("it", "Giochi"), ("de", "Spiele"), ("es", "Videojuegos"), ("pt-BR", "Jogos"), ("ru", "Игры"), ("uk", "Ігри"), ("ja", "ゲーム"), ("zh-CN", "游戏"), ("ko", "게임")),
            Build(ArtificialIntelligenceId, "Artificial Intelligence", "Intelligence artificielle", "الذكاء الاصطناعي", 1, "sparkle", CategoryColors.Palette[10],
                ("it", "Intelligenza artificiale"), ("de", "Künstliche Intelligenz"), ("es", "Inteligencia artificial"), ("pt-BR", "Inteligência artificial"), ("ru", "Искусственный интеллект"), ("uk", "Штучний інтелект"), ("ja", "人工知能"), ("zh-CN", "人工智能"), ("ko", "인공지능")),
            Build(ScienceId, "Science", "Science", "العلوم", 2, "flask", CategoryColors.Palette[2],
                ("it", "Scienza"), ("de", "Wissenschaft"), ("es", "Ciencia"), ("pt-BR", "Ciência"), ("ru", "Наука"), ("uk", "Наука"), ("ja", "科学"), ("zh-CN", "科学"), ("ko", "과학")),
            Build(TechnologyId, "Technology", "Technologie", "التقنية", 3, "chip", CategoryColors.Palette[17],
                ("it", "Tecnologia"), ("de", "Technologie"), ("es", "Tecnología"), ("pt-BR", "Tecnologia"), ("ru", "Технологии"), ("uk", "Технології"), ("ja", "テクノロジー"), ("zh-CN", "科技"), ("ko", "기술")),
            Build(PoliticsId, "Politics", "Politique", "السياسة", 4, "politics", CategoryColors.Palette[11],
                ("it", "Politica"), ("de", "Politik"), ("es", "Política"), ("pt-BR", "Política"), ("ru", "Политика"), ("uk", "Політика"), ("ja", "政治"), ("zh-CN", "政治"), ("ko", "정치")),
            Build(HistoryId, "History", "Histoire", "التاريخ", 5, "history", CategoryColors.Palette[16],
                ("it", "Storia"), ("de", "Geschichte"), ("es", "Historia"), ("pt-BR", "História"), ("ru", "История"), ("uk", "Історія"), ("ja", "歴史"), ("zh-CN", "历史"), ("ko", "역사")),
            Build(HumorId, "Humor", "Humour", "الفكاهة", 6, "smile", CategoryColors.Palette[5],
                ("it", "Umorismo"), ("de", "Humor"), ("es", "Humor"), ("pt-BR", "Humor"), ("ru", "Юмор"), ("uk", "Гумор"), ("ja", "ユーモア"), ("zh-CN", "幽默"), ("ko", "유머")),
            Build(DocumentariesId, "Documentaries", "Documentaires", "الأفلام الوثائقية", 7, "film", CategoryColors.Palette[9],
                ("it", "Documentari"), ("de", "Dokumentationen"), ("es", "Documentales"), ("pt-BR", "Documentários"), ("ru", "Документальное кино"), ("uk", "Документальне кіно"), ("ja", "ドキュメンタリー"), ("zh-CN", "纪录片"), ("ko", "다큐멘터리")),
            Build(NewsId, "News", "Actualités", "الأخبار", 8, "news", CategoryColors.Palette[15],
                ("it", "Notizie"), ("de", "Nachrichten"), ("es", "Noticias"), ("pt-BR", "Notícias"), ("ru", "Новости"), ("uk", "Новини"), ("ja", "ニュース"), ("zh-CN", "新闻"), ("ko", "뉴스")),
            Build(MusicId, "Music", "Musique", "الموسيقى", 9, "music", CategoryColors.Palette[8],
                ("it", "Musica"), ("de", "Musik"), ("es", "Música"), ("pt-BR", "Música"), ("ru", "Музыка"), ("uk", "Музика"), ("ja", "音楽"), ("zh-CN", "音乐"), ("ko", "음악")),
            Build(EducationId, "Education", "Éducation", "التعليم", 10, "book", CategoryColors.Palette[1],
                ("it", "Istruzione"), ("de", "Bildung"), ("es", "Educación"), ("pt-BR", "Educação"), ("ru", "Образование"), ("uk", "Освіта"), ("ja", "教育"), ("zh-CN", "教育"), ("ko", "교육")),
            Build(MiscellaneousId, "Miscellaneous", "Divers", "متنوع", 11, "compass", CategoryColors.Palette[18],
                ("it", "Varie"), ("de", "Verschiedenes"), ("es", "Varios"), ("pt-BR", "Diversos"), ("ru", "Разное"), ("uk", "Різне"), ("ja", "その他"), ("zh-CN", "其他"), ("ko", "기타")),
            Build(ShowsId, "Shows", "Spectacles", "العروض", 12, "play", CategoryColors.Palette[19],
                ("it", "Spettacoli"), ("de", "Shows"), ("es", "Programas"), ("pt-BR", "Programas"), ("ru", "Шоу"), ("uk", "Шоу"), ("ja", "番組"), ("zh-CN", "节目"), ("ko", "쇼")),
            Build(MangaAnimeId, "Manga / Anime", "Manga / Anime", "مانغا / أنمي", 13, "brush", CategoryColors.Palette[7],
                ("it", "Manga / Anime"), ("de", "Manga / Anime"), ("es", "Manga / Anime"), ("pt-BR", "Mangá / Anime"), ("ru", "Манга / Аниме"), ("uk", "Манґа / Аніме"), ("ja", "漫画・アニメ"), ("zh-CN", "漫画 / 动画"), ("ko", "만화·애니메이션")),
            Build(ReligionId, "Religion", "Religion", "الدين", 14, "religion", CategoryColors.Palette[4],
                ("it", "Religione"), ("de", "Religion"), ("es", "Religión"), ("pt-BR", "Religião"), ("ru", "Религия"), ("uk", "Релігія"), ("ja", "宗教"), ("zh-CN", "宗教"), ("ko", "종교")),
            Build(DiyId, "DIY", "DIY / Bricolage", "الأعمال اليدوية", 15, "tag", CategoryColors.Palette[13],
                ("it", "Fai da te"), ("de", "Heimwerken"), ("es", "Bricolaje"), ("pt-BR", "Faça você mesmo"), ("ru", "Своими руками"), ("uk", "Зроби сам"), ("ja", "DIY"), ("zh-CN", "DIY"), ("ko", "DIY")),
            Build(NatureId, "Nature", "Nature", "الطبيعة", 16, "leaf", CategoryColors.Palette[3],
                ("it", "Natura"), ("de", "Natur"), ("es", "Naturaleza"), ("pt-BR", "Natureza"), ("ru", "Природа"), ("uk", "Природа"), ("ja", "自然"), ("zh-CN", "自然"), ("ko", "자연")),
            Build(AnimalsId, "Animals", "Animaux", "الحيوانات", 17, "paw", CategoryColors.Palette[12],
                ("it", "Animali"), ("de", "Tiere"), ("es", "Animales"), ("pt-BR", "Animais"), ("ru", "Животные"), ("uk", "Тварини"), ("ja", "動物"), ("zh-CN", "动物"), ("ko", "동물")),
            Build(CookingId, "Cooking", "Cuisine", "الطبخ", 18, "pot", CategoryColors.Palette[6],
                ("it", "Cucina"), ("de", "Kochen"), ("es", "Cocina"), ("pt-BR", "Culinária"), ("ru", "Кулинария"), ("uk", "Кулінарія"), ("ja", "料理"), ("zh-CN", "烹饪"), ("ko", "요리")),
            Build(TutorialsId, "Tutorials", "Tutoriels", "الدروس", 19, "graduation", CategoryColors.Palette[14],
                ("it", "Tutorial"), ("de", "Tutorials"), ("es", "Tutoriales"), ("pt-BR", "Tutoriais"), ("ru", "Уроки"), ("uk", "Уроки"), ("ja", "チュートリアル"), ("zh-CN", "教程"), ("ko", "튜토리얼")),

            // Appended in release order after the original 20. Never reorder or reuse an ID.
            Build(TravelId, "Travel", "Voyages", "السفر", 20, "plane", CategoryColors.Palette[20],
                ("it", "Viaggi"), ("de", "Reisen"), ("es", "Viajes"), ("pt-BR", "Viagens"), ("ru", "Путешествия"), ("uk", "Подорожі"), ("ja", "旅行"), ("zh-CN", "旅行"), ("ko", "여행")),
            Build(MoviesSeriesId, "Movies & Series", "Films et séries", "الأفلام والمسلسلات", 21, "clapper", CategoryColors.Palette[21],
                ("it", "Film e serie"), ("de", "Filme und Serien"), ("es", "Películas y series"), ("pt-BR", "Filmes e séries"), ("ru", "Фильмы и сериалы"), ("uk", "Фільми та серіали"), ("ja", "映画・シリーズ"), ("zh-CN", "电影与剧集"), ("ko", "영화·시리즈")),
            Build(DesignId, "Design", "Design", "التصميم", 22, "pen", CategoryColors.Palette[22],
                ("it", "Design"), ("de", "Design"), ("es", "Diseño"), ("pt-BR", "Design"), ("ru", "Дизайн"), ("uk", "Дизайн"), ("ja", "デザイン"), ("zh-CN", "设计"), ("ko", "디자인")),
            Build(MythologyId, "Mythology", "Mythologie", "الأساطير", 23, "temple", CategoryColors.Palette[23],
                ("it", "Mitologia"), ("de", "Mythologie"), ("es", "Mitología"), ("pt-BR", "Mitologia"), ("ru", "Мифология"), ("uk", "Міфологія"), ("ja", "神話"), ("zh-CN", "神话"), ("ko", "신화")),
            Build(ThrillerCrimeId, "Thriller & Crime", "Thriller et crime", "الإثارة والجريمة", 24, "magnifier", CategoryColors.Palette[24],
                ("it", "Thriller e crime"), ("de", "Thriller und Krimi"), ("es", "Suspense y crimen"), ("pt-BR", "Suspense e crime"), ("ru", "Триллеры и криминал"), ("uk", "Трилери та кримінал"), ("ja", "スリラー・犯罪"), ("zh-CN", "惊悚与犯罪"), ("ko", "스릴러·범죄")),
            Build(BooksStoriesId, "Books & Stories", "Livres et histoires", "الكتب والقصص", 25, "bookmark", CategoryColors.Palette[25],
                ("it", "Libri e storie"), ("de", "Bücher und Geschichten"), ("es", "Libros e historias"), ("pt-BR", "Livros e histórias"), ("ru", "Книги и истории"), ("uk", "Книги та історії"), ("ja", "本・物語"), ("zh-CN", "图书与故事"), ("ko", "책·이야기")),
            Build(AsmrId, "ASMR", "ASMR", "ASMR", 26, "wave", CategoryColors.Palette[26],
                ("it", "ASMR"), ("de", "ASMR"), ("es", "ASMR"), ("pt-BR", "ASMR"), ("ru", "ASMR"), ("uk", "ASMR"), ("ja", "ASMR"), ("zh-CN", "ASMR"), ("ko", "ASMR")),
            Build(VlogsId, "Vlogs", "Vlogs", "فلوقات", 27, "camera", CategoryColors.Palette[27],
                ("it", "Vlog"), ("de", "Vlogs"), ("es", "Vlogs"), ("pt-BR", "Vlogs"), ("ru", "Влоги"), ("uk", "Влоги"), ("ja", "Vlog"), ("zh-CN", "生活记录"), ("ko", "브이로그")),
            Build(AnimatedBackgroundsId, "Animated Backgrounds", "Fonds animés", "خلفيات متحركة", 28, "image", CategoryColors.Palette[28],
                ("it", "Sfondi animati"), ("de", "Animierte Hintergründe"), ("es", "Fondos animados"), ("pt-BR", "Planos de fundo animados"), ("ru", "Анимированные фоны"), ("uk", "Анімовані фони"), ("ja", "アニメーション背景"), ("zh-CN", "动态背景"), ("ko", "애니메이션 배경")),
            Build(PodcastsId, "Podcasts", "Podcasts", "البودكاست", 29, "microphone", CategoryColors.Palette[29],
                ("it", "Podcast"), ("de", "Podcasts"), ("es", "Pódcast"), ("pt-BR", "Podcasts"), ("ru", "Подкасты"), ("uk", "Подкасти"), ("ja", "ポッドキャスト"), ("zh-CN", "播客"), ("ko", "팟캐스트")),
            Build(ArtsId, "Arts", "Arts", "الفنون", 30, "palette", CategoryColors.Palette[30],
                ("it", "Arte"), ("de", "Kunst"), ("es", "Arte"), ("pt-BR", "Artes"), ("ru", "Искусство"), ("uk", "Мистецтво"), ("ja", "アート"), ("zh-CN", "艺术"), ("ko", "예술")),
            Build(MagicTricksId, "Magic & Tricks", "Magie et tours", "السحر والحيل", 31, "wand", CategoryColors.Palette[31],
                ("it", "Magia e trucchi"), ("de", "Magie und Tricks"), ("es", "Magia y trucos"), ("pt-BR", "Mágica e truques"), ("ru", "Магия и трюки"), ("uk", "Магія та трюки"), ("ja", "マジック・手品"), ("zh-CN", "魔术"), ("ko", "마술·트릭")),
            Build(AudiobooksId, "Audiobooks", "Livres audio", "الكتب الصوتية", 32, "headphones", CategoryColors.Palette[32],
                ("it", "Audiolibri"), ("de", "Hörbücher"), ("es", "Audiolibros"), ("pt-BR", "Audiolivros"), ("ru", "Аудиокниги"), ("uk", "Аудіокниги"), ("ja", "オーディオブック"), ("zh-CN", "有声书"), ("ko", "오디오북")),
            Build(PcConsolesId, "PC & Consoles", "PC et consoles", "الحاسوب وأجهزة الألعاب", 33, "monitor", CategoryColors.Palette[33],
                ("it", "PC e console"), ("de", "PC und Konsolen"), ("es", "PC y consolas"), ("pt-BR", "PC e consoles"), ("ru", "ПК и консоли"), ("uk", "ПК та консолі"), ("ja", "PC・コンソール"), ("zh-CN", "电脑与主机"), ("ko", "PC·콘솔")),
            Build(RestorationRepairId, "Restoration & Repair", "Restauration et réparation", "الترميم والإصلاح", 34, "wrench", CategoryColors.Palette[34],
                ("it", "Restauro e riparazione"), ("de", "Restaurierung und Reparatur"), ("es", "Restauración y reparación"), ("pt-BR", "Restauração e reparos"), ("ru", "Реставрация и ремонт"), ("uk", "Реставрація та ремонт"), ("ja", "修復・修理"), ("zh-CN", "修复与维修"), ("ko", "복원·수리")),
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
