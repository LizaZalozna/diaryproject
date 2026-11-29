using Diary.Core.Notes;

namespace Diary.Tests;

public class NoteSearchTests
{
    private static readonly Note[] Notes =
    [
        new(1, "u1", "Конспект лекції", "Тема: тестування", "Study", AccessLevel.Private, new DateTime(2026, 11, 1)),
        new(2, "u1", "Похід у гори", "Фото з Карпат", "Personal", AccessLevel.Public, new DateTime(2026, 11, 3)),
        new(3, "u1", "План проєкту", "Діаграма компонентів", "Study", AccessLevel.Group, new DateTime(2026, 11, 2)),
    ];

    [Theory]
    [InlineData("конспект", new long[] { 1 })]   // інший регістр (SCRUM-38)
    [InlineData("КАРПАТ", new long[] { 2 })]     // пошук у тексті
    [InlineData("  план  ", new long[] { 3 })]   // пробіли по краях
    [InlineData("немає такого", new long[0])]
    public void Filter_ByQuery_MatchesTitleOrTextIgnoringCase(string query, long[] expectedIds)
    {
        var result = NoteSearch.Filter(Notes, query, access: null, category: null);

        Assert.Equal(expectedIds, result.Select(n => n.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Filter_EmptyQuery_ReturnsAllNewestFirst(string? query)
    {
        var result = NoteSearch.Filter(Notes, query, access: null, category: null);

        Assert.Equal(new long[] { 2, 3, 1 }, result.Select(n => n.Id));
    }

    [Theory]
    [InlineData(AccessLevel.Private, new long[] { 1 })]
    [InlineData(AccessLevel.Public, new long[] { 2 })]
    [InlineData(AccessLevel.Group, new long[] { 3 })]
    public void Filter_ByAccess_ReturnsOnlyThatAccessLevel(AccessLevel access, long[] expectedIds)
    {
        var result = NoteSearch.Filter(Notes, null, access, category: null);

        Assert.Equal(expectedIds, result.Select(n => n.Id));
    }

    [Fact]
    public void Filter_ByCategoryAndQuery_CombinesConditions()
    {
        var result = NoteSearch.Filter(Notes, "діаграма", access: null, category: "study");

        var note = Assert.Single(result);
        Assert.Equal(3, note.Id);
    }
}
