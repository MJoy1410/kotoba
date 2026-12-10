using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kotoba.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddKanjiLessonContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "kanji_lesson_examples",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kanji_lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kanji_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sentence_ja = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    reading = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    translation_vi = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_kanji_lesson_examples", x => x.id);
                    table.CheckConstraint("ck_kanji_lesson_examples_order", "sort_order BETWEEN 0 AND 1000000");
                    table.CheckConstraint("ck_kanji_lesson_examples_text", "length(btrim(sentence_ja)) > 0 AND length(btrim(reading)) > 0 AND length(btrim(translation_vi)) > 0");
                    table.ForeignKey(
                        name: "FK_kanji_lesson_examples_kanji_lesson_items_kanji_lesson_id_ka~",
                        columns: x => new { x.kanji_lesson_id, x.kanji_id },
                        principalTable: "kanji_lesson_items",
                        principalColumns: new[] { "kanji_lesson_id", "kanji_id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "kanji_lesson_vocabulary",
                columns: table => new
                {
                    kanji_lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kanji_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vocabulary_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_kanji_lesson_vocabulary", x => new { x.kanji_lesson_id, x.kanji_id, x.vocabulary_id });
                    table.CheckConstraint("ck_kanji_lesson_vocabulary_order", "sort_order BETWEEN 0 AND 1000000");
                    table.ForeignKey(
                        name: "FK_kanji_lesson_vocabulary_kanji_lesson_items_kanji_lesson_id_~",
                        columns: x => new { x.kanji_lesson_id, x.kanji_id },
                        principalTable: "kanji_lesson_items",
                        principalColumns: new[] { "kanji_lesson_id", "kanji_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_kanji_lesson_vocabulary_vocabulary_entries_vocabulary_id",
                        column: x => x.vocabulary_id,
                        principalTable: "vocabulary_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_kanji_lesson_examples_order",
                table: "kanji_lesson_examples",
                columns: new[] { "kanji_lesson_id", "kanji_id", "sort_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_kanji_lesson_vocabulary_vocabulary_id",
                table: "kanji_lesson_vocabulary",
                column: "vocabulary_id");

            migrationBuilder.CreateIndex(
                name: "ux_kanji_lesson_vocabulary_order",
                table: "kanji_lesson_vocabulary",
                columns: new[] { "kanji_lesson_id", "kanji_id", "sort_order" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "kanji_lesson_examples");

            migrationBuilder.DropTable(
                name: "kanji_lesson_vocabulary");
        }
    }
}
