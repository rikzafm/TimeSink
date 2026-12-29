import Foundation

/// The search box of the Settings page. The same rules as on Windows.
public enum SettingsSearch {
    /// The rows that match, all of them for a blank query. Every word of the query must hit a word of the row: at its start, or
    /// anywhere in it from three letters on. Only when no row does, words of four letters or more may be misspelled.
    public static func match(_ query: String, in rows: [SettingsRow]) -> Set<SettingsRowID> {
        let wanted = words(query)
        if wanted.isEmpty { return Set(rows.map(\.id)) }
        let fields = rows.map { (id: $0.id, words: words(([$0.section.title, $0.label, $0.desc, $0.keywords] + $0.options).joined(separator: " "))) }

        func matching(_ hits: (String, String) -> Bool) -> Set<SettingsRowID> {
            Set(fields.filter { row in wanted.allSatisfy { w in row.words.contains { hits(w, $0) } } }.map(\.id))
        }
        let exact = matching(isHit)
        return exact.isEmpty ? matching { isHit($0, $1) || isMisspelling($0, of: $1) } : exact
    }

    private static func words(_ text: String) -> [String] {
        FuzzySearch.fold(text).split(separator: " ").map(String.init)
    }

    private static func isHit(_ wanted: String, _ word: String) -> Bool {
        word.hasPrefix(wanted) || (wanted.count >= 3 && word.contains(wanted))
    }

    /// One edit, or two from eight letters on, away from the word or its beginning. Neither may be shorter than four letters: "thme" is
    /// also one edit from "the".
    private static func isMisspelling(_ wanted: String, of word: String) -> Bool {
        guard wanted.count >= 4, word.count >= 4 else { return false }
        return min(FuzzySearch.distance(wanted, word), FuzzySearch.distance(wanted, String(word.prefix(wanted.count)))) <= (wanted.count >= 8 ? 2 : 1)
    }
}
