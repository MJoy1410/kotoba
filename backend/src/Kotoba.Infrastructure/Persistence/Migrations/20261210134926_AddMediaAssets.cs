using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kotoba.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMediaAssets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "media_assets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    storage_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    original_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    content_type = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    byte_size = table.Column<long>(type: "bigint", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    duration_seconds = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    page_count = table.Column<int>(type: "integer", nullable: true),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    archived_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_media_assets", x => x.id);
                    table.CheckConstraint("ck_media_kind", "kind IN ('Pdf','Audio','ImportFile')");
                    table.CheckConstraint("ck_media_size", "byte_size > 0 AND byte_size <= 52428800");
                    table.ForeignKey(
                        name: "FK_media_assets_users_uploaded_by",
                        column: x => x.uploaded_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "document_attachments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kanji_lesson_id = table.Column<Guid>(type: "uuid", nullable: true),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    page_start = table.Column<int>(type: "integer", nullable: true),
                    page_end = table.Column<int>(type: "integer", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_document_attachments", x => x.id);
                    table.CheckConstraint("ck_document_order", "sort_order BETWEEN 0 AND 1000000");
                    table.CheckConstraint("ck_document_owner", "(lesson_id IS NOT NULL)::int + (kanji_lesson_id IS NOT NULL)::int = 1");
                    table.CheckConstraint("ck_document_pages", "(page_start IS NULL AND page_end IS NULL) OR (page_start IS NOT NULL AND page_end IS NOT NULL AND page_start >= 1 AND page_end >= page_start)");
                    table.ForeignKey(
                        name: "FK_document_attachments_kanji_lessons_kanji_lesson_id",
                        column: x => x.kanji_lesson_id,
                        principalTable: "kanji_lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_document_attachments_lessons_lesson_id",
                        column: x => x.lesson_id,
                        principalTable: "lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_document_attachments_media_assets_asset_id",
                        column: x => x.asset_id,
                        principalTable: "media_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "lesson_audio_tracks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    transcript_ja = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                    translation_vi = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lesson_audio_tracks", x => x.id);
                    table.CheckConstraint("ck_audio_order", "sort_order BETWEEN 0 AND 1000000");
                    table.ForeignKey(
                        name: "FK_lesson_audio_tracks_lessons_lesson_id",
                        column: x => x.lesson_id,
                        principalTable: "lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lesson_audio_tracks_media_assets_asset_id",
                        column: x => x.asset_id,
                        principalTable: "media_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_document_attachments_asset_id",
                table: "document_attachments",
                column: "asset_id");

            migrationBuilder.CreateIndex(
                name: "IX_document_attachments_kanji_lesson_id_sort_order",
                table: "document_attachments",
                columns: new[] { "kanji_lesson_id", "sort_order" },
                unique: true,
                filter: "kanji_lesson_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_document_attachments_lesson_id_sort_order",
                table: "document_attachments",
                columns: new[] { "lesson_id", "sort_order" },
                unique: true,
                filter: "lesson_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_lesson_audio_tracks_asset_id",
                table: "lesson_audio_tracks",
                column: "asset_id");

            migrationBuilder.CreateIndex(
                name: "IX_lesson_audio_tracks_lesson_id_sort_order",
                table: "lesson_audio_tracks",
                columns: new[] { "lesson_id", "sort_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_media_assets_storage_key",
                table: "media_assets",
                column: "storage_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_media_assets_uploaded_by",
                table: "media_assets",
                column: "uploaded_by");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "document_attachments");

            migrationBuilder.DropTable(
                name: "lesson_audio_tracks");

            migrationBuilder.DropTable(
                name: "media_assets");
        }
    }
}
