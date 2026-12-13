using Kotoba.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Infrastructure.Persistence;

public class KotobaDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public KotobaDbContext(DbContextOptions<KotobaDbContext> options) : base(options)
    {
    }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Kotoba.Domain.Curriculum.Course> Courses => Set<Kotoba.Domain.Curriculum.Course>();
    public DbSet<Kotoba.Domain.Curriculum.Lesson> Lessons => Set<Kotoba.Domain.Curriculum.Lesson>();
    public DbSet<Kotoba.Domain.Curriculum.VocabularyEntry> VocabularyEntries => Set<Kotoba.Domain.Curriculum.VocabularyEntry>();
    public DbSet<Kotoba.Domain.Curriculum.VocabularyExample> VocabularyExamples => Set<Kotoba.Domain.Curriculum.VocabularyExample>();
    public DbSet<Kotoba.Domain.Curriculum.LessonVocabulary> LessonVocabulary => Set<Kotoba.Domain.Curriculum.LessonVocabulary>();
    public DbSet<Kotoba.Domain.Curriculum.GrammarPoint> GrammarPoints => Set<Kotoba.Domain.Curriculum.GrammarPoint>();
    public DbSet<Kotoba.Domain.Curriculum.GrammarExample> GrammarExamples => Set<Kotoba.Domain.Curriculum.GrammarExample>();
    public DbSet<Kotoba.Domain.Curriculum.ExampleAnnotation> ExampleAnnotations => Set<Kotoba.Domain.Curriculum.ExampleAnnotation>();

    public DbSet<Kotoba.Domain.Kanji.KanjiCharacter> KanjiCharacters => Set<Kotoba.Domain.Kanji.KanjiCharacter>();
    public DbSet<Kotoba.Domain.Kanji.KanjiLesson> KanjiLessons => Set<Kotoba.Domain.Kanji.KanjiLesson>();
    public DbSet<Kotoba.Domain.Kanji.VocabularyKanji> VocabularyKanji => Set<Kotoba.Domain.Kanji.VocabularyKanji>();
    public DbSet<Kotoba.Domain.Kanji.KanjiLessonItem> KanjiLessonItems => Set<Kotoba.Domain.Kanji.KanjiLessonItem>();
    public DbSet<Kotoba.Domain.Kanji.KanjiLessonVocabulary> KanjiLessonVocabulary => Set<Kotoba.Domain.Kanji.KanjiLessonVocabulary>();
    public DbSet<Kotoba.Domain.Kanji.KanjiLessonExample> KanjiLessonExamples => Set<Kotoba.Domain.Kanji.KanjiLessonExample>();

    public DbSet<Kotoba.Domain.Media.MediaAsset> MediaAssets => Set<Kotoba.Domain.Media.MediaAsset>();
    public DbSet<Kotoba.Domain.Media.DocumentAttachment> DocumentAttachments => Set<Kotoba.Domain.Media.DocumentAttachment>();
    public DbSet<Kotoba.Domain.Media.LessonAudioTrack> LessonAudioTracks => Set<Kotoba.Domain.Media.LessonAudioTrack>();

    public DbSet<Kotoba.Domain.Learning.UserLessonProgress> UserLessonProgress => Set<Kotoba.Domain.Learning.UserLessonProgress>();
    public DbSet<Kotoba.Domain.Learning.UserKanjiLessonProgress> UserKanjiLessonProgress => Set<Kotoba.Domain.Learning.UserKanjiLessonProgress>();
    public DbSet<Kotoba.Domain.Learning.UserLessonNote> UserLessonNotes => Set<Kotoba.Domain.Learning.UserLessonNote>();
    public DbSet<Kotoba.Domain.Learning.UserKanjiLessonNote> UserKanjiLessonNotes => Set<Kotoba.Domain.Learning.UserKanjiLessonNote>();

    public DbSet<Kotoba.Domain.Ai.AiProviderKey> AiProviderKeys => Set<Kotoba.Domain.Ai.AiProviderKey>();
    public DbSet<Kotoba.Domain.Ai.AiSession> AiSessions => Set<Kotoba.Domain.Ai.AiSession>();
    public DbSet<Kotoba.Domain.Ai.AiMessage> AiMessages => Set<Kotoba.Domain.Ai.AiMessage>();
    public DbSet<Kotoba.Domain.Ai.AiRequestLog> AiRequests => Set<Kotoba.Domain.Ai.AiRequestLog>();
    public DbSet<Kotoba.Domain.Ai.AiKnowledgeDocument> AiKnowledgeDocuments => Set<Kotoba.Domain.Ai.AiKnowledgeDocument>();
    public DbSet<Kotoba.Domain.Ai.AiKnowledgeChunk> AiKnowledgeChunks => Set<Kotoba.Domain.Ai.AiKnowledgeChunk>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Ignore<IdentityUserClaim<Guid>>();
        modelBuilder.Ignore<IdentityUserPasskey<Guid>>();

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KotobaDbContext).Assembly);
    }
}
