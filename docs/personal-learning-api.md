# Personal learning — KOT-17

All routes require a live bearer session and `learning.use`. Ownership always comes from the JWT; no user ID is accepted. HTTPS/exact Origin is required for PUT. Responses are private/no-store. Only published, unarchived lessons under published, unarchived courses are accessible. Unpublishing retains personal rows; republishing restores access.

| Route | Behavior |
| --- | --- |
| GET `/api/lessons/{id}/personal` | `{ progress: null or Progress, note: null or Note, sections, percent, course }` |
| GET `/api/kanji-lessons/{id}/personal` | Same envelope, with the owner’s Kanji lesson note (extended 2026-12-11) |
| PUT `/api/lessons/{id}/progress` | `{ version: UUID or null, action: "study"/"complete"/"reopen"/"section", lastSection: "words"/"grammar"/"media" or null }` → Progress |
| PUT `/api/kanji-lessons/{id}/progress` | Same; lastSection must be null |
| GET `/api/courses/{id}/personal` | Course summary for either course kind, independent of search/paging |
| PUT `/api/kanji-lessons/{id}/note` | Same NoteInput/NoteView and owner/version gates as Japanese notes |
| PUT `/api/lessons/{id}/note` | `{ version: UUID or null, body: plain text up to 10000 UTF-16 units }` → Note |

Progress: `{ startedAt, lastStudiedAt, lastSection, completedAt, version }`. Note: `{ body, createdAt, updatedAt, version }`. Timestamps are UTC and server generated. Null progress means not started; completedAt null means in progress. Study resumes without clearing completion; reopen explicitly clears it. First mutation must use null version; subsequent mutations must use the last returned version. Empty note text is supported and persisted. Note saving does not mark a lesson complete or create progress.

Each write verifies the current owner/version inside the same transaction as the live permission and publication checks. Stale versions, including competing first creates, return 409 `curriculum.changed`, with no overwrite. 404 hides unavailable lessons, 400 rejects invalid action/section/body, 401/403 enforce authentication/authorization. No automatic mutation retries after ambiguous network failures.

Reader provides explicit start/resume/complete/reopen controls. Japanese progress remembers the selected section when studying; resume opens that section. Notes autosave after 900 ms of inactivity, serialize writes, retain newer edits made during a save, and report pending/saving/saved/failure/conflict. A failed request pauses autosave until the learner retries or reloads the server copy; reload requires confirmation before discarding local edits. Unsaved notes warn on refresh/close and clicked links. Pending text is kept in memory only. No note or progress is persisted in browser storage. Account/lesson changes remount personal state to prevent cross-account display.

Concurrency approach: reuse the curriculum transaction advisory lock and live-user row lock, matching publication mutations. This favors clear correctness for this project's scale; separate per-owner locking requires preserving publication/session race guarantees.

## Verification

- PostgreSQL HTTP: `dotnet test backend/tests/Kotoba.IntegrationTests -c Release --filter FullyQualifiedName~Personal` (run without another process using the same test database).
- Real Chrome + PostgreSQL, two accounts and two tabs: `dotnet test backend/tests/Kotoba.IntegrationTests -c Release --filter FullyQualifiedName~RealPersonalLearningUi`.
- UI failure/delayed response/conflict/resume/accessibility: `npm run test:ui --prefix frontend -- personal-learning.spec.ts`.
- Saved local Postman boundary checks: `postman collection run postman/collections/personal-learning --no-report-events --ssl-extra-ca-certs frontend/.certs/localhost.pem`.
- Migration: `dotnet ef database update --project backend/src/Kotoba.Infrastructure --startup-project backend/src/Kotoba.Api --configuration Release`.

Giải thích khi phỏng vấn: unique index UserId + LessonId ngăn tạo hai dòng cho cùng chủ sở hữu. Unique index không ngăn ghi đè nội dung cũ, nên mỗi lần sửa phải gửi Version đã đọc; backend đổi Version sau khi lưu và trả 409 nếu bản cũ. Note có Version riêng để autosave không xung đột với nút hoàn thành. Backend lấy UserId từ phiên đã xác thực để client không đổi chủ sở hữu bằng request body.

## Course and section percentages (user request, 2026-12-11)

Each published/unarchived lesson has equal weight in its published/unarchived course. Course percent = 100 × sum(lesson fractions) / total currently published lessons (0 for an empty course), rounded to 2 decimals. Full completion count is shown separately. A 25-lesson course gives 4% per full lesson. Partial lessons contribute proportionally, independent of list pagination/search. Never hardcode 25 or count drafts/archived lessons.

Sections have equal weight within a lesson, and appear only when content exists: Japanese words, grammar, reading (attached PDF), listening (attached audio); Kanji characters, compounds, examples, reading (PDF). Empty published lessons use one generic content section so manual completion remains defined. Completion is learner-confirmed, never inferred from merely opening a tab or elapsed playback. Marking the whole lesson complete checks every current section; reopening clears every section. Checking the final section marks the lesson complete; unchecking clears completion. Legacy completed lessons remain fully complete. New content sections in an incomplete lesson change its denominator; a previously completed lesson retains completion per the original v1 rule.

GET personal adds sections [{key,title,completed}], percent and course {courseId,totalLessons,completedLessons,percent}. GET /api/courses/{id}/personal returns the same course summary for either course kind. Existing progress/note fields and progress PUT responses stay compatible. PUT progress additionally accepts action=section with section key and completed boolean (required), using the same version conflict contract. Unknown or unavailable sections return 400 without creating/updating progress. Owner, visibility, Origin and live-session gates remain unchanged. Completed section keys are persisted on each progress row in PostgreSQL, not browser storage.

## Reader layout revision (2026-12-11)

Course percentage and completed/total count are displayed on the course lesson list. Each lesson reader displays one compact lesson progress bar with section chips; it does not repeat the course bar. Japanese personal notes open from a circular pencil button fixed at the bottom right into a small modeless dialog. The dialog can be closed with its close button, the toggle or Escape; focus returns to the toggle. Closing keeps the editor mounted, retaining unsaved edits and autosave/error/conflict behavior. A status dot flags unsaved/failed notes while closed. No API, formula or schema change.

## Kanji notes extension — 2026-12-11

User explicitly requested personal notes for Kanji lessons as well. Add user_kanji_lesson_notes with the same body/timestamps/Version and unique owner+kanji lesson as Japanese notes. GET kanji personal now returns the owner note instead of always null; PUT /api/kanji-lessons/{id}/note accepts the existing NoteInput and returns NoteView. Same 10000 limit, live session/Origin/publication/ownership, no-store and 409 rules; Japanese data and routes unchanged. Both readers use the same floating autosave editor.

## Unified learning navigation and Kanji reader

The sidebar has one Bài học destination listing both course kinds. Existing Kanji deep links remain valid. Kanji course lists reuse LessonMap with the Kanji lesson base path, progress and map/list toggle. Kanji reader shows a single character tab panel with a large glyph, meaning, illustration and On/Kun groups; the kanji query parameter preserves selection across reload/PDF tab switches. Arrow keys/Home/End select character tabs. Floating personal notes are per Kanji lesson, shared across its character tabs.
