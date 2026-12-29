using System.Globalization;
using TimeSink.Core.Dailies;
using TimeSink.Core.Data;
using TimeSink.Core.Data.Migrations;
using TimeSink.Core.Settings;
using TimeSink.Core.Theming;
using TimeSink.Core.Usage;
using TimeSink.Tests.Backup;

namespace TimeSink.Tests.Dailies;

public sealed class DailiesCardTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 19, 42, 14, TimeSpan.Zero);
    private readonly BackupTestRig _rig = new();
    private readonly string _db;

    public DailiesCardTests()
    {
        _db = _rig.NewDb("live.db");
        using var db = Db.Open(_db);
        foreach (var app in new[] { "Zenless", "Arknights", "Notepad" }) db.InsertApp($@"c:\{app}.exe", app, 1_700_000_000);
        _rig.Exec(_db, "UPDATE apps SET kind = CASE display_name WHEN 'Notepad' THEN 0 ELSE 2 END");
    }

    public void Dispose() => _rig.Dispose();

    private DailiesCard Card() => DailiesCard.Load(new UsageContext(Now, TimeZoneInfo.Utc, null, () => null, () => WeekStart.Mon, dbPath: _db));

    // ---- which cards show ----

    [Fact]
    public void Gacha_games_never_set_up_are_offered_by_name_and_no_other_app_is()
    {
        var card = Card();
        card.Setup.Select(g => g.Name).Should().Equal("Arknights", "Zenless");
        card.Dailies.Count.Should().Be(0);
    }

    [Fact]
    public void A_game_with_a_stored_row_is_not_offered_even_when_it_is_off()
    {
        DailyStore.Save(_db, 1, new DailySetup(false, null), 1);
        Card().Setup.Select(g => g.Name).Should().Equal("Arknights");
    }

    [Fact]
    public void Not_now_keeps_the_card_away_until_another_gacha_game_is_tracked_and_then_offers_only_that_one()
    {
        DailiesCard.Skip(_db, Card().Setup.Select(g => g.AppId));
        Card().Setup.Should().BeEmpty();
        _rig.Exec(_db, "UPDATE apps SET kind = 2 WHERE display_name = 'Notepad'");
        Card().Setup.Select(g => g.Name).Should().Equal("Notepad");
        DailiesCard.Skip(_db, [3]);
        AppSettings.ForFile(_db).Get(Setting.DailiesSkipped).Should().BeEquivalentTo([1L, 2L, 3L]);
    }

    [Fact]
    public void A_skipped_game_stays_skipped_when_it_is_merged_into_another()
    {
        DailiesCard.Skip(_db, [1]);
        _rig.Exec(_db, "UPDATE apps SET canonical_id = 2 WHERE id = 1");
        Card().Setup.Should().BeEmpty();
    }

    [Fact]
    public void With_dailies_off_there_is_nothing_to_show()
    {
        DailyStore.Save(_db, 1, new DailySetup(true, 120), 1);
        AppSettings.ForFile(_db).Set(Setting.DailiesEnabled, false);
        Card().Should().Be(DailiesCard.Nothing);
    }

    [Fact]
    public void A_database_the_Agent_has_not_migrated_yet_shows_nothing()
    {
        _rig.Exec(_db, "DROP TABLE app_dailies; PRAGMA user_version = 5");
        Card().Should().Be(DailiesCard.Nothing);
    }

    [Fact]
    public void The_folded_state_is_read_with_the_card()
    {
        Card().Folded.Should().BeFalse();
        AppSettings.ForFile(_db).Set(Setting.DailiesFolded, true);
        Card().Folded.Should().BeTrue();
    }

    // ---- what they say ----

    private static readonly long T = Now.ToUnixTimeSeconds();
    private static string Clock(long utc) => DateTimeOffset.FromUnixTimeSeconds(utc).ToString("HH:mm", CultureInfo.InvariantCulture);
    private static long At(int day, int hour, int minute = 0) => new DateTimeOffset(2026, 12, day, hour, minute, 0, TimeSpan.Zero).ToUnixTimeSeconds();

    private static Daily Daily(bool done = false, DoneRule rule = DoneRule.Open, bool playing = false, long played = 0, long? opened = null, long? start = null, long? reset = null) =>
        new(1, "Game", rule, done, playing, played, opened, opened is null ? null : "pc", start ?? At(30, 2), reset ?? At(31, 2), 120, true, 1, []);

    private static DailiesResult Of(int left, int done, long? reset = null) =>
        new(Enumerable.Range(0, left).Select(_ => Daily(reset: reset)).ToList(), Enumerable.Range(0, done).Select(_ => Daily(done: true, opened: At(30, 12))).ToList());

    private static string Text(Phrase p) => Themes.Value.Strings.Get(p.Key) is var t && p.Args.Count == 0 ? t : string.Format(CultureInfo.InvariantCulture, t, p.Args.ToArray());
    private static readonly Lazy<Theme> Themes = new(() => new ThemeLoader(new FolderThemeSource(Path.Combine(AppContext.BaseDirectory, "themes"))).Load("pulse-dark"));

    [Theory]
    [InlineData(2, 2, "2 dailies left", "2 of 4 done", "Next reset in 6h 18m")]
    [InlineData(1, 0, "1 daily left", "0 of 1 done", "Next reset in 6h 18m")]
    [InlineData(0, 4, "All 4 dailies done", "Next reset 02:00", "Next reset 02:00")]
    [InlineData(0, 1, "1 daily done", "Next reset 02:00", "Next reset 02:00")]
    public void The_header_says_how_many_are_left_and_how_long(int left, int done, string title, string open, string folded)
    {
        var d = Of(left, done);
        Text(DailyPhrases.Headline(d)).Should().Be(title);
        Text(DailyPhrases.Note(d, false, T, Clock)).Should().Be(open);
        Text(DailyPhrases.Note(d, true, T, Clock)).Should().Be(folded);
    }

    [Fact]
    public void In_the_last_hour_the_header_counts_down_folded_or_not()
    {
        var d = Of(1, 3, reset: T + 48 * 60);
        Text(DailyPhrases.Note(d, false, T, Clock)).Should().Be("Resets in 48m");
        Text(DailyPhrases.Note(d, true, T, Clock)).Should().Be("Resets in 48m");
        DailyPhrases.IsUrgent(Daily(reset: T + 3599), T).Should().BeTrue();
        DailyPhrases.IsUrgent(Daily(reset: T + 3600), T).Should().BeFalse();
        DailyPhrases.IsUrgent(Daily(done: true, reset: T + 60), T).Should().BeFalse();
    }

    private static string Status(Daily d, string? other = null) => Text(DailyPhrases.Status(d, T, TimeZoneInfo.Utc, Clock, other));

    [Fact]
    public void Each_state_of_a_game_has_its_line()
    {
        Status(Daily()).Should().Be("Not opened yet \u00b7 resets 02:00");
        Status(Daily(rule: DoneRule.Play10, playing: true, played: 299, opened: T - 299)).Should().Be("Playing now \u00b7 4 of 10 min");
        Status(Daily(rule: DoneRule.Play10, played: 240, opened: At(30, 12))).Should().Be("Played 4 of 10 min \u00b7 resets 02:00");
        Status(Daily(done: true, opened: At(30, 18, 20))).Should().Be("Opened 18:20 \u00b7 resets 02:00");
        Status(Daily(done: true, opened: At(30, 18, 20)), "Mac").Should().Be("Opened 18:20 on Mac");
        Status(Daily(start: At(29, 20, 30), reset: At(30, 20, 30))).Should().Be("Not opened since 20:30 yesterday");
        Status(Daily(start: At(30, 0, 5), reset: T + 600)).Should().Be("Not opened since 00:05");
    }
}
