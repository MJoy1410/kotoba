using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kotoba.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLessonContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "grammar_points",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    pattern = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    explanation_vi = table.Column<string>(type: "character varying(12000)", maxLength: 12000, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_grammar_points", x => x.id);
                    table.CheckConstraint("ck_grammar_order", "sort_order BETWEEN 0 AND 1000000");
                    table.ForeignKey(
                        name: "FK_grammar_points_lessons_lesson_id",
                        column: x => x.lesson_id,
                        principalTable: "lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vocabulary_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    surface = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    reading = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    meaning_vi = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    part_of_speech = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    jlpt_level = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    usage_note = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    archived_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vocabulary_entries", x => x.id);
                    table.CheckConstraint("ck_vocabulary_level", "jlpt_level IN ('N5', 'N4')");
                    table.CheckConstraint("ck_vocabulary_required", "length(btrim(surface)) > 0 AND length(btrim(reading)) > 0 AND length(btrim(meaning_vi)) > 0 AND length(btrim(part_of_speech)) > 0");
                });

            migrationBuilder.CreateTable(
                name: "grammar_examples",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    grammar_point_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sentence_ja = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    reading = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    translation_vi = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_grammar_examples", x => x.id);
                    table.CheckConstraint("ck_grammar_example_order", "sort_order BETWEEN 0 AND 1000000");
                    table.ForeignKey(
                        name: "FK_grammar_examples_grammar_points_grammar_point_id",
                        column: x => x.grammar_point_id,
                        principalTable: "grammar_points",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "lesson_vocabulary",
                columns: table => new
                {
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vocabulary_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lesson_vocabulary", x => new { x.lesson_id, x.vocabulary_id });
                    table.CheckConstraint("ck_lesson_vocabulary_order", "sort_order BETWEEN 0 AND 1000000");
                    table.ForeignKey(
                        name: "FK_lesson_vocabulary_lessons_lesson_id",
                        column: x => x.lesson_id,
                        principalTable: "lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lesson_vocabulary_vocabulary_entries_vocabulary_id",
                        column: x => x.vocabulary_id,
                        principalTable: "vocabulary_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vocabulary_examples",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vocabulary_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sentence_ja = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    reading = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    translation_vi = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vocabulary_examples", x => x.id);
                    table.CheckConstraint("ck_vocabulary_example_order", "sort_order BETWEEN 0 AND 1000000");
                    table.ForeignKey(
                        name: "FK_vocabulary_examples_vocabulary_entries_vocabulary_id",
                        column: x => x.vocabulary_id,
                        principalTable: "vocabulary_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "example_annotations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vocabulary_example_id = table.Column<Guid>(type: "uuid", nullable: true),
                    grammar_example_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    reading = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    vocabulary_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_example_annotations", x => x.id);
                    table.CheckConstraint("ck_annotation_order", "sort_order BETWEEN 0 AND 199");
                    table.CheckConstraint("ck_annotation_owner", "(vocabulary_example_id IS NOT NULL)::int + (grammar_example_id IS NOT NULL)::int = 1");
                    table.CheckConstraint("ck_annotation_text", "length(text) > 0");
                    table.ForeignKey(
                        name: "FK_example_annotations_grammar_examples_grammar_example_id",
                        column: x => x.grammar_example_id,
                        principalTable: "grammar_examples",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_example_annotations_vocabulary_entries_vocabulary_id",
                        column: x => x.vocabulary_id,
                        principalTable: "vocabulary_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_example_annotations_vocabulary_examples_vocabulary_example_~",
                        column: x => x.vocabulary_example_id,
                        principalTable: "vocabulary_examples",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_example_annotations_vocabulary_id",
                table: "example_annotations",
                column: "vocabulary_id");

            migrationBuilder.CreateIndex(
                name: "ux_annotation_grammar_order",
                table: "example_annotations",
                columns: new[] { "grammar_example_id", "sort_order" },
                unique: true,
                filter: "grammar_example_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_annotation_vocabulary_order",
                table: "example_annotations",
                columns: new[] { "vocabulary_example_id", "sort_order" },
                unique: true,
                filter: "vocabulary_example_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_grammar_examples_order",
                table: "grammar_examples",
                columns: new[] { "grammar_point_id", "sort_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_grammar_points_order",
                table: "grammar_points",
                columns: new[] { "lesson_id", "sort_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_lesson_vocabulary_entry",
                table: "lesson_vocabulary",
                column: "vocabulary_id");

            migrationBuilder.CreateIndex(
                name: "ux_lesson_vocabulary_order",
                table: "lesson_vocabulary",
                columns: new[] { "lesson_id", "sort_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vocabulary_level_pos",
                table: "vocabulary_entries",
                columns: new[] { "jlpt_level", "part_of_speech" });

            migrationBuilder.CreateIndex(
                name: "ix_vocabulary_surface_reading",
                table: "vocabulary_entries",
                columns: new[] { "surface", "reading" });

            migrationBuilder.CreateIndex(
                name: "ux_vocabulary_examples_order",
                table: "vocabulary_examples",
                columns: new[] { "vocabulary_id", "sort_order" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "example_annotations");

            migrationBuilder.DropTable(
                name: "lesson_vocabulary");

            migrationBuilder.DropTable(
                name: "grammar_examples");

            migrationBuilder.DropTable(
                name: "vocabulary_examples");

            migrationBuilder.DropTable(
                name: "grammar_points");

            migrationBuilder.DropTable(
                name: "vocabulary_entries");
        }
    }
}
