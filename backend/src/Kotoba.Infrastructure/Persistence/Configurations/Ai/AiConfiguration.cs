using Kotoba.Domain.Ai;
using Kotoba.Domain.Curriculum;
using Kotoba.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kotoba.Infrastructure.Persistence.Configurations.Ai;

public sealed class AiProviderKeyConfiguration : IEntityTypeConfiguration<AiProviderKey>
{
    public void Configure(EntityTypeBuilder<AiProviderKey> b)
    {
        b.ToTable("ai_provider_keys", t =>
        {
            t.HasCheckConstraint("ck_ai_keys_provider", "provider IN ('Gemini', 'Ollama', 'OpenAiCompatible')");
            t.HasCheckConstraint("ck_ai_keys_label", "length(btrim(label)) > 0");
            t.HasCheckConstraint("ck_ai_keys_fingerprint", "length(fingerprint) = 64");
            t.HasCheckConstraint("ck_ai_keys_base_url", "base_url IS NULL OR base_url LIKE 'http%'");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.Provider).HasColumnName("provider").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Label).HasColumnName("label").HasMaxLength(60).IsRequired();
        b.Property(x => x.CipherText).HasColumnName("cipher_text").HasMaxLength(4000).IsRequired();
        b.Property(x => x.Nonce).HasColumnName("nonce").HasMaxLength(64).IsRequired();
        b.Property(x => x.Tag).HasColumnName("tag").HasMaxLength(64).IsRequired();
        b.Property(x => x.Fingerprint).HasColumnName("fingerprint").HasMaxLength(64).IsRequired();
        b.Property(x => x.Hint).HasColumnName("hint").HasMaxLength(8).IsRequired();
        b.Property(x => x.Model).HasColumnName("model").HasMaxLength(120).IsRequired();
        b.Property(x => x.BaseUrl).HasColumnName("base_url").HasMaxLength(300);
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.LastUsedAt).HasColumnName("last_used_at");
        b.Property(x => x.RevokedAt).HasColumnName("revoked_at");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => new { x.UserId, x.Fingerprint }).IsUnique().HasDatabaseName("ux_ai_keys_fingerprint");
        b.HasIndex(x => new { x.UserId, x.RevokedAt }).HasDatabaseName("ix_ai_keys_user_revoked");
        // Cascade on purpose: key material must never outlive the account that owns it.
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AiSessionConfiguration : IEntityTypeConfiguration<AiSession>
{
    public void Configure(EntityTypeBuilder<AiSession> b)
    {
        b.ToTable("ai_sessions", t =>
        {
            t.HasCheckConstraint("ck_ai_sessions_kind", "kind IN ('Correction', 'LessonQa', 'Conversation', 'Kaiwa')");
            t.HasCheckConstraint("ck_ai_sessions_level", "jlpt_level IS NULL OR jlpt_level IN ('N5', 'N4', 'N3', 'N2', 'N1')");
            t.HasCheckConstraint("ck_ai_sessions_turns", "turn_count BETWEEN 0 AND 200");
            t.HasCheckConstraint("ck_ai_sessions_closed", "closed_at IS NULL OR closed_at >= created_at");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Topic).HasColumnName("topic").HasMaxLength(120);
        b.Property(x => x.JlptLevel).HasColumnName("jlpt_level").HasMaxLength(2);
        b.Property(x => x.LessonId).HasColumnName("lesson_id");
        b.Property(x => x.Voice).HasColumnName("voice");
        b.Property(x => x.TurnCount).HasColumnName("turn_count");
        b.Property(x => x.FeedbackJson).HasColumnName("feedback_json").HasMaxLength(8000);
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.Property(x => x.ClosedAt).HasColumnName("closed_at");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => new { x.UserId, x.CreatedAt }).IsDescending(false, true).HasDatabaseName("ix_ai_sessions_user_created");
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AiMessageConfiguration : IEntityTypeConfiguration<AiMessage>
{
    public void Configure(EntityTypeBuilder<AiMessage> b)
    {
        b.ToTable("ai_messages", t =>
        {
            t.HasCheckConstraint("ck_ai_messages_role", "role IN ('User', 'Assistant')");
            t.HasCheckConstraint("ck_ai_messages_provider", "provider IS NULL OR provider IN ('Gemini', 'Ollama', 'OpenAiCompatible')");
            t.HasCheckConstraint("ck_ai_messages_content", "length(btrim(content)) > 0");
            t.HasCheckConstraint("ck_ai_messages_order", "sort_order BETWEEN 0 AND 1000");
            t.HasCheckConstraint("ck_ai_messages_latency", "latency_ms IS NULL OR latency_ms BETWEEN 0 AND 600000");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.SessionId).HasColumnName("session_id");
        b.Property(x => x.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Content).HasColumnName("content").HasMaxLength(8000).IsRequired();
        b.Property(x => x.StructuredJson).HasColumnName("structured_json").HasMaxLength(12000);
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.Provider).HasColumnName("provider").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Model).HasColumnName("model").HasMaxLength(120);
        b.Property(x => x.LatencyMs).HasColumnName("latency_ms");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.HasIndex(x => new { x.SessionId, x.SortOrder }).IsUnique().HasDatabaseName("ux_ai_messages_order");
        b.HasOne<AiSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AiRequestLogConfiguration : IEntityTypeConfiguration<AiRequestLog>
{
    public void Configure(EntityTypeBuilder<AiRequestLog> b)
    {
        b.ToTable("ai_requests", t =>
        {
            t.HasCheckConstraint("ck_ai_requests_kind", "kind IN ('Correction', 'LessonQa', 'Conversation', 'Kaiwa')");
            t.HasCheckConstraint("ck_ai_requests_provider", "provider IN ('Gemini', 'Ollama', 'OpenAiCompatible')");
            t.HasCheckConstraint("ck_ai_requests_status", "status IN ('Succeeded', 'Failed', 'Rejected')");
            t.HasCheckConstraint("ck_ai_requests_latency", "latency_ms >= 0");
            t.HasCheckConstraint("ck_ai_requests_tokens", "(input_tokens IS NULL OR input_tokens >= 0) AND (output_tokens IS NULL OR output_tokens >= 0)");
            t.HasCheckConstraint("ck_ai_requests_client", "length(btrim(client_request_id)) > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.SessionId).HasColumnName("session_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Provider).HasColumnName("provider").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Model).HasColumnName("model").HasMaxLength(120).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ErrorCode).HasColumnName("error_code").HasMaxLength(60);
        b.Property(x => x.LatencyMs).HasColumnName("latency_ms");
        b.Property(x => x.InputTokens).HasColumnName("input_tokens");
        b.Property(x => x.OutputTokens).HasColumnName("output_tokens");
        b.Property(x => x.ClientRequestId).HasColumnName("client_request_id").HasMaxLength(64).IsRequired();
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        // Idempotency guard: one record per caller supplied request id.
        b.HasIndex(x => new { x.UserId, x.ClientRequestId }).IsUnique().HasDatabaseName("ux_ai_requests_client");
        b.HasIndex(x => new { x.UserId, x.CreatedAt }).HasDatabaseName("ix_ai_requests_user_created");
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        // The log outlives the session it belonged to, so the link is cleared instead of deleted.
        b.HasOne<AiSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class AiKnowledgeDocumentConfiguration : IEntityTypeConfiguration<AiKnowledgeDocument>
{
    public void Configure(EntityTypeBuilder<AiKnowledgeDocument> b)
    {
        b.ToTable("ai_knowledge_documents", t =>
        {
            t.HasCheckConstraint("ck_ai_knowledge_status", "status IN ('Draft', 'Published')");
            t.HasCheckConstraint("ck_ai_knowledge_kind", "kind IN ('Grammar', 'Vocabulary', 'Kanji', 'Listening', 'ExamStrategy', 'Other')");
            t.HasCheckConstraint("ck_ai_knowledge_level", "jlpt_level IS NULL OR jlpt_level IN ('N5', 'N4', 'N3', 'N2', 'N1')");
            t.HasCheckConstraint("ck_ai_knowledge_title", "length(btrim(title)) > 0");
            t.HasCheckConstraint("ck_ai_knowledge_archive", "archived_at IS NULL OR status = 'Draft'");
            t.HasCheckConstraint("ck_ai_knowledge_origin", "origin IN ('Manual', 'Resource', 'Web', 'YouTube')");
            t.HasCheckConstraint("ck_ai_knowledge_hash", "content_hash IS NULL OR length(content_hash) = 64");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        b.Property(x => x.Source).HasColumnName("source").HasMaxLength(300);
        b.Property(x => x.Origin).HasColumnName("origin").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.SourceUrl).HasColumnName("source_url").HasMaxLength(1000);
        b.Property(x => x.ContentHash).HasColumnName("content_hash").HasMaxLength(64);
        b.Property(x => x.FetchedAt).HasColumnName("fetched_at");
        b.Property(x => x.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.JlptLevel).HasColumnName("jlpt_level").HasMaxLength(2);
        b.Property(x => x.LessonId).HasColumnName("lesson_id");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x => new { x.Kind, x.JlptLevel }).HasDatabaseName("ix_ai_knowledge_kind_level");
        // Import dedupe: a content hash may exist once; manual documents keep a null hash.
        b.HasIndex(x => x.ContentHash).IsUnique().HasFilter("content_hash IS NOT NULL")
            .HasDatabaseName("ux_ai_knowledge_content_hash");
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AiKnowledgeChunkConfiguration : IEntityTypeConfiguration<AiKnowledgeChunk>
{
    public void Configure(EntityTypeBuilder<AiKnowledgeChunk> b)
    {
        b.ToTable("ai_knowledge_chunks", t =>
        {
            t.HasCheckConstraint("ck_ai_chunks_content", "length(btrim(content)) > 0");
            t.HasCheckConstraint("ck_ai_chunks_ordinal", "ordinal BETWEEN 0 AND 10000");
            t.HasCheckConstraint("ck_ai_chunks_tokens", "token_estimate BETWEEN 0 AND 10000");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.DocumentId).HasColumnName("document_id");
        b.Property(x => x.Ordinal).HasColumnName("ordinal");
        b.Property(x => x.Content).HasColumnName("content").HasMaxLength(4000).IsRequired();
        b.Property(x => x.SearchText).HasColumnName("search_text").HasMaxLength(4000).IsRequired();
        b.Property(x => x.TokenEstimate).HasColumnName("token_estimate");
        b.Property(x => x.Embedding).HasColumnName("embedding").HasColumnType("real[]");
        b.Property(x => x.EmbeddingModel).HasColumnName("embedding_model").HasMaxLength(120);
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.HasIndex(x => new { x.DocumentId, x.Ordinal }).IsUnique().HasDatabaseName("ux_ai_chunks_ordinal");
        b.HasOne<AiKnowledgeDocument>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}
