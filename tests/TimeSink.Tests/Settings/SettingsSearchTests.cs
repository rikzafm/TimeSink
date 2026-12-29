using TimeSink.Core.Settings;

namespace TimeSink.Tests.Settings;

public class SettingsSearchTests
{
    private static string[] Find(string? query) =>
        SettingsCatalogue.Rows.Select(r => r.Id).Where(SettingsSearch.Match(query, SettingsCatalogue.Rows).Contains).ToArray();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Without_a_query_every_row_stays(string? query) => Find(query).Should().Equal(SettingsCatalogue.Rows.Select(r => r.Id));

    [Theory]
    [InlineData("accent", "accent")]
    [InlineData("ACCENT", "accent")]
    [InlineData("pink", "accent")] // an option
    [InlineData("dark mode", "theme")]
    [InlineData("autostart", "startup")]
    [InlineData("csv", "export")]
    [InlineData("passphrase", "devicesSync")]
    [InlineData("rename", "deviceName")]
    [InlineData("ram", "resourceUse")]
    [InlineData("sunday", "weekStart")]
    [InlineData("reset time", "dailiesGames")]
    [InlineData("unins", "uninstall")] // while typing
    public void One_row_is_found_by_its_words_its_options_or_its_keywords(string query, string id) => Find(query).Should().Equal(id);

    [Fact]
    public void A_section_is_found_as_a_whole() =>
        Find("gacha").Should().Equal(SettingsCatalogue.InSection(SettingsCatalogue.Dailies).Select(r => r.Id));

    [Fact]
    public void Everything_that_notifies_is_found_together() =>
        Find("notification").Should().Equal("dailiesEvening", "dailiesLastCall", "dailiesRemindLater", "goalAlerts", "weeklySummary");

    [Fact]
    public void Every_word_must_match_and_their_order_does_not_matter()
    {
        Find("evening reminder").Should().Equal("dailiesEvening");
        Find("reminder evening").Should().Equal("dailiesEvening");
        Find("evening accent").Should().BeEmpty();
    }

    [Theory]
    [InlineData("acent", "accent")]
    [InlineData("uninstal", "uninstall")]
    [InlineData("keybaord", "keyboardShortcuts")]
    [InlineData("boarding keybaord", null)]
    [InlineData("cuts keybaord", "keyboardShortcuts")] // the other word may still be part of one
    public void A_misspelled_word_still_finds_its_row(string query, string? id)
    {
        if (id is null) Find(query).Should().BeEmpty();
        else Find(query).Should().Contain(id);
    }

    [Fact]
    public void A_misspelled_word_is_not_compared_with_a_word_as_short_as_the()
    {
        var found = Find("thme");
        found.Should().Contain("theme");
        found.Should().NotContain("countWhenLocked"); // "... behind the lock screen"
    }

    [Fact]
    public void A_typo_is_only_tried_when_nothing_matches_as_typed() =>
        Find("lime").Should().Equal("accent"); // "time" is one letter away and in many rows

    [Fact]
    public void Nonsense_finds_nothing() => Find("xyzzy").Should().BeEmpty();

    [Fact]
    public void Every_row_can_be_found_by_its_own_label()
    {
        foreach (var row in SettingsCatalogue.Rows) Find(row.Label).Should().Contain(row.Id, row.Label);
    }
}
