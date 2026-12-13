using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kotoba.Infrastructure.Persistence.Migrations
{
    /// <summary>Allows courses, vocabulary and kanji to use every JLPT level (N5 to N1).</summary>
    [DbContext(typeof(KotobaDbContext))]
    [Migration("20261213090000_ExpandJlptLevels")]
    public partial class ExpandJlptLevels : Migration
    {
        private const string AllLevels = "jlpt_level IN ('N5', 'N4', 'N3', 'N2', 'N1')";
        private const string LegacyLevels = "jlpt_level IN ('N5', 'N4')";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            Replace(migrationBuilder, "courses", "ck_courses_level", AllLevels);
            Replace(migrationBuilder, "vocabulary_entries", "ck_vocabulary_level", AllLevels);
            Replace(migrationBuilder, "kanji_characters", "ck_kanji_level", AllLevels);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rolling back fails while N3-N1 rows exist; archive or delete them first.
            Replace(migrationBuilder, "courses", "ck_courses_level", LegacyLevels);
            Replace(migrationBuilder, "vocabulary_entries", "ck_vocabulary_level", LegacyLevels);
            Replace(migrationBuilder, "kanji_characters", "ck_kanji_level", LegacyLevels);
        }

        private static void Replace(MigrationBuilder migrationBuilder, string table, string name, string sql)
        {
            migrationBuilder.DropCheckConstraint(name: name, table: table);
            migrationBuilder.AddCheckConstraint(name: name, table: table, sql: sql);
        }
    }
}
