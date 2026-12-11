# Kotoba — thiết kế PostgreSQL và EF Core Code First

Trạng thái: thiết kế v1 để review. Nguồn sơ đồ đầy đủ: `kotoba.dbml`. Tài liệu này mô tả cả ràng buộc database và quy tắc ứng dụng; chưa phải migration đã chạy.

Checkpoint 2026-12-09: InitialIdentity đã triển khai 6 bảng Identity + refresh_tokens trên dev và database kiểm chứng. KOT-04 giữ nguyên schema: user_tokens lưu metadata snapshot SecurityStamp với provider Kotoba.SessionStamp, name=familyId dạng N, value=stamp; refresh_tokens chỉ giữ hash SHA-256 và rotation/revocation metadata, không raw token. Login/rotation/logout khóa hàng user trong transaction, family tuyệt đối 7 ngày. Các bảng nghiệp vụ còn lại bên dưới vẫn là thiết kế, chưa migrate.

KOT-06 dùng user_logins đã có cho Google provider/key; Google-only user có PasswordHash null. Liên kết dùng password-confirmed context, đổi stamp/thu hồi phiên và cấp family mới nguyên tử; không migration mới hoặc lưu Google tokens vào DB. Tests đạt với PostgreSQL/provider giả; Google live đã đăng nhập thành công và DB dev có link/Learner/live hashed session đúng. Xem google-oauth.md.

KOT-10 ngày 2026-12-09: migration `20261209162758_AddCurriculum` thêm courses và lessons; đã áp dụng trên DB dev/test. Giữ InitialIdentity, không tạo các bảng vocabulary/grammar/annotation sớm. Description tối đa 4000 và summary tối đa 2000 ký tự, lưu varchar tương ứng; status/level/order/slug/title/publication có CHECK, FK Restrict, Version UUID concurrency và các unique/index theo DBML. Contract/trạng thái xuất bản: [curriculum-api.md](curriculum-api.md).

KOT-11: `20261209170710_AddLessonContent` thêm vocabulary_entries, vocabulary_examples, lesson_vocabulary, grammar_points, grammar_examples và example_annotations; đã áp dụng dev/test. Annotation là các đoạn text/cách đọc/FK vocabulary, đúng một owner example bằng CHECK XOR; unique order có filter theo owner, FK Restrict. Ghép đoạn phải khớp câu gốc; target surface phải bằng text đoạn, không tự ghép âm kanji hoặc tokenizer. Vocabulary/examples thay nguyên tử theo entry.Version; grammar/examples/links đổi Lesson.Version. Plain text cho explanation, không render HTML. DBML hiện có **37 bảng thiết kế**, gồm bảng annotation bổ sung; media pronunciation_asset_id vẫn là field dự kiến, chưa thêm FK tới bảng media chưa triển khai. Xem [contract/giới hạn](lesson-content-api.md).

## 1. Quy ước

- Một PostgreSQL database. 37 bảng dự kiến: 6 bảng Identity đã tùy chỉnh và 31 bảng nghiệp vụ (gồm example_annotations bổ sung KOT-11). Bỏ user_claims, giữ role_claims để gán quyền theo role.
- PK entity `uuid`/C# Guid, sinh ở application; riêng role_claims dùng ID integer theo IdentityRoleClaim<Guid>. Join table dùng composite PK khi phù hợp.
- Tên bảng/cột `snake_case`, ánh xạ bằng Fluent API. Cấu hình lại model Identity sau `base.OnModelCreating` và đăng ký user store/principal factory phù hợp khi bỏ persisted user claims; giữ RoleStore/IdentityRoleClaim và logic password/login của Identity.
- `timestamptz` và DateTime UTC cho thời điểm. `users.time_zone` lưu IANA timezone riêng; timestamptz không lưu tên timezone.
- Dùng `varchar` + CHECK cho enum nghiệp vụ, không dùng PostgreSQL native enum trong v1. DBML ghi rõ tập giá trị qua note.
- `text[]` cho on/kun readings và các đáp án điền từ hợp lệ; `jsonb` cho payload AI đã validate và báo cáo import. Các quan hệ truy vấn chính vẫn dùng FK/bảng quan hệ.
- Không lưu mật khẩu thô, JWT access token, refresh token thô hoặc API key AI.
- Field `version uuid` là optimistic concurrency token do application thay khi ghi. Không dùng SQL Server `rowversion` trên PostgreSQL.
- Entity cha thay Version khi collection con thay đổi: ví dụ sửa GrammarExample phải chạm Lesson.Version; sửa QuestionOption phải chạm QuizVersion.Version.
- Nội dung được archive, không hard delete khi có lịch sử sử dụng. Identity có quy tắc cascade nội bộ riêng; dữ liệu nghiệp vụ mặc định Restrict/NoAction để tránh xóa dây chuyền điểm/lịch sử.
- Không tạo bảng UserCourses/Enrollments trong v1: mọi learner được học mọi course đã xuất bản. Không tạo bảng thống kê có thể tính từ nguồn dữ liệu gốc.

## 2. Danh mục bảng và ý nghĩa

### Identity & Access

| Bảng | PK / FK chính | Ý nghĩa |
| --- | --- | --- |
| users | id | ApplicationUser mở rộng IdentityUser<Guid>: display_name, time_zone, is_active, timestamps |
| roles | id | Learner/Moderator/Admin |
| user_roles | user_id + role_id | Quan hệ user–role |
| role_claims | id integer; role_id | Quyền gán cho role; unique(role_id, claim_type, claim_value) |
| user_logins | login_provider + provider_key; user_id | Liên kết Google và tài khoản ứng dụng |
| user_tokens | user_id + login_provider + name | Bảng token hạ tầng của Identity |
| refresh_tokens | id; user_id; replaced_by_id | Hash token, family, hết hạn, rotation/thu hồi và Version |

Identity là mô hình do thư viện quản lý và được Kotoba tùy chỉnh. DBML thể hiện các cột phục vụ thiết kế; migration dựa trên model thực tế của version Identity được chọn. Email bắt buộc và NormalizedEmail unique là cấu hình bổ sung của Kotoba. Google-only user có PasswordHash null; tài khoản được liên kết nhiều phương thức đăng nhập phải qua xác thực chủ tài khoản.

Theo yêu cầu mới nhất, schema chỉ bỏ user_claims và giữ role_claims. Luồng quyền là Users–UserRoles–Roles–RoleClaims. Đề xuất lưu `claim_type=permission`, `claim_value` là mã quyền nằm trong allowlist, ví dụ `content.draft.write`. RoleClaims vẫn dùng IdentityRoleClaim<Guid> nhưng cấu hình ClaimType/ClaimValue bắt buộc, giới hạn độ dài như DBML và unique để không seed trùng. JWT chứa định danh, role và hợp các permission không trùng từ những role của user. V1 không có quyền override trực tiếp cho từng user.

Bỏ user_claims cần đồng thời loại mapping IdentityUserClaim, điều chỉnh user store và principal factory để không đọc bảng đã bỏ. Giữ RoleStore và luồng đọc RoleManager.GetClaimsAsync. Không chỉ xóa CREATE TABLE/DropTable trong migration hoặc dùng nguyên factory mặc định còn đọc user claims. Các kịch bản đăng nhập/Google/refresh/thay role/thay role claims cần integration test trên PostgreSQL khi code.

Moderator là role mới, không cần bảng moderators hoặc cột is_moderator trên users. UserRoles giữ quan hệ nhiều–nhiều; không mặc định Moderator kế thừa Learner hay Admin. Policy chỉ rõ tập role được phép. Đăng ký mới được gán Learner từ backend.

Ma trận quyền hiện tại: Moderator được xuất bản bài trực tiếp theo yêu cầu đã chốt, không cần Admin duyệt. Các quyền quản trị khác giữ theo thiết kế hiện tại:

| Thao tác | Learner | Moderator | Admin |
| --- | --- | --- | --- |
| Học nội dung Published, làm bài, ôn và AI | Có | Có | Có |
| Ghi chú/tiến độ/lịch sử cá nhân | Của mình | Của mình | Của mình |
| Xem và biên soạn nội dung Draft | Không | Có | Có |
| Upload/import vào nội dung Draft | Không | Có | Có |
| Sửa từ/kanji dùng chung đã có liên kết Published | Không | Không | Có |
| Xuất bản lesson, bài kanji và phiên bản quiz | Không | Có | Có |
| Gỡ xuất bản, archive nội dung | Không | Không | Có |
| Quản lý tài khoản và cấp/thu hồi role | Không | Không | Có |
| Thay cấu hình AI/hệ thống | Không | Không | Có, theo cấu hình backend v1 |

Moderator là dữ liệu seed thêm trong roles; bộ quyền đề xuất được seed vào role_claims. Chưa cần bảng permissions/role_permissions vì role_claims giữ mã quyền, policy code ánh xạ mã quyền với thao tác. Permission checks không thay thế kiểm tra owner, trạng thái Draft/Published hoặc phạm vi tài nguyên. Với thư viện từ/kanji dùng chung phải kiểm tra mọi lesson liên quan, tránh Moderator sửa nội dung Published thông qua một bản Draft.

Các mã quyền ban đầu: `learning.use`, `ai.use`, `content.draft.write`, `media.upload`, `content.import`, `content.shared.write`, `content.publish`, `content.unpublish`, `content.archive`, `users.manage`, `roles.manage`. Learner có quyền học/AI; Moderator thêm quyền biên soạn draft/upload/import và `content.publish`; Admin có toàn bộ mã quyền đã định nghĩa. Mỗi role nhận danh sách cụ thể, không dùng wildcard hoặc giả định kế thừa role. `content.publish` cho phép xuất bản bài trực tiếp nhưng không thay thế validation, quyền truy cập tài nguyên hoặc điều kiện course đã xuất bản; không tự cấp quyền gỡ bài hay sửa entry dùng chung đã Published. Xuất bản course và các thao tác quản trị khác giữ cho Admin trong v1.

Thay user-role cần vô hiệu phiên của user bằng security stamp và refresh-token revocation. Thay role_claims phải vô hiệu phiên của mọi user thuộc role bị ảnh hưởng để JWT chứa quyền cũ không tiếp tục có hiệu lực. Việc sửa role_claims chỉ dành cho Admin theo policy; v1 có thể quản lý qua seed/tool backend, chưa tự thêm màn hình quản trị quyền động. Không cho loại bỏ quyền quản trị của Admin hoạt động cuối cùng.

### Curriculum

| Bảng | PK / FK chính | Dữ liệu quan trọng |
| --- | --- | --- |
| courses | id | slug, title, jlpt_level, status, published_at, archived_at |
| lessons | id; course_id | slug, title, summary, sort_order, status, version |
| vocabulary_entries | id; pronunciation_asset_id? | surface, kana reading, nghĩa Việt, loại từ, level, usage_note |
| vocabulary_examples | id; vocabulary_id | câu Nhật, cách đọc, nghĩa Việt, thứ tự |
| lesson_vocabulary | lesson_id + vocabulary_id | thứ tự, nhóm từ trong lesson |
| grammar_points | id; lesson_id | pattern, giải thích Việt, thứ tự |
| grammar_examples | id; grammar_point_id | câu Nhật, cách đọc và bản dịch |
| example_annotations | id; đúng một vocabulary_example_id/grammar_example_id; vocabulary_id? | đoạn gốc, furigana tùy chọn và target tra từ; toàn bộ đoạn phải khớp nguyên văn câu |

- Một từ có nhiều ví dụ và xuất hiện trong nhiều lesson; không sao chép entry cho mỗi lesson.
- Một entry đại diện một nghĩa/cách dùng. Không ép unique(surface, reading) vì có trường hợp đồng hình/đồng âm khác nghĩa. Admin/import cảnh báo trùng để tránh nhập nhầm.
- N5/N4 là giá trị level, không phải hai bộ bảng riêng.
- V1 grammar thuộc một lesson; chưa cần thư viện grammar dùng chung nhiều bài.
- Trạng thái course/lesson: Draft, Published; archive độc lập bằng archived_at. Trạng thái learner đang học không nằm trên lessons.

### Kanji

KOT-14 đã ánh xạ bốn bảng dưới đây bằng migration `20261210094612_AddKanji`.
`character` chứa đúng một Unicode scalar Hán tự, hỗ trợ supplementary planes; nghĩa,
gợi nhớ và mô tả bài giới hạn 4000 ký tự. Âm On/Kun dùng `text[]`, mỗi mảng tối đa 20
âm, mỗi âm 1–100 ký tự và không trùng sau trim. Bài tối đa 200 chữ với thứ tự duy nhất;
liên kết từ tối đa 120 chữ và backend kiểm từng chữ có trong surface.
Mọi thay đổi dùng lock curriculum chung và Version. Chi tiết contract/quyền/visibility:
[kanji-api.md](kanji-api.md). Không tự seed học liệu kanji vào dev.

| Bảng | PK / FK chính | Dữ liệu quan trọng |
| --- | --- | --- |
| kanji_characters | id; unique character | âm Hán Việt, nghĩa, On[], Kun[], số nét, ghi nhớ, level |
| vocabulary_kanji | vocabulary_id + kanji_id | liên kết hai chiều giữa từ và chữ |
| kanji_lessons | id; course_id | slug, title, thứ tự riêng, trạng thái xuất bản |
| kanji_lesson_items | kanji_lesson_id + kanji_id | thứ tự chữ trong bài kanji |
| kanji_lesson_vocabulary | kanji_lesson_id + kanji_id + vocabulary_id | từ dùng chung theo nhóm chữ; category và thứ tự |
| kanji_lesson_examples | id; composite FK tới item bài/chữ | câu gốc, cách đọc cả câu, bản dịch và thứ tự |

Mở rộng KOT-14: migration `20261210124849_AddKanjiLessonContent` thêm hai bảng nội
dung theo group bài/chữ. FK composite tới kanji_lesson_items, cascade khi bỏ đúng
item; từ vựng vẫn FK Restrict. Reorder dùng thứ tự tạm còn trống trong miền hợp lệ,
giữ item/FK/nội dung; không xóa rồi tạo lại mọi item. Một transaction/version lưu
toàn bộ nhóm từ/ví dụ, validate lại khi sửa Published. Query visibility từ dùng hợp
các lesson thường và bài kanji Published; không suy ra publication từ vocabulary_kanji.
Shared-word protection kiểm cả hai loại bài, không phụ thuộc parent course đang ẩn.

Quyết định 2026-12-10 thay thiết kế chung parent: `courses.kind = Japanese | Kanji`.
Lesson chỉ thuộc khóa Japanese, KanjiLesson chỉ thuộc khóa Kanji. Hai khóa có lifecycle,
thứ tự, slug và bài riêng; không có FK ép hai khóa hoặc bài tương ứng nhau. Loại khóa
được cố định sau khi tạo; backend kiểm loại parent khi tạo/sửa bài, lọc/paging course
theo kind và kiểm visibility độc lập. Thứ tự nét/ảnh minh họa tham khảo PDF đính kèm
trong v1; chưa thiết kế trình chấm viết tay hoặc nét hoạt hình.

Migration `20261210102719_SplitCourseKinds` thêm kind, giữ course cũ thành Japanese,
tạo course Kanji riêng và chuyển FK các bài kanji cũ. Giữ ID bài, items, vocabulary links;
bump Version để từ chối stale clients. Khóa mới chưa có bài bắt đầu Draft. Migration
Down chỉ bỏ discriminator, giữ course/bài và không tự gộp/xóa dữ liệu đã biên soạn.

`vocabulary_kanji` chỉ biểu diễn chữ có trong từ, không ép ghép âm từng kanji để suy ra cách đọc cả từ. Backend có thể gợi ý liên kết từ ký tự, admin kiểm tra rồi lưu; từ chỉ kana không có liên kết.

### Media & Import

KOT-16 không đổi schema: cấp cookie Data Protection 5 phút, giới hạn asset/user/stamp/session, vẫn kiểm refresh family sống và Published khi stream. PageCount/DurationSeconds trong DB vẫn nullable; PDF.js/native audio đọc số trang/thời lượng thực ở trình duyệt, không ghi metadata suy đoán. Player không tự nhập transcript.

KOT-15 đã triển khai `media_assets`, `document_attachments`, `lesson_audio_tracks` bằng migration `20261210134926_AddMediaAssets` (đã áp dev/test). File ngoài webroot, key UUID chỉ server biết, SHA-256/metadata trong DB; bytes bất biến. PDF có XOR owner Lesson/KanjiLesson và unique order từng owner, audio thuộc Lesson. API bảo vệ theo uploader/Admin cho file riêng và cả trạng thái khóa/bài cho Learner. Chưa có import_jobs/XLSX/parser hay player; CSV UTF-8 chỉ là nguồn import riêng. Xem [media-api.md](media-api.md).


| Bảng | PK / FK chính | Dữ liệu quan trọng |
| --- | --- | --- |
| media_assets | id; uploaded_by | kind, storage_key, tên gốc, MIME, kích thước, SHA-256, thời lượng/số trang |
| document_attachments | id; asset_id; lesson_id?; kanji_lesson_id? | một owner, tên hiển thị, khoảng trang và thứ tự |
| lesson_audio_tracks | id; lesson_id; asset_id | tên track, transcript Nhật/bản dịch tùy chọn, thứ tự |
| import_jobs | id; created_by; source_asset_id; một target | loại import, trạng thái, số dòng, preview_json/result_json và Version |

- MediaAssets là metadata, không phải blob trong PostgreSQL. File giữ storage_key tương đối do server sinh.
- Một PDF có thể gắn nhiều bài với các khoảng trang khác nhau; không lưu giả định offset cố định cho mọi giáo trình. page_start/page_end dùng số trang thực của PDF, bắt đầu từ 1. Khi có đánh số in khác số trang PDF, admin vẫn chọn đúng khoảng trang vật lý.
- DocumentAttachment trỏ đúng một Lesson hoặc KanjiLesson. Asset phải là PDF; LessonAudioTrack và pronunciation_asset phải là Audio.
- Audio câu hỏi dùng Questions.AudioAssetId trực tiếp để giữ file khi track lesson bị đổi.
- Asset đã được đề xuất bản tham chiếu không được ghi đè bytes hoặc xóa. Thay audio tạo asset mới; SHA-256 giúp kiểm tra tính nguyên vẹn.
- Kind: Audio, Pdf, ImportFile. Kiểm tra nội dung file và giới hạn kích thước, không tin riêng phần mở rộng/MIME client.
- Import kind Vocabulary yêu cầu lesson_id; Kanji yêu cầu kanji_lesson_id; Questions yêu cầu quiz_version_id đang Draft. Hai target còn lại phải null.
- Import status: Uploaded → Validating → Ready hoặc Invalid; Ready → Committed; lỗi vận hành → Failed. Invalid cần sửa file và tạo preview mới. Confirm job đã Committed trả lại result_json, không nhập lần hai.
- Đề xuất giới hạn 1.000 dòng/job và kích thước JSON preview, có thể điều chỉnh sau. Preview chứa số dòng, dữ liệu đã chuẩn hóa, lỗi theo trường; revalidate trước commit vì nội dung đích có thể đã đổi.
- Import mặc định CreateOnly. Một job thành công commit dữ liệu và đổi trạng thái trong cùng transaction. Không tự upsert theo tên từ vì từ đồng hình có thể khác nghĩa.

### Practice

| Bảng | PK / FK chính | Dữ liệu quan trọng |
| --- | --- | --- |
| quizzes | id; lesson_id | identity ổn định của bài luyện, thứ tự và archive |
| quiz_versions | id; quiz_id | version_number, title snapshot, instructions, Draft/Published/Retired |
| questions | id; quiz_version_id; vocabulary_id?; audio_asset_id? | type, prompt, giải thích, accepted_answers[], points, thứ tự |
| question_options | id; question_id | text, is_correct, thứ tự |
| quiz_attempts | id; user_id; quiz_version_id | trạng thái, điểm, tổng điểm, timestamps, ClientRequestId, Version |
| quiz_answers | id; attempt_id; quiz_version_id; question_id; selected_option_id? | câu trả lời, chuẩn hóa, kết quả chấm và điểm |

#### Bốn dạng câu hỏi

| Type | Nội dung | Đáp án hợp lệ |
| --- | --- | --- |
| MeaningChoice | Chọn nghĩa của từ/câu | từ 2 option, đúng duy nhất 1 |
| ReadingChoice | Chọn cách đọc | từ 2 option, đúng duy nhất 1 |
| FillBlank | Điền một chỗ trống vào câu | không có option, accepted_answers có ít nhất 1 alias |
| ListeningChoice | Nghe audio rồi chọn đáp án | audio bắt buộc, từ 2 option, đúng duy nhất 1 |

Đề xuất mặc định 4 option cho trắc nghiệm, không bắt buộc phải có đúng 4. FillBlank v1 có một chỗ trống; chưa cần chấm một câu tự luận dài bằng AI. Với điền từ, chuẩn hóa NFKC + trim trước so sánh; không tự coi kana, kanji, hiragana và katakana là tương đương nếu admin chưa thêm alias. Giữ answer_text gốc và normalized_answer để giải thích kết quả.

Một question có thể gắn một VocabularyEntry để hỗ trợ thêm từ sai vào ôn tập, nhưng prompt/options/accepted_answers là dữ liệu cố định của version. Không sinh lại đáp án từ vocabulary đang thay đổi lúc chấm bài.

#### Vì sao có QuizVersion?

Ví dụ: learner nộp đề v1 được 8/10. Admin sửa một đáp án và thêm câu hỏi cho v2. Lịch sử learner vẫn phải hiện v1, câu cũ, đáp án cũ, 8/10.

- Chỉ Draft được sửa câu hỏi/option/đáp án.
- Mỗi quiz tối đa một Draft và một Published version.
- Xuất bản v2: validate, chuyển v1 sang Retired, chuyển v2 sang Published trong một transaction; không đổi data của v1.
- Published/Retired chỉ được đổi trạng thái quản trị phù hợp; nội dung bất biến.
- Không tạo attempt mới từ Retired. Attempt đang làm của v1 có thể nộp tiếp sau khi v2 xuất bản, miễn lesson/course vẫn cho phép học và user active. Nếu bài bị archive/unpublish thì khóa tiếp tục làm; lịch sử đã nộp vẫn đọc qua quyền sở hữu.
- TotalPoints được chốt từ version khi tạo attempt. Câu không trả lời tính 0; không cần tạo QuizAnswer rỗng.
- Một user tối đa một attempt InProgress cho cùng quiz version. Mở lại sẽ resume; các attempt Submitted được tạo mới không giới hạn số lượt.
- QuizAnswers có composite FK để không gắn question v2 vào attempt v1, hoặc option của câu khác vào một câu.
- Không gửi is_correct/accepted_answers/explanation qua DTO câu hỏi trước khi nộp. Backend chấm điểm và ghi cả attempt + answers trong một transaction.
- Không lưu BestScore/LatestScore trên lesson; tính từ attempt đã nộp. Điểm % = 100 × EarnedPoints / TotalPoints, không so raw points của hai đề khác độ dài.

### Learning

| Bảng | Khóa duy nhất | Dữ liệu quan trọng |
| --- | --- | --- |
| user_lesson_progress | user_id + lesson_id | bắt đầu, lần học cuối, tab cuối, completed_sections, completed_at, Version |
| user_kanji_lesson_progress | user_id + kanji_lesson_id | bắt đầu, lần học cuối, completed_sections, completed_at, Version |
| user_lesson_notes | user_id + lesson_id | body, timestamps, Version |
| user_kanji_lesson_notes | user_id + kanji_lesson_id | body, timestamps, Version |

KOT-17 triển khai ba bảng trên bằng migration `AddPersonalLearning`. Yêu cầu bổ sung 2026-12-11: ghi chú có cho cả bài tiếng Nhật và Kanji, lưu hai bảng riêng theo owner/target; migration AddKanjiLessonNotes mở rộng schema v1. Note là plain text tối đa 10000 UTF-16 units, xóa nội dung bằng chuỗi rỗng; Version riêng cho note và progress. UserId lấy từ JWT, kể cả Admin chỉ truy cập dữ liệu cá nhân của mình qua API này. Mọi PUT so Version trong transaction; hai tab cùng tạo/sửa nhận 409 thay vì ghi đè. Bài bị gỡ xuất bản giữ dữ liệu và ẩn đến khi xuất bản lại. Contract: [personal-learning-api.md](personal-learning-api.md).

Không có progress row nghĩa là chưa bắt đầu; có row và CompletedAt null là đang học. Learner chủ động đánh dấu hoàn thành hoặc bỏ đánh dấu; điểm bài tập không tự khóa/mở lesson.

Theo yêu cầu bổ sung 2026-12-11: mỗi bài có trọng số bằng nhau trong course; % course = trung bình tỷ lệ hoàn thành các bài đang xuất bản. Từng phần có nội dung trong một bài chia đều trọng số (tiếng Nhật: từ vựng/ngữ pháp/PDF/audio; kanji: chữ/từ ghép/ví dụ/PDF). Learner đánh dấu từng phần; đủ mọi phần tự hoàn thành bài, bỏ một phần thì bài trở lại đang học. Nút hoàn thành cả bài chọn tất cả phần; bỏ hoàn thành xóa tất cả. Bài hoàn thành trước migration vẫn giữ trạng thái. Tách số bài hoàn thành/tổng bài khỏi % có tính phần bài đang dở. Xem personal-learning-api.md.

Tiến độ course tính trên các bài đang xuất bản và chưa archive. Mẫu số có thể thay đổi khi admin thêm bài; hiển thị số bài hoàn thành/tổng bài hiện có để tránh hiểu nhầm. Lesson có cập nhật nội dung không tự xóa trạng thái hoàn thành cũ trong v1.

Dashboard tổng hợp từ progress, attempts, review logs và AI history; không ghi một bộ số liệu tổng hợp trùng lặp. V1 lưu lần học cuối, chưa tính chính xác phút online chỉ từ một lần mở trang.

### Review

| Bảng | PK / FK chính | Dữ liệu quan trọng |
| --- | --- | --- |
| review_cards | id; user_id; vocabulary_id?; kanji_id? | state, due_at, interval_days, repetitions, lapses, last_rating, is_suspended, scheduler_version, Version |
| review_logs | id; card_id + user_id | ClientEventId, rating, lịch trước/sau, ReviewedAt, SchedulerVersion |

- Target XOR: đúng một VocabularyId hoặc KanjiId; cả hai đều FK thật.
- Partial unique index đảm bảo mỗi user chỉ có một card cho mỗi target, dù từ xuất hiện trong nhiều lesson.
- Query đến hạn: user_id hiện tại, is_suspended=false, due_at <= now. Nội dung bị archive/unpublish được ẩn khỏi phiên ôn cho đến khi hợp lệ lại; không xóa card/log.
- Bỏ một card khỏi bộ ôn đặt is_suspended=true; thêm lại resume card cũ. Không xóa lịch sử để tạo lại card trùng.
- Bộ ôn theo lesson dùng các join table lọc cùng những card này.
- “Từ đã nhớ” trên dashboard là nhãn theo lần tự đánh giá gần nhất Good/Easy, không phải chứng nhận thành thạo.

Đề xuất scheduler `simple-v1`:

| Rating | IntervalDays mới | DueAt mới | State |
| --- | --- | --- | --- |
| Again — Chưa nhớ | 0 | now + 10 phút | Learning |
| Hard — Khó | max(1, interval cũ) | now + interval mới ngày | Review |
| Good — Nhớ | 1 nếu cũ=0, còn lại min(180, cũ×2) | now + interval mới ngày | Review |
| Easy — Dễ | 3 nếu cũ=0, còn lại min(180, cũ×3) | now + interval mới ngày | Review |

Card mới: State=New, IntervalDays=0, DueAt=now. Repetitions tăng mỗi lượt đã ghi; Lapses tăng khi Again trên card trước đó ở trạng thái Review. Lượt ôn chủ động trước hạn cũng áp dụng cùng quy tắc, không có bản sao lịch.

Đây là thuật toán đơn giản đề xuất cho v1; có thể thay bằng thuật toán khác sau nhờ SchedulerVersion và nhật ký. Cập nhật card + append log nguyên tử, dùng Version và ClientEventId để tránh hai tab cộng lượt/đẩy lịch hai lần.

### AI Tutor

| Bảng | PK / FK chính | Dữ liệu quan trọng |
| --- | --- | --- |
| ai_sessions | id; user_id; lesson_id? | type, level, topic, title, timestamps, archive, Version |
| ai_messages | id; session_id | sequence_number, role, content, structured_data, created_at |
| ai_requests | id; session_id + user_id; user/assistant/target message | ClientRequestId, operation, provider/model, prompt_version, context_snapshot, status, tokens/lỗi/timing, Version |

- Session Type: WritingCorrection, LessonQA, Conversation. LessonQA bắt buộc LessonId. Conversation bắt buộc chủ đề và level.
- Message Role chỉ User/Assistant; system prompt dựng ở backend, không cho client tự gửi role System.
- Operation Reply/Feedback/ExplainMessage dùng chung lịch sử. Feedback hoặc ExplainMessage tạo một user-visible action message; TargetMessageId chỉ tới message cùng session khi cần.
- Message order dùng unique(session_id, sequence_number), không chỉ sort bằng thời gian vì hai message có thể cùng timestamp.
- AiRequest tham chiếu message bằng composite FK bảo đảm cùng session; validate role User/Assistant ở application.
- Lần gọi provider lỗi không tạo AssistantMessage giả. Retry giữ UserMessageId và tạo Request mới bằng ClientRequestId mới. Một UserMessage chỉ có tối đa một request thành công.
- AiRequests là bản ghi vận hành phục vụ giới hạn lượt và xử lý lỗi, không phải bảng thu phí. InputTokens/OutputTokens nullable khi provider không báo.
- Hai provider được chọn: `Gemini` với model `gemini-4-hydrogen` và `Ollama` với model local chọn sau. Provider/model trên ai_requests ghi nhận lựa chọn thực tế của từng lần gọi, không hardcode thành enum model và không cần thêm bảng cho từng nhà cung cấp. Một phiên có thể có request từ provider khác sau khi cấu hình được đổi có chủ đích; UI cần cho biết nguồn phản hồi để không hiểu nhầm tính liên tục của model.
- API key Gemini nằm trong User Secrets/environment; Ollama local không yêu cầu key. Không thêm bảng API keys hoặc cột key trong users/ai_sessions. Model, BaseUrl, timeout và provider đang dùng là cấu hình backend v1. Ollama cloud không nằm trong phạm vi local.
- ContextSnapshot là lượng ngữ cảnh giới hạn và các ID nội dung đã chọn. StructuredData chỉ chứa kết quả hữu ích đã validate, không chứa chain-of-thought hoặc credentials.
- Giới hạn một Pending/Running request mỗi session; đặt chỗ quota trong transaction ngắn với khóa theo user, rồi giải phóng trước khi gọi provider. Số lượt ngày UTC tính từ CreatedAt và các request được chấp nhận; thao tác retry cùng ClientRequestId trả request cũ.

## 3. Quan hệ tổng quát

```mermaid
erDiagram
    USERS ||--o{ REFRESH_TOKENS : has
    COURSES ||--o{ LESSONS : contains
    LESSONS ||--o{ LESSON_VOCABULARY : includes
    VOCABULARY_ENTRIES ||--o{ LESSON_VOCABULARY : reused_in
    VOCABULARY_ENTRIES ||--o{ VOCABULARY_EXAMPLES : has
    LESSONS ||--o{ GRAMMAR_POINTS : teaches
    GRAMMAR_POINTS ||--o{ GRAMMAR_EXAMPLES : has
    VOCABULARY_ENTRIES ||--o{ VOCABULARY_KANJI : contains
    KANJI_CHARACTERS ||--o{ VOCABULARY_KANJI : appears_in
    COURSES ||--o{ KANJI_LESSONS : contains
    KANJI_LESSONS ||--o{ KANJI_LESSON_ITEMS : includes
    KANJI_CHARACTERS ||--o{ KANJI_LESSON_ITEMS : practiced_in
    LESSONS ||--o{ QUIZZES : offers
    QUIZZES ||--o{ QUIZ_VERSIONS : has
    QUIZ_VERSIONS ||--o{ QUESTIONS : owns
    QUESTIONS ||--o{ QUESTION_OPTIONS : offers
    USERS ||--o{ QUIZ_ATTEMPTS : takes
    QUIZ_VERSIONS ||--o{ QUIZ_ATTEMPTS : fixes_content_for
    QUIZ_ATTEMPTS ||--o{ QUIZ_ANSWERS : records
    USERS ||--o{ REVIEW_CARDS : owns
    REVIEW_CARDS ||--o{ REVIEW_LOGS : records
    USERS ||--o{ AI_SESSIONS : owns
    AI_SESSIONS ||--o{ AI_MESSAGES : contains
    AI_SESSIONS ||--o{ AI_REQUESTS : processes
```

Sơ đồ này rút gọn để dễ đọc. DBML có 37 bảng thiết kế và các FK composite, bao gồm annotation bổ sung KOT-11, progress, notes, media và import. Các bảng phân quyền users/roles/user_roles/role_claims thể hiện trong DBML.

## 4. Ràng buộc database cần đưa vào Fluent API/migration

### CHECK trên cùng row

- Course/entry/kanji/session level thuộc N5/N4 trong v1.
- Các enum Status/Type/Rating thuộc tập giá trị nêu trong từng bảng.
- SortOrder >= 0; Points > 0; VersionNumber > 0; byte_size > 0; stroke_count/page_count > 0 khi có giá trị; duration_seconds >= 0 khi có giá trị.
- DocumentAttachment: `num_nonnulls(lesson_id, kanji_lesson_id) = 1`.
- PageStart/PageEnd cùng null hoặc `1 <= page_start <= page_end`.
- ReviewCard: `num_nonnulls(vocabulary_id, kanji_id) = 1`; interval/repetitions/lapses không âm; interval v1 <= 180.
- QuizAnswer: đúng một selected_option_id hoặc answer_text; is_correct và earned_points cùng null trước chấm hoặc cùng có giá trị sau chấm; earned_points >= 0.
- FillBlank: cardinality(accepted_answers)>0; các loại choice phải có array rỗng; ListeningChoice phải có audio_asset_id.
- Attempt: TotalPoints>0; InProgress/Abandoned có SubmittedAt/EarnedPoints null; Submitted có cả hai và `0 <= earned_points <= total_points`; SubmittedAt >= StartedAt.
- RefreshToken: ExpiresAt > CreatedAt, ReplacedById khác Id; used/revoked time không trước CreatedAt.
- AiSession: type=LessonQA yêu cầu lesson_id; type=Conversation yêu cầu topic không rỗng.
- AiRequest: Pending/Running chưa có CompletedAt; Succeeded/Failed có CompletedAt; Succeeded có AssistantMessageId; Failed không có AssistantMessageId; token counts không âm nếu có.
- ImportJob: đúng target tương ứng Kind; counts không âm và valid_rows + invalid_rows <= total_rows khi đang xử lý, bằng total_rows khi Ready/Invalid; Committed có CommittedAt và không có dòng lỗi.

Các kiểm tra sau cần application transaction vì đọc bảng khác: PDF page range <= MediaAsset.PageCount, loại asset đúng ngữ cảnh, ít nhất một đáp án đúng, role của AI message, question type đúng kiểu answer, các option thuộc câu hỏi cùng version, trạng thái xuất bản của parent. PostgreSQL CHECK không phải cơ chế kiểm tra chéo các bảng.

### Unique/index thông thường

Các khóa và indexes trong DBML phải được ánh xạ tương ứng. Mỗi FK cần index nếu chưa được bao bởi prefix của PK/composite index; EF conventions thường hỗ trợ nhưng vẫn kiểm tra migration sinh ra. Những truy vấn chính:

- Lesson/KanjiLesson: `(course_id, status, sort_order)`.
- Vocabulary lookup: `(surface, reading)`; liên kết ngược kanji_id/vocabulary_id có index riêng.
- Attempt history: `(user_id, started_at)` và `(user_id, quiz_version_id, submitted_at)`.
- Recent learning: `(user_id, last_studied_at)`.
- AI history: `(user_id, updated_at)`; quota: `(user_id, created_at)`.
- Review history: `(user_id, reviewed_at)`.

Chưa thêm search engine/trigram index trong v1. Tìm kiếm có phân trang và giới hạn kết quả; bổ sung index chuyên biệt khi đo được nhu cầu, không khẳng định B-tree tối ưu được mọi truy vấn ILIKE '%...%'.

### Partial unique indexes

DBML chưa diễn tả đầy đủ các filter này. Đây là SQL tham chiếu cho cấu hình migration tương lai, không phải script đã chạy:

```sql
CREATE UNIQUE INDEX ux_review_user_vocabulary
ON review_cards (user_id, vocabulary_id) WHERE vocabulary_id IS NOT NULL;

CREATE UNIQUE INDEX ux_review_user_kanji
ON review_cards (user_id, kanji_id) WHERE kanji_id IS NOT NULL;

CREATE INDEX ix_review_due
ON review_cards (user_id, due_at) WHERE is_suspended = false;

CREATE UNIQUE INDEX ux_quiz_published
ON quiz_versions (quiz_id) WHERE status = 'Published';

CREATE UNIQUE INDEX ux_quiz_draft
ON quiz_versions (quiz_id) WHERE status = 'Draft';

CREATE UNIQUE INDEX ux_question_one_correct_option
ON question_options (question_id) WHERE is_correct = true;

CREATE UNIQUE INDEX ux_attempt_in_progress
ON quiz_attempts (user_id, quiz_version_id) WHERE status = 'InProgress';

CREATE UNIQUE INDEX ux_document_lesson_order
ON document_attachments (lesson_id, sort_order) WHERE lesson_id IS NOT NULL;

CREATE UNIQUE INDEX ux_document_kanji_lesson_order
ON document_attachments (kanji_lesson_id, sort_order) WHERE kanji_lesson_id IS NOT NULL;

CREATE UNIQUE INDEX ux_ai_session_active_request
ON ai_requests (session_id) WHERE status IN ('Pending', 'Running');

CREATE UNIQUE INDEX ux_ai_user_message_success
ON ai_requests (user_message_id) WHERE status = 'Succeeded';
```

Index trên đúng option chỉ đảm bảo **tối đa** một đáp án đúng. Quy tắc **ít nhất** một đáp án đúng và đủ số option được validate khi xuất bản quiz. Việc sửa option trong draft phải có chiến lược đổi thứ tự/đổi đáp án không vi phạm unique tạm thời.

### Composite foreign keys

- `quiz_answers(attempt_id, quiz_version_id)` → `quiz_attempts(id, quiz_version_id)`.
- `quiz_answers(question_id, quiz_version_id)` → `questions(id, quiz_version_id)`.
- `quiz_answers(selected_option_id, question_id)` → `question_options(id, question_id)`.
- `review_logs(card_id, user_id)` → `review_cards(id, user_id)`.
- `ai_requests(session_id, user_id)` → `ai_sessions(id, user_id)`.
- Các user/assistant/target message trong ai_requests đi kèm session_id → `ai_messages(id, session_id)`.

Các principal cần alternate unique key như trong DBML để PostgreSQL thực thi FK composite. Nullable option/assistant/target sử dụng ngữ nghĩa MATCH SIMPLE mặc định: null nghĩa là không có liên kết, nhưng khi có ID thì phải đúng question/session.

## 5. Transaction và concurrency

| Thao tác | Phải nguyên tử |
| --- | --- |
| Refresh token | kiểm tra token chưa dùng/hết hạn/thu hồi, thu hồi token cũ + tạo token mới, giữ đúng family |
| Xuất bản quiz | kiểm tra draft, retire bản cũ + publish bản mới; serialize theo quiz |
| Sửa draft quiz | chỉ cho sửa khi còn Draft, chạm Version cha; dùng cùng khóa/concurrency policy với publish |
| Tạo attempt | chọn đúng Published version, tính tổng điểm và tạo InProgress; serialize với publish nếu cần |
| Lưu/nộp bài | khóa attempt, xác minh owner + InProgress, ghi answers/chấm điểm + Submitted trong một transaction |
| Review card | kiểm tra event trùng + Version, append log + cập nhật lịch |
| Ghi chú/progress | unique upsert đúng owner, xử lý conflict và tránh last_studied_at lùi về quá khứ |
| AI request | đặt chỗ quota + tạo message/request trong transaction ngắn; gọi provider bên ngoài transaction; ghi kết quả trong transaction khác |
| AI timeout/recovery | chuyển trạng thái terminal một lần; late response không được tạo thêm AssistantMessage hoặc ghi đè lỗi sau khi request đã kết thúc |
| Confirm import | khóa job, revalidate, tạo tất cả dữ liệu + đánh dấu Committed; rollback khi lỗi |

Version property dùng EF optimistic concurrency cho xung đột cập nhật. Với thao tác nhiều row cần một quyết định chung như publish/grade/quota, dùng transaction và khóa row gốc phù hợp. Unique/check/FK là lớp bảo vệ cuối; không thay thế validation thông báo lỗi có ích cho người dùng.

Không bắt đầu transaction DB rồi chờ AI/network/file upload. Đối với lỗi concurrency, đọc lại trạng thái để trả kết quả đã tồn tại hoặc yêu cầu client tải dữ liệu mới; không retry vô hạn thao tác có side effect.

## 6. Dữ liệu đầu tiên để chứng minh thiết kế

- Roles Learner/Moderator/Admin; một course N5 và một course N4 ở Draft khi chưa có nội dung.
- Moderator có `content.publish`: kiểm tra xuất bản trực tiếp lesson/bài kanji/phiên bản quiz hợp lệ mà không cần Admin duyệt; Learner bị từ chối; Moderator không tự được gỡ bài, nâng role hoặc sửa entry dùng chung đã Published. Password/Google login và tạo principal không truy vấn user_claims đã bỏ, nhưng vẫn đọc role_claims để gắn permission. Kiểm tra hợp quyền từ nhiều role, seed idempotent và vô hiệu quyền JWT cũ sau khi thay user-role/role claims.
- 5 lesson N5 mẫu với từ vựng, ví dụ, grammar và audio được đối chiếu.
- Ít nhất một từ dùng trong 2 lesson để kiểm tra không tạo 2 lịch ôn cho cùng user.
- Bài kanji riêng và từ chứa nhiều kanji; từ chỉ kana không có vocabulary_kanji.
- Một quiz đủ 4 dạng; FillBlank có hơn một alias hợp lệ; câu nghe có asset riêng.
- Hai learner để kiểm tra cách ly progress, notes, attempts, cards và AI sessions.
- Một quiz v1 đã có attempt rồi xuất bản v2; kết quả v1 giữ nguyên.
- Trường hợp gửi lặp request/event, hai tab cập nhật card và import confirm hai lần.
- Có thể chạy toàn bộ phần học khi chưa cấu hình API AI.

Đây là danh sách kịch bản kiểm chứng khi implementation, chưa phải các test đã chạy trên PostgreSQL.

## 7. Quyết định đề xuất cần giữ rõ khi review

1. Backend một ứng dụng, bốn project theo layer và module theo feature, dùng một DbContext.
2. Tái sử dụng VocabularyEntry toàn hệ thống, mỗi entry có nghĩa/cách dùng rõ; không bắt buộc duy nhất theo mặt chữ.
3. Quiz xuất bản bất biến, thay đổi tạo version mới; nội dung lesson thường chưa version toàn bộ.
4. Notes v1 một bản ghi/user/lesson, có sửa và autosave; chưa phải nhiều ghi chú độc lập/gắn timestamp audio.
5. Flashcard hỗ trợ cả vocabulary và kanji với cùng bảng lịch, lịch simple-v1 có thể nâng cấp sau.
6. Import v1 CreateOnly, giới hạn các loại vocabulary/kanji/questions; tài liệu PDF là nguồn đối chiếu.
7. Hỏi đáp AI theo ngữ cảnh lấy từ dữ liệu lesson, chưa có vector database/RAG toàn bộ PDF.
8. Chưa có bảng enrollment, payment, subscription, social feed hoặc streak tổng hợp. Dashboard tính từ dữ liệu học.
9. Gemini API free tier + Ollama local đã được người dùng chọn. Đề xuất Gemini mặc định/Ollama local thay thế được ghi trong architecture.md; chưa chọn model Ollama hoặc kiểm thử API thật.
10. Người dùng yêu cầu chỉ bỏ user_claims, giữ role_claims, thêm Moderator và cho phép Moderator xuất bản bài trực tiếp. Ma trận quyền và mã permission đã ghi nhận trong thiết kế; chưa triển khai code/seed.

## 8. Kiểm tra bản thiết kế

- Ngày 2026-12-04: DBML CLI đã parse sơ đồ và chuyển sang PostgreSQL SQL thành công.
- Cập nhật ngày 2026-12-04: DBML CLI đã parse lại thành công; SQL kiểm tra có 36 CREATE TABLE và 61 FOREIGN KEY, giữ role_claims và bỏ user_claims. Các FK composite cho câu trả lời, lịch ôn và AI được giữ nguyên. Đây là kiểm tra sơ đồ, chưa chạy migration/PostgreSQL.
- Xác nhận các cột readings/accepted_answers được xuất thành text[]; không trùng tên bảng.
- SQL sinh tự động chỉ dùng kiểm tra cú pháp sơ đồ. Các CHECK và partial indexes trong mục 4 vẫn phải được cấu hình đầy đủ bằng EF Core/migration.
- Chưa chạy DDL trên PostgreSQL, chưa tạo EF entities/migration, chưa kiểm thử nghiệp vụ. Chuyển DBML thành SQL không chứng minh tất cả quy tắc application đã được thực thi.

## 9. Nguồn kỹ thuật

- [ASP.NET Core Identity model](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/customize-identity-model)
- [Default Identity principal factory và các lời gọi đọc claim](https://github.com/dotnet/aspnetcore/blob/main/src/Identity/Extensions.Core/src/UserClaimsPrincipalFactory.cs)
- [EF Core optimistic concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency)
- [Npgsql type mapping](https://www.npgsql.org/efcore/mapping/general.html)
- [Npgsql UTC/timezone semantics](https://www.npgsql.org/doc/types/datetime.html)
- [PostgreSQL CHECK, UNIQUE và FOREIGN KEY](https://www.postgresql.org/docs/current/ddl-constraints.html)
- [OWASP OAuth2](https://cheatsheetseries.owasp.org/cheatsheets/OAuth2_Cheat_Sheet.html)
- [Gemini 4 Hydrogen](https://aistudio.google.com/docs/models/gemini-4-hydrogen)
- [Gemini API pricing](https://aistudio.google.com/docs/pricing#gemini-4-hydrogen)
- [Ollama local authentication](https://docs.ollama.com/api/authentication)
