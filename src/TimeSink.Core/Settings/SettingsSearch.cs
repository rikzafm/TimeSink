using TimeSink.Core.Apps;

namespace TimeSink.Core.Settings;

/// <summary>
/// The search box of the Settings page: which rows stay on screen. The page keeps its order; rows are only hidden. A row is
/// found by its label, its description, its section, the names of its options and its <see cref="SettingRow.Keywords"/>.
/// </summary>
public static class SettingsSearch
{
    /// <summary>
    /// The ids of the rows that hold every word of <paramref name="query"/>: at the start of a word, or anywhere in one from
    /// three letters on. Only when nothing does are misspelled words tried, so a typo never adds rows to a good result. A
    /// blank query keeps every row.
    /// </summary>
    public static IReadOnlySet<string> Match(string? query, IReadOnlyList<SettingRow> rows)
    {
        var words = FuzzySearch.Fold(query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var texts = rows.Select(r => (r.Id, Words: Text(r).Split(' ', StringSplitOptions.RemoveEmptyEntries))).ToList();
        var exact = Find(Hits);
        return exact.Count > 0 ? exact : Find(Resembles);

        HashSet<string> Find(Func<string, string, bool> matches) =>
            texts.Where(t => words.All(w => t.Words.Any(f => matches(w, f)))).Select(t => t.Id).ToHashSet();
    }

    private static string Text(SettingRow row) =>
        FuzzySearch.Fold(string.Join(' ', row.OptionList.Select(o => o.Label).Prepend(row.Keywords).Prepend(row.Section).Prepend(row.Description).Prepend(row.Label)));

    private static bool Hits(string word, string field) =>
        word.Length >= 3 ? field.Contains(word, StringComparison.Ordinal) : field.StartsWith(word, StringComparison.Ordinal);

    private static bool Resembles(string word, string field)
    {
        if (Hits(word, field)) return true;
        if (word.Length < 4 || field.Length < 4) return false; // "thme" is one letter from "the", which half the rows say
        var allowed = word.Length >= 8 ? 2 : 1;
        return FuzzySearch.Distance(word, field) <= allowed || (field.Length > word.Length && FuzzySearch.Distance(word, field[..word.Length]) <= allowed);
    }
}
