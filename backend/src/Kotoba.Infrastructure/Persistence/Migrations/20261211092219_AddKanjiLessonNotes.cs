using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kotoba.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddKanjiLessonNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "user_kanji_lesson_notes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kanji_lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    body = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_kanji_lesson_notes", x => x.id);
                    table.CheckConstraint("ck_user_kanji_lesson_notes_body", "length(body) <= 10000");
                    table.ForeignKey(
                        name: "FK_user_kanji_lesson_notes_kanji_lessons_kanji_lesson_id",
                        column: x => x.kanji_lesson_id,
                        principalTable: "kanji_lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_user_kanji_lesson_notes_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_user_kanji_lesson_notes_kanji_lesson_id",
                table: "user_kanji_lesson_notes",
                column: "kanji_lesson_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_kanji_lesson_notes_user_id_kanji_lesson_id",
                table: "user_kanji_lesson_notes",
                columns: new[] { "user_id", "kanji_lesson_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "user_kanji_lesson_notes");
        }
    }
}
