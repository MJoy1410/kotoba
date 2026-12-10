using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kotoba.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SplitCourseKinds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "courses",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Japanese");

            migrationBuilder.AddCheckConstraint(
                name: "ck_courses_kind",
                table: "courses",
                sql: "kind IN ('Japanese', 'Kanji')");

            // Preserve lesson identity and shared vocabulary links while separating parent lifecycles.
            migrationBuilder.Sql("""
                LOCK TABLE courses, kanji_lessons IN SHARE ROW EXCLUSIVE MODE;
                DO $split$
                DECLARE
                    source courses%ROWTYPE;
                    target_id uuid;
                    target_slug text;
                    suffix_number integer;
                    has_kanji boolean;
                BEGIN
                    FOR source IN SELECT * FROM courses WHERE kind = 'Japanese' ORDER BY id LOOP
                        target_id := gen_random_uuid();
                        target_slug := rtrim(left('kanji-' || source.slug, 100), '-');
                        suffix_number := 0;
                        WHILE EXISTS (SELECT 1 FROM courses WHERE slug = target_slug) LOOP
                            suffix_number := suffix_number + 1;
                            target_slug := 'kanji-' || replace(source.id::text, '-', '') || '-' || suffix_number;
                        END LOOP;
                        has_kanji := EXISTS (SELECT 1 FROM kanji_lessons WHERE course_id = source.id);
                        INSERT INTO courses (id, slug, title, description, jlpt_level, kind, status, sort_order,
                            published_at, archived_at, created_by, created_at, updated_at, version)
                        VALUES (target_id, target_slug,
                            CASE WHEN source.title = 'Tiếng Nhật ' || source.jlpt_level THEN 'Kanji ' || source.jlpt_level
                                ELSE left('Kanji · ' || source.title, 200) END,
                            'Lộ trình kanji độc lập: chữ, âm đọc và nghĩa.', source.jlpt_level, 'Kanji',
                            CASE WHEN has_kanji THEN source.status ELSE 'Draft' END,
                            LEAST(source.sort_order + 1, 1000000),
                            CASE WHEN has_kanji THEN source.published_at ELSE NULL END,
                            source.archived_at, source.created_by, now(), now(), gen_random_uuid());
                        UPDATE kanji_lessons SET course_id = target_id, updated_at = now(), version = gen_random_uuid()
                            WHERE course_id = source.id;
                        UPDATE courses SET updated_at = now(), version = gen_random_uuid() WHERE id = source.id;
                    END LOOP;
                END $split$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep independent course rows and child FKs; rollback must not merge or discard authored content.
            migrationBuilder.DropCheckConstraint(
                name: "ck_courses_kind",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "courses");
        }
    }
}
