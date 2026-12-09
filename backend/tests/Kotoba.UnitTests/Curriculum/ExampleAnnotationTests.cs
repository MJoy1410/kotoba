using Kotoba.Application.Curriculum;

namespace Kotoba.UnitTests.Curriculum;

public sealed class ExampleAnnotationTests
{
    [Fact]
    public void SourceExampleKeepsWholeWordsAndKanaLookup()
    {
        var example = new ExampleInput("私は会社員です。", "わたしはかいしゃいんです。", "Tôi là nhân viên công ty.", 0,
            [new("私", "わたし", Guid.NewGuid()), new("は"), new("会社員", "かいしゃいん"), new("です。")]);
        Assert.True(LessonContentUseCases.ValidExample(example));
        Assert.True(LessonContentUseCases.ValidExample(new("あなたです。", "あなたです。", "Là bạn.", 0, [new("あなた", VocabularyId: Guid.NewGuid()), new("です。")] )));
    }
    [Fact]
    public void MissingAnnotationIsValidFallbackAndUnicodeIsNotReindexed()
    {
        Assert.True(LessonContentUseCases.ValidExample(new("私は会社員です。", "わたしはかいしゃいんです。", "Tôi là nhân viên công ty.", 0)));
        Assert.True(LessonContentUseCases.ValidExample(new("𠮷か\u3099。", "よしが。", "Ví dụ Unicode.", 0, [new("𠮷", "よし"), new("か\u3099。")] )));
    }
    [Theory]
    [InlineData("会社員は私です。", "私", "は会社員です。")]
    [InlineData("私は会社員です。", "私", "は会社員です")]
    [InlineData("私は会社員です。", "", "私は会社員です。")]
    public void ChangedSentenceOrEmptySegmentIsRejected(string sentence, string first, string rest)
        => Assert.False(LessonContentUseCases.ValidExample(new(sentence, "わたしはかいしゃいんです。", "Tôi là nhân viên công ty.", 0, [new(first), new(rest)])));
    [Fact]
    public void InvalidOrUnboundedNestedDataIsRejected()
    {
        Assert.False(LessonContentUseCases.ValidExample(new("私", "わたし", "Tôi", -1)));
        Assert.False(LessonContentUseCases.ValidExample(new("私", "", "Tôi", 0)));
        Assert.False(LessonContentUseCases.ValidExample(new("私", "わたし", "Tôi", 0, [new("私", " ")])));
        Assert.False(LessonContentUseCases.ValidExample(new("私", "わたし", "Tôi", 0, [new("私", VocabularyId: Guid.Empty)])));
        Assert.False(LessonContentUseCases.ValidExample(new(new string('私', 201), "わたし", "Tôi", 0, Enumerable.Repeat(new SegmentInput("私"), 201).ToArray())));
    }
}
