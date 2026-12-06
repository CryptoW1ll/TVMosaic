using System.Text.RegularExpressions;

public static partial class ChannelCategoryClassifier
{
    private static readonly IReadOnlyDictionary<string, string> CategoryNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["general"] = "General", ["news"] = "News", ["sports"] = "Sports", ["sport"] = "Sports",
            ["motorsport"] = "Motorsport", ["auto"] = "Motorsport", ["poker"] = "Poker",
            ["animals"] = "Animals", ["animal"] = "Animals", ["wildlife"] = "Animals", ["history"] = "History",
            ["documentary"] = "Documentary", ["true crime"] = "True Crime", ["crime"] = "True Crime",
            ["warfare"] = "Warfare", ["military"] = "Warfare", ["gaming"] = "Gaming", ["technology"] = "Technology",
            ["tech"] = "Technology", ["health"] = "Health & Fitness", ["fitness"] = "Health & Fitness",
            ["music"] = "Music", ["movies"] = "Movies", ["movie"] = "Movies", ["series"] = "Series",
            ["entertainment"] = "Entertainment", ["kids"] = "Kids", ["culture"] = "Culture", ["education"] = "Education",
            ["business"] = "Business", ["lifestyle"] = "Lifestyle", ["religious"] = "Religious", ["religion"] = "Religious",
            ["travel"] = "Travel", ["weather"] = "Weather", ["legislative"] = "Legislative", ["shop"] = "Shopping",
            ["shopping"] = "Shopping", ["xxx"] = "Adult",
        };

    public static IReadOnlyList<string> GetSuggestedCategories(Channel channel, UpstreamChannelMetadata? metadata = null)
    {
        var categories = new List<string>();
        AddCategories(categories, metadata?.Categories);
        AddCategories(categories, channel.PlaylistCategories);
        AddCategory(categories, channel.Category);
        categories.RemoveAll(category => category.Equals("General", StringComparison.OrdinalIgnoreCase));

        if (categories.Count == 0)
        {
            var searchableText = string.Join(' ', new[]
            {
                channel.Name, metadata?.Network, metadata?.Website,
                metadata?.AltNames is null ? string.Empty : string.Join(' ', metadata.AltNames),
            }.Where(value => !string.IsNullOrWhiteSpace(value)));

            AddIfMatch(categories, searchableText, MotorsportPattern(), "Motorsport");
            AddIfMatch(categories, searchableText, PokerPattern(), "Poker");
            AddIfMatch(categories, searchableText, AnimalsPattern(), "Animals");
            AddIfMatch(categories, searchableText, TrueCrimePattern(), "True Crime");
            AddIfMatch(categories, searchableText, WarfarePattern(), "Warfare");
            AddIfMatch(categories, searchableText, GamingPattern(), "Gaming");
            AddIfMatch(categories, searchableText, HistoryPattern(), "History");
            AddIfMatch(categories, searchableText, TechnologyPattern(), "Technology");
            AddIfMatch(categories, searchableText, HealthPattern(), "Health & Fitness");
            AddIfMatch(categories, searchableText, NewsPattern(), "News");
        }

        if (categories.Count == 0) categories.Add("General");
        return categories.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static string NormalizeCategory(string? value)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length == 0) return "General";
        return CategoryNames.TryGetValue(normalized, out var displayName) ? displayName : normalized;
    }

    private static void AddCategories(ICollection<string> target, IEnumerable<string>? values)
    {
        if (values is null) return;
        foreach (var value in values) AddCategory(target, value);
    }

    private static void AddCategory(ICollection<string> target, string? value)
    {
        var category = NormalizeCategory(value);
        if (!target.Contains(category, StringComparer.OrdinalIgnoreCase)) target.Add(category);
    }

    private static void AddIfMatch(ICollection<string> target, string value, Regex pattern, string category)
    {
        if (pattern.IsMatch(value)) AddCategory(target, category);
    }

    [GeneratedRegex(@"\b(motorsport|motor sport|motogp|moto gp|formula ?1|f1|nascar|indycar|speedway|superbike|rally|racing)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MotorsportPattern();
    [GeneratedRegex(@"\b(poker|pokergo|cardplayer)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PokerPattern();
    [GeneratedRegex(@"\b(animal|animals|animal planet|wildlife|wild life|zoo|safari|nat geo wild|pet)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnimalsPattern();
    [GeneratedRegex(@"\b(true crime|crime|criminal|forensic|investigation|murder|homicide|cold case)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TrueCrimePattern();
    [GeneratedRegex(@"\b(warfare|military|army|navy|air force|armed forces|defence|defense|weapons|war channel|combat)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WarfarePattern();
    [GeneratedRegex(@"\b(gaming|gamer|esports|e-sports|video game|gameplay|twitch)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GamingPattern();
    [GeneratedRegex(@"\b(history|historical|ancient|heritage|civilisation|civilization)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HistoryPattern();
    [GeneratedRegex(@"\b(technology|tech channel|tech news|gadget|digital|computer|programming|science ?tech)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TechnologyPattern();
    [GeneratedRegex(@"\b(health|medical|medicine|fitness|wellness|doctor|hospital)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HealthPattern();
    [GeneratedRegex(@"\b(news|noticias|notizie|nachrichten|actualidad|actualite|newshour|newsroom|telejournal)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NewsPattern();
}
