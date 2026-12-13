using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kotoba.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiServices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_knowledge_documents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    source = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    jlpt_level = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    archived_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_knowledge_documents", x => x.id);
                    table.CheckConstraint("ck_ai_knowledge_archive", "archived_at IS NULL OR status = 'Draft'");
                    table.CheckConstraint("ck_ai_knowledge_kind", "kind IN ('Grammar', 'Vocabulary', 'Kanji', 'Listening', 'ExamStrategy', 'Other')");
                    table.CheckConstraint("ck_ai_knowledge_level", "jlpt_level IS NULL OR jlpt_level IN ('N5', 'N4', 'N3', 'N2', 'N1')");
                    table.CheckConstraint("ck_ai_knowledge_status", "status IN ('Draft', 'Published')");
                    table.CheckConstraint("ck_ai_knowledge_title", "length(btrim(title)) > 0");
                    table.ForeignKey(
                        name: "FK_ai_knowledge_documents_lessons_lesson_id",
                        column: x => x.lesson_id,
                        principalTable: "lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ai_knowledge_documents_users_created_by",
                        column: x => x.created_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ai_provider_keys",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    label = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    cipher_text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    nonce = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    tag = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    hint = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    model = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    base_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_used_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_provider_keys", x => x.id);
                    table.CheckConstraint("ck_ai_keys_base_url", "base_url IS NULL OR base_url LIKE 'http%'");
                    table.CheckConstraint("ck_ai_keys_fingerprint", "length(fingerprint) = 64");
                    table.CheckConstraint("ck_ai_keys_label", "length(btrim(label)) > 0");
                    table.CheckConstraint("ck_ai_keys_provider", "provider IN ('Gemini', 'Ollama', 'OpenAiCompatible')");
                    table.ForeignKey(
                        name: "FK_ai_provider_keys_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ai_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    topic = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    jlpt_level = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: true),
                    voice = table.Column<bool>(type: "boolean", nullable: false),
                    turn_count = table.Column<int>(type: "integer", nullable: false),
                    feedback_json = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_sessions", x => x.id);
                    table.CheckConstraint("ck_ai_sessions_closed", "closed_at IS NULL OR closed_at >= created_at");
                    table.CheckConstraint("ck_ai_sessions_kind", "kind IN ('Correction', 'LessonQa', 'Conversation', 'Kaiwa')");
                    table.CheckConstraint("ck_ai_sessions_level", "jlpt_level IS NULL OR jlpt_level IN ('N5', 'N4', 'N3', 'N2', 'N1')");
                    table.CheckConstraint("ck_ai_sessions_turns", "turn_count BETWEEN 0 AND 200");
                    table.ForeignKey(
                        name: "FK_ai_sessions_lessons_lesson_id",
                        column: x => x.lesson_id,
                        principalTable: "lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ai_sessions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ai_knowledge_chunks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ordinal = table.Column<int>(type: "integer", nullable: false),
                    content = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    search_text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    token_estimate = table.Column<int>(type: "integer", nullable: false),
                    embedding = table.Column<float[]>(type: "real[]", nullable: true),
                    embedding_model = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_knowledge_chunks", x => x.id);
                    table.CheckConstraint("ck_ai_chunks_content", "length(btrim(content)) > 0");
                    table.CheckConstraint("ck_ai_chunks_ordinal", "ordinal BETWEEN 0 AND 10000");
                    table.CheckConstraint("ck_ai_chunks_tokens", "token_estimate BETWEEN 0 AND 10000");
                    table.ForeignKey(
                        name: "FK_ai_knowledge_chunks_ai_knowledge_documents_document_id",
                        column: x => x.document_id,
                        principalTable: "ai_knowledge_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ai_messages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    content = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    structured_json = table.Column<string>(type: "character varying(12000)", maxLength: 12000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    provider = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    model = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    latency_ms = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_messages", x => x.id);
                    table.CheckConstraint("ck_ai_messages_content", "length(btrim(content)) > 0");
                    table.CheckConstraint("ck_ai_messages_latency", "latency_ms IS NULL OR latency_ms BETWEEN 0 AND 600000");
                    table.CheckConstraint("ck_ai_messages_order", "sort_order BETWEEN 0 AND 1000");
                    table.CheckConstraint("ck_ai_messages_provider", "provider IS NULL OR provider IN ('Gemini', 'Ollama', 'OpenAiCompatible')");
                    table.CheckConstraint("ck_ai_messages_role", "role IN ('User', 'Assistant')");
                    table.ForeignKey(
                        name: "FK_ai_messages_ai_sessions_session_id",
                        column: x => x.session_id,
                        principalTable: "ai_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ai_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    provider = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    model = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    error_code = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    latency_ms = table.Column<int>(type: "integer", nullable: false),
                    input_tokens = table.Column<int>(type: "integer", nullable: true),
                    output_tokens = table.Column<int>(type: "integer", nullable: true),
                    client_request_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_requests", x => x.id);
                    table.CheckConstraint("ck_ai_requests_client", "length(btrim(client_request_id)) > 0");
                    table.CheckConstraint("ck_ai_requests_kind", "kind IN ('Correction', 'LessonQa', 'Conversation', 'Kaiwa')");
                    table.CheckConstraint("ck_ai_requests_latency", "latency_ms >= 0");
                    table.CheckConstraint("ck_ai_requests_provider", "provider IN ('Gemini', 'Ollama', 'OpenAiCompatible')");
                    table.CheckConstraint("ck_ai_requests_status", "status IN ('Succeeded', 'Failed', 'Rejected')");
                    table.CheckConstraint("ck_ai_requests_tokens", "(input_tokens IS NULL OR input_tokens >= 0) AND (output_tokens IS NULL OR output_tokens >= 0)");
                    table.ForeignKey(
                        name: "FK_ai_requests_ai_sessions_session_id",
                        column: x => x.session_id,
                        principalTable: "ai_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ai_requests_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_ai_chunks_ordinal",
                table: "ai_knowledge_chunks",
                columns: new[] { "document_id", "ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ai_knowledge_documents_created_by",
                table: "ai_knowledge_documents",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_ai_knowledge_documents_lesson_id",
                table: "ai_knowledge_documents",
                column: "lesson_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_knowledge_kind_level",
                table: "ai_knowledge_documents",
                columns: new[] { "kind", "jlpt_level" });

            migrationBuilder.CreateIndex(
                name: "ux_ai_messages_order",
                table: "ai_messages",
                columns: new[] { "session_id", "sort_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ai_keys_user_revoked",
                table: "ai_provider_keys",
                columns: new[] { "user_id", "revoked_at" });

            migrationBuilder.CreateIndex(
                name: "ux_ai_keys_fingerprint",
                table: "ai_provider_keys",
                columns: new[] { "user_id", "fingerprint" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ai_requests_session_id",
                table: "ai_requests",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_requests_user_created",
                table: "ai_requests",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ux_ai_requests_client",
                table: "ai_requests",
                columns: new[] { "user_id", "client_request_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ai_sessions_lesson_id",
                table: "ai_sessions",
                column: "lesson_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_sessions_user_created",
                table: "ai_sessions",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_knowledge_chunks");

            migrationBuilder.DropTable(
                name: "ai_messages");

            migrationBuilder.DropTable(
                name: "ai_provider_keys");

            migrationBuilder.DropTable(
                name: "ai_requests");

            migrationBuilder.DropTable(
                name: "ai_knowledge_documents");

            migrationBuilder.DropTable(
                name: "ai_sessions");
        }
    }
}
