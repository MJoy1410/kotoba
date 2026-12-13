using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kotoba.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowAiRequestWithoutProvider : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_ai_requests_provider",
                table: "ai_requests");

            migrationBuilder.AlterColumn<string>(
                name: "provider",
                table: "ai_requests",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AddCheckConstraint(
                name: "ck_ai_requests_provider",
                table: "ai_requests",
                sql: "provider IS NULL OR provider IN ('Gemini', 'Ollama', 'OpenAiCompatible')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_ai_requests_provider",
                table: "ai_requests");

            // The restored constraint has no room for "no provider", and the generated default of an empty
            // string would violate it. Rolling back therefore relabels those audit rows the way the old
            // code did, which is the only value the narrower schema can hold.
            migrationBuilder.Sql("UPDATE ai_requests SET provider = 'Gemini' WHERE provider IS NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "provider",
                table: "ai_requests",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_ai_requests_provider",
                table: "ai_requests",
                sql: "provider IN ('Gemini', 'Ollama', 'OpenAiCompatible')");
        }
    }
}
