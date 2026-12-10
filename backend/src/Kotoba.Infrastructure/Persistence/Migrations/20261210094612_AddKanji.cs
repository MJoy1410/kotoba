using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kotoba.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddKanji : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "kanji_characters",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    character = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    han_viet = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    meaning_vi = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    on_readings = table.Column<string[]>(type: "text[]", nullable: false),
                    kun_readings = table.Column<string[]>(type: "text[]", nullable: false),
                    stroke_count = table.Column<int>(type: "integer", nullable: true),
                    mnemonic = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    jlpt_level = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    archived_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_kanji_characters", x => x.id);
                    table.CheckConstraint("ck_kanji_character", "char_length(character) = 1");
                    table.CheckConstraint("ck_kanji_level", "jlpt_level IN ('N5', 'N4')");
                    table.CheckConstraint("ck_kanji_readings", "cardinality(on_readings) <= 20 AND cardinality(kun_readings) <= 20");
                    table.CheckConstraint("ck_kanji_strokes", "stroke_count IS NULL OR stroke_count BETWEEN 1 AND 64");
                    table.CheckConstraint("ck_kanji_text", "length(btrim(han_viet)) > 0 AND length(btrim(meaning_vi)) > 0");
                });

            migrationBuilder.CreateTable(
                name: "kanji_lessons",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    published_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    archived_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_kanji_lessons", x => x.id);
                    table.CheckConstraint("ck_kanji_lessons_order", "sort_order BETWEEN 0 AND 1000000");
                    table.CheckConstraint("ck_kanji_lessons_publication", "status <> 'Published' OR published_at IS NOT NULL");
                    table.CheckConstraint("ck_kanji_lessons_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
                    table.CheckConstraint("ck_kanji_lessons_status", "status IN ('Draft', 'Published')");
                    table.CheckConstraint("ck_kanji_lessons_title", "length(btrim(title)) > 0");
                    table.ForeignKey(
                        name: "FK_kanji_lessons_courses_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vocabulary_kanji",
                columns: table => new
                {
                    vocabulary_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kanji_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vocabulary_kanji", x => new { x.vocabulary_id, x.kanji_id });
                    table.ForeignKey(
                        name: "FK_vocabulary_kanji_kanji_characters_kanji_id",
                        column: x => x.kanji_id,
                        principalTable: "kanji_characters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_vocabulary_kanji_vocabulary_entries_vocabulary_id",
                        column: x => x.vocabulary_id,
                        principalTable: "vocabulary_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "kanji_lesson_items",
                columns: table => new
                {
                    kanji_lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kanji_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_kanji_lesson_items", x => new { x.kanji_lesson_id, x.kanji_id });
                    table.CheckConstraint("ck_kanji_lesson_items_order", "sort_order BETWEEN 0 AND 1000000");
                    table.ForeignKey(
                        name: "FK_kanji_lesson_items_kanji_characters_kanji_id",
                        column: x => x.kanji_id,
                        principalTable: "kanji_characters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_kanji_lesson_items_kanji_lessons_kanji_lesson_id",
                        column: x => x.kanji_lesson_id,
                        principalTable: "kanji_lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_kanji_characters_character",
                table: "kanji_characters",
                column: "character",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_kanji_lesson_items_kanji_id",
                table: "kanji_lesson_items",
                column: "kanji_id");

            migrationBuilder.CreateIndex(
                name: "ux_kanji_lesson_items_order",
                table: "kanji_lesson_items",
                columns: new[] { "kanji_lesson_id", "sort_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_kanji_lessons_course_id_status_sort_order",
                table: "kanji_lessons",
                columns: new[] { "course_id", "status", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ux_kanji_lessons_course_slug",
                table: "kanji_lessons",
                columns: new[] { "course_id", "slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_vocabulary_kanji_kanji_id",
                table: "vocabulary_kanji",
                column: "kanji_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "kanji_lesson_items");

            migrationBuilder.DropTable(
                name: "vocabulary_kanji");

            migrationBuilder.DropTable(
                name: "kanji_lessons");

            migrationBuilder.DropTable(
                name: "kanji_characters");
        }
    }
}
