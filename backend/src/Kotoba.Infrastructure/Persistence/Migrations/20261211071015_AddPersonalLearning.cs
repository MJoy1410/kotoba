using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kotoba.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalLearning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "user_kanji_lesson_progress",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kanji_lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_studied_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_kanji_lesson_progress", x => x.id);
                    table.CheckConstraint("ck_user_kanji_lesson_progress_dates", "last_studied_at >= started_at AND (completed_at IS NULL OR completed_at >= started_at)");
                    table.ForeignKey(
                        name: "FK_user_kanji_lesson_progress_kanji_lessons_kanji_lesson_id",
                        column: x => x.kanji_lesson_id,
                        principalTable: "kanji_lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_user_kanji_lesson_progress_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_lesson_notes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    body = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_lesson_notes", x => x.id);
                    table.CheckConstraint("ck_user_lesson_notes_body", "length(body) <= 10000");
                    table.ForeignKey(
                        name: "FK_user_lesson_notes_lessons_lesson_id",
                        column: x => x.lesson_id,
                        principalTable: "lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_user_lesson_notes_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_lesson_progress",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_studied_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_section = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_lesson_progress", x => x.id);
                    table.CheckConstraint("ck_user_lesson_progress_dates", "last_studied_at >= started_at AND (completed_at IS NULL OR completed_at >= started_at)");
                    table.CheckConstraint("ck_user_lesson_progress_section", "last_section IS NULL OR last_section IN ('words', 'grammar', 'media')");
                    table.ForeignKey(
                        name: "FK_user_lesson_progress_lessons_lesson_id",
                        column: x => x.lesson_id,
                        principalTable: "lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_user_lesson_progress_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_user_kanji_lesson_progress_kanji_lesson_id",
                table: "user_kanji_lesson_progress",
                column: "kanji_lesson_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_kanji_lesson_progress_user_id_kanji_lesson_id",
                table: "user_kanji_lesson_progress",
                columns: new[] { "user_id", "kanji_lesson_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_kanji_lesson_progress_user_id_last_studied_at",
                table: "user_kanji_lesson_progress",
                columns: new[] { "user_id", "last_studied_at" });

            migrationBuilder.CreateIndex(
                name: "IX_user_lesson_notes_lesson_id",
                table: "user_lesson_notes",
                column: "lesson_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_lesson_notes_user_id_lesson_id",
                table: "user_lesson_notes",
                columns: new[] { "user_id", "lesson_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_lesson_progress_lesson_id",
                table: "user_lesson_progress",
                column: "lesson_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_lesson_progress_user_id_last_studied_at",
                table: "user_lesson_progress",
                columns: new[] { "user_id", "last_studied_at" });

            migrationBuilder.CreateIndex(
                name: "IX_user_lesson_progress_user_id_lesson_id",
                table: "user_lesson_progress",
                columns: new[] { "user_id", "lesson_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "user_kanji_lesson_progress");

            migrationBuilder.DropTable(
                name: "user_lesson_notes");

            migrationBuilder.DropTable(
                name: "user_lesson_progress");
        }
    }
}
