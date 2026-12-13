# Kotoba — thiết kế module và kiến trúc

Trạng thái 2026-12-09: KOT-01–09 Done; Google live, React auth/phiên và quản trị tài khoản đã có. Regression 26 unit + 152 integration cases; KOT-09 bổ sung 11 UI foundation tests, shared design system/layout và workflow CI nền. Workflow mới đã lint/kiểm lệnh local, kết quả chạy GitHub được theo dõi riêng ở Actions. Xem design/design-system.md, ci.md, admin-accounts.md, auth-api.md và google-oauth.md. Các module học/quản trị nội dung bên dưới vẫn là thiết kế.

KOT-12/13 đã có learner map/list/reader, furigana/tra từ và lesson 1 Published trên dev theo gate local. Xem [lesson-one-acceptance.md](lesson-one-acceptance.md). KOT-14 bổ sung module Kanji, bài độc lập theo course, thư viện chữ và liên kết từ hai chiều; xem [kanji-api.md](kanji-api.md). KOT-15 đã có media storage/upload và quyền tải qua API, liên kết PDF/audio, màn quản trị học liệu; xem [media-api.md](media-api.md). KOT-16 đã tích hợp native audio/PDF.js viewer vào learner lesson và PDF riêng cho Kanji; cookie media 5 phút theo file/phiên chỉ dùng trên GET/HEAD content và vẫn kiểm DB quyền/session/Published. Không đổi schema; progress/practice/review/AI theo ticket sau.

## 1. Mục tiêu và giới hạn

KOT-10 bổ sung Course/Lesson (Controllers, Application validation, EF/persistence và UI biên soạn metadata). Contract và giới hạn nằm ở [curriculum-api.md](curriculum-api.md); vocabulary/grammar/annotation và màn học nội dung vẫn thuộc KOT-11–13.

KOT-11 bổ sung vocabulary/examples dùng chung, lesson links, grammar và annotation quan hệ theo đoạn; màn biên soạn tại `/admin/vocabulary` và `/admin/lessons/:id/content`. Dùng cùng transaction lock/policy của Curriculum; Moderator không sửa entry có bất kỳ lesson Published chưa archive đang sử dụng, dù course bị ẩn. [Contract](lesson-content-api.md) mô tả validation/visibility. Màn learner/furigana/tra nhanh thuộc KOT-12; media/transcript playback và AI vẫn là các ticket sau.

- Project Fullstack cho CV fresher, phục vụ tự học và nhiều tài khoản về sau.
- Một người thực hiện trong khoảng 2 tháng, mỗi ngày 1–2 tiếng.
- React + TypeScript; ASP.NET Core Web API; PostgreSQL + EF Core Code First.
- ASP.NET Core Identity tùy chỉnh, JWT, refresh token và Google OAuth. Phân quyền bằng users → user_roles → roles → role_claims; bỏ user_claims, giữ role_claims. Role: Learner, Moderator, Admin.
- Một repository chứa frontend, backend, tests và docs. Phát triển local, ưu tiên miễn phí.
- AI: người dùng chọn Gemini 4 Hydrogen qua Gemini API free tier và Ollama local; tích hợp qua backend để đổi provider/model bằng cấu hình. Model Ollama cụ thể sẽ chọn sau theo phần cứng và chất lượng tiếng Nhật.
- PDF/audio được lưu local ngoài webroot, database chỉ giữ metadata và storage key.
- Prototype HTML cũ ở `sites/kotoba` đã được dọn khỏi workspace; bản chính ở `backend/` và `frontend/`, ảnh tham chiếu được giữ trong `docs/design/`.

Yêu cầu đã thống nhất: đăng nhập mới học; học tự do; lộ trình kanji riêng; bốn dạng bài tập; flashcard có lịch ôn; tiến độ, ghi chú, lịch sử cá nhân; ba chức năng AI; admin biên soạn và import Excel/CSV; kiểm tra bản nháp rồi xuất bản. Đề xuất chuẩn bị 5 lesson N5 hoàn chỉnh cho bản demo, cấu trúc hỗ trợ N5/N4.

## 2. Kiến trúc tổng thể

Một ứng dụng backend có các module nghiệp vụ rõ ràng, một database, một tiến trình API khi chạy local. Chưa cần microservices, Redis, message broker hoặc vector database cho phạm vi này.

```mermaid
flowchart LR
    R[React + TypeScript] --> A[ASP.NET Core API]
    A --> I[Identity và phân quyền]
    A --> U[Application use cases]
    U --> D[Domain]
    U --> P[Interfaces lưu trữ và AI]
    F[Infrastructure] -. triển khai .-> P
    F --> DB[(PostgreSQL)]
    F --> FS[Local file storage]
    F --> AI[Gemini API · gemini-4-hydrogen]
    F --> OL[Ollama local · model chọn sau]
```

Frontend không truy cập trực tiếp database, thư mục file hoặc API key AI.

## 3. Các module

Quyết định 2026-12-10: khóa tiếng Nhật và khóa kanji là hai course độc lập, phân biệt
bằng `Course.Kind` (`Japanese`/`Kanji`). Mỗi khóa quản lý metadata, bài và xuất bản
riêng; chỉ vocabulary–kanji là thư viện liên kết dùng chung. API kiểm loại parent,
UI chọn đúng màn biên soạn/học theo kind, không hiển thị hai nút loại bài trên một
course. Xem [kanji-api.md](kanji-api.md) và migration SplitCourseKinds.

| Module | Chịu trách nhiệm | Dữ liệu sở hữu |
| --- | --- | --- |
| Identity & Access | Email/mật khẩu, Google, JWT/refresh, vai trò, quyền theo role, khóa tài khoản | 6 bảng Identity tùy chỉnh, refresh_tokens |
| Curriculum | Khóa N5/N4, lesson, từ vựng, ví dụ, ngữ pháp, xuất bản | courses, lessons, vocabulary_entries, vocabulary_examples, lesson_vocabulary, grammar_points, grammar_examples |
| Kanji | Bài kanji riêng, cách đọc, liên kết từ vựng | kanji_characters, vocabulary_kanji, kanji_lessons, kanji_lesson_items, kanji_lesson_vocabulary, kanji_lesson_examples |
| Media & Import | PDF/audio, kiểm tra file, trình xem tài liệu, import có preview | media_assets, document_attachments, lesson_audio_tracks, import_jobs |
| Practice | Biên soạn đề, phiên bản, làm bài, chấm điểm, lịch sử | quizzes, quiz_versions, questions, question_options, quiz_attempts, quiz_answers |
| Learning | Tiến độ, ghi chú, dashboard và thống kê | user_lesson_progress, user_kanji_lesson_progress, user_lesson_notes |
| Review | Flashcard từ vựng/kanji, lịch ôn, nhật ký ôn | review_cards, review_logs |
| AI Tutor | Sửa câu, hỏi đáp lesson, hội thoại; lịch sử và giới hạn sử dụng | ai_sessions, ai_messages, ai_requests |

Admin và Moderator truy cập các use case nội dung theo policy, không tạo bản sao các bảng nghiệp vụ theo role. Moderator được xuất bản bài trực tiếp theo yêu cầu đã chốt; ma trận quyền ở mục 5 giữ các thao tác quản trị tài khoản cho Admin. Dashboard là tập hợp truy vấn, không có bảng dashboard riêng.

Kanji và Curriculum có bảng liên kết vocabulary_kanji dùng FK thật. Bản local dùng một DbContext nên giao dịch qua các module có thể thực hiện trong cùng PostgreSQL transaction.

## 4. Tổ chức repository dự kiến

```text
kotoba/
  frontend/
    src/
      app/                 # router, providers, app shell
      features/
        auth/
        lessons/
        kanji/
        practice/
        review/
        learning/
        ai/
        admin/
      shared/              # UI dùng chung, HTTP client, utilities
  backend/
    src/
      Kotoba.Domain/
      Kotoba.Application/
      Kotoba.Infrastructure/
      Kotoba.Api/
    tests/
      Kotoba.UnitTests/
      Kotoba.IntegrationTests/
  docs/
    architecture.md
    database-design.md
    kotoba.dbml
  .github/workflows/
  compose.yaml
  README.md
```

KOT-01 đã tạo frontend và bốn project backend theo cây trên. Thư mục feature, tests, workflow và compose sẽ thêm khi có chức năng tương ứng; chưa có các phần đó ở thời điểm skeleton. Bên trong mỗi project backend tổ chức theo feature để tìm use case nhanh.

Application hiện chia `Authentication/` thành `Interfaces/` (IUserRegistration), `Register/` (request, validator, use case, result, status), `Login/` (LoginRequest) và `Shared/` (AuthInputLimits, AuthResponse, AuthUserResponse); namespace khớp thư mục. Các feature mới như Lessons/Kanji/Reviews dùng cùng hướng chia theo use case khi có code thực tế. Interface riêng feature nằm trong Interfaces của feature; chỉ đưa contract dùng chung nhiều feature vào Common/Interfaces khi phát sinh nhu cầu, không gom mọi interface toàn Application vào một thư mục hoặc tạo folder rỗng trước.

### Phụ thuộc giữa các project

- Domain: entity, enum, quy tắc có thể kiểm tra độc lập; không phụ thuộc EF Core/Identity/HTTP.
- Application → Domain: use case, DTO, validation, interfaces `ICurrentUser`, `IFileStorage`, `IAiTutor`, persistence abstractions cần thiết.
- Infrastructure → Application, Domain: DbContext/mappings/migrations, Identity, file storage, AI provider adapter.
- API → Application, Infrastructure: **Controllers**, MVC action filters, middleware, auth configuration và dependency injection. Quyết định người dùng 2026-12-09: đã chuyển HTTP layer từ Minimal API sang Controllers, giữ URL/method/DTO/status/cookie/policy; xem controllers.md. Các ticket mới tiếp tục hướng Controller, không dựng lại MapGet/MapPost.
- Infrastructure tự đăng ký implementation qua `DependencyInjection.AddInfrastructure(configuration)`: `Configuration/DatabaseConfiguration` quản lý PostgreSQL/DbContext; `IdentityConfiguration` quản lý Identity/password/store/principal/seeder/invalidator; `TokenConfiguration` quản lý JwtOptions validation và issuer/session validator. Đây là đăng ký dịch vụ, khác với EF entity mappings trong `Persistence/Configurations/`.
- API giữ phần HTTP và host trong `Configuration/`: AuthenticationConfiguration cấu hình JWT bearer/OnTokenValidated; AuthorizationConfiguration đăng ký permission policies; IdentitySeedingConfiguration quyết định có chạy seed theo flag/Development hay không rồi gọi seeder Infrastructure. `Program.cs` gọi AddInfrastructure, đăng ký HTTP authentication/authorization và điều phối startup/middleware/routes. Infrastructure không tham chiếu API/WebApplication hoặc JWT bearer.
- ErrorHandlingConfiguration đăng ký ApiExceptionHandler/ProblemDetails, bật ThrowOnBadRequest; middleware bù empty 415. Program ghép cấu hình/middleware, exception handler trước auth/endpoints. HTTP tests đã kiểm malformed JSON/empty/null/415/fault500 generic, không leak input/exception.
- Application chứa DTO, giới hạn/annotations, role/permission rules và RegisterUseCase điều phối normalize/validate trước khi gọi IUserRegistration. `DependencyInjection.AddApplication()` đăng ký scoped RegisterUseCase, sử dụng Microsoft.Extensions.DependencyInjection.Abstractions 10.0.15. API gọi AddApplication và AddInfrastructure khi startup; Infrastructure map scoped IUserRegistration sang UserRegistration. Bốn registration integration cases đã resolve use case qua DI (kể cả child host fault/race). Application không phụ thuộc Identity/EF/HTTP.
- Application không nhận `HttpContext` hoặc trả `IActionResult`.
- Không bắt buộc MediatR, generic repository hoặc một interface cho mọi class. Chỉ trừu tượng hóa phần có lý do như AI và file storage.
- ApplicationUser ở Infrastructure kế thừa `IdentityUser<Guid>`; entity nghiệp vụ giữ `UserId` kiểu Guid, không kéo Identity vào Domain. Infrastructure cấu hình FK tới ApplicationUser.
- Identity cần cấu hình model/user store/principal factory đồng bộ để bỏ persisted user claims và giữ role claims; không chỉ xóa bảng khỏi migration. Giữ password hashing, Google login, security stamp và quản lý role/role claims của Identity.

## 5. Luồng nghiệp vụ quan trọng

### Đăng nhập và phân quyền

- Email/password và Google cùng quy về một ApplicationUser.
- Liên kết Google dựa trên `(login_provider, provider_key)` trong Identity. Không tự gộp hai tài khoản chỉ vì email trùng; yêu cầu người dùng xác thực tài khoản hiện có để liên kết.
- Access token sống ngắn; frontend giữ trong memory. Refresh token ngẫu nhiên lưu trong HttpOnly cookie; database chỉ lưu SHA-256 hash và metadata thu hồi/rotation.
- Refresh một lần tạo token mới và thu hồi token cũ trong cùng transaction. Tái sử dụng token đã rotation sẽ thu hồi cả token family.
- Đã có HTTPS local frontend/backend, exact credentialed CORS và kiểm HTTPS + Origin cho login/refresh/logout. Cookie __Host-kotoba-refresh HttpOnly/Secure/Strict, family tuyệt đối 7 ngày; JWT 15 phút. Session mutations khóa hàng user trong transaction; snapshot stamp family trong user_tokens, không thêm schema. Frontend phải điều phối refresh vì replay thu hồi cả family. Xem auth-api.md cho chi tiết.
- Tài khoản bị khóa không được tiếp tục refresh hoặc truy cập học liệu. Với một API local, kiểm tra trạng thái active/security stamp cho authenticated requests; không chỉ dựa vào role có trong JWT cũ.
- Role: Learner, Moderator, Admin. Đăng ký mới luôn nhận Learner; client không được chọn/gửi role để tự nâng quyền. Seed ba role; tạo admin bằng công cụ/config local, không commit mật khẩu.
- Giữ role_claims, bỏ user_claims. Quyền được gán cho role, người dùng nhận hợp quyền từ các role của mình; v1 không có ghi đè quyền trực tiếp cho từng user. user_logins/user_tokens vẫn giữ cho chức năng Identity tương ứng.
- Đề xuất role_claims lưu `claim_type=permission`, `claim_value` là mã quyền như `learning.use`, `content.draft.write`, `content.publish`, `users.manage`, `roles.manage`. Mã quyền nằm trong allowlist ở application; policy kiểm tra permission và thêm điều kiện tài nguyên khi cần.
- JWT có claim định danh chuẩn, tên role và các permission từ role_claims đã loại trùng. Không có bảng user_claims không có nghĩa JWT không được chứa claim. Không lấy quyền trực tiếp từ payload do frontend gửi.
- Role không tự kế thừa nhau. Seed permissions học cho cả Learner/Moderator/Admin; quyền biên soạn và `content.publish` cho Moderator/Admin. Quyền quản lý tài khoản và phân role dành cho Admin.
- Phạm vi Moderator: xem và tạo/sửa nội dung Draft, upload học liệu, import vào bản nháp và xuất bản bài trực tiếp, không cần Admin duyệt. Quyền xuất bản áp dụng lesson, bài kanji và phiên bản quiz; vẫn kiểm tra dữ liệu và trạng thái course trước khi xuất bản. Quyền xuất bản không tự cấp quyền gỡ xuất bản/archive, sửa entry dùng chung đã Published, phân role, khóa tài khoản hoặc đổi cấu hình hệ thống; các quyền này giữ theo ma trận hiện tại.
- Vì từ vựng/kanji dùng chung, Moderator chỉ được sửa entry chưa tham gia bất kỳ bài xuất bản nào. Sửa entry đang xuất hiện trong bài Published cần Admin, tránh thay đổi nội dung live thông qua một lesson Draft. Không tự thêm một tầng duyệt mới hoặc bảng permission khi chưa cần.
- Tài khoản Admin/Moderator vẫn chỉ đọc ghi chú, tiến độ và hội thoại cá nhân của chính mình; vai trò nội dung không cấp quyền xem lịch sử riêng của người khác.
- Đề xuất chỉ Admin được cấp/thu hồi Moderator/Admin và sửa role permissions. Thay user-role phải cập nhật SecurityStamp và thu hồi refresh sessions của user; thay role_claims phải áp dụng cho mọi user thuộc role bị ảnh hưởng. Thực hiện trong transaction phù hợp với quy mô local v1. JWT cũ bị từ chối theo kiểm tra stamp/trạng thái đã mô tả; kiểm tra trường hợp tự thu hồi quyền quản trị của Admin hoạt động cuối cùng trước khi cho lưu.
- Khi implementation: sau base.OnModelCreating, loại entity IdentityUserClaim và các mapping liên quan, giữ nguyên IdentityRoleClaim/RoleStore. Dùng user store không truy vấn entity user claim đã bỏ và principal factory tạo định danh/roles + đọc RoleManager.GetClaimsAsync cho các role. Không gọi base.GenerateClaimsAsync nếu nó vẫn đọc UserManager.GetClaimsAsync. Những user-claim APIs phải được vô hiệu hoặc triển khai rõ là không hỗ trợ; role-claim APIs vẫn hoạt động. Kiểm tra login password/Google, refresh, role/permission claims, đổi role/role permission và SignInManager.
- Mỗi truy vấn dữ liệu cá nhân lấy UserId từ người dùng đã xác thực. Không tin UserId do frontend gửi.

### Biên soạn và xuất bản

- Course, Lesson, KanjiLesson có Draft/Published và archived_at.
- Vocabulary và Kanji là thư viện dùng chung, không có xuất bản riêng. Người học chỉ xem một entry nếu entry đó được liên kết tới ít nhất một lesson/kanji lesson đã xuất bản trong course đã xuất bản và chưa archive. Scope biên soạn Moderator phải kiểm tra tất cả các liên kết này khi sửa entry dùng chung.
- Từ vựng/kanji chưa liên kết bài đã xuất bản chỉ người có quyền biên soạn phù hợp (Admin/Moderator theo ma trận quyền) nhìn thấy. Từ đã archive không được thêm vào bài mới.
- Xuất bản kiểm tra toàn bộ liên kết, file, ví dụ và dữ liệu bắt buộc. Archive nội dung đang dùng phải kiểm tra tác động; không làm bài đang xuất bản thiếu nội dung.
- Quiz có cơ chế phiên bản riêng, xem database-design.md.
- Có thể cập nhật trực tiếp nội dung học của một lesson đã xuất bản trong v1. Chưa có cơ chế duyệt và lưu phiên bản toàn bộ giáo trình. Phiên bản đề kiểm tra vẫn bất biến.
- Không tự biến PDF thành lesson. Admin biên soạn hoặc import dữ liệu có cấu trúc, đối chiếu PDF rồi xuất bản.

### Làm bài

1. Chọn quiz của lesson đã xuất bản.
2. Backend tạo attempt gắn với quiz_version cụ thể và trả câu hỏi/đáp án lựa chọn, không trả cờ đúng, đáp án điền từ hoặc giải thích trước khi nộp.
3. Backend lưu từng câu trả lời; kiểm tra câu hỏi thuộc đúng đề và option thuộc đúng câu.
4. Nộp bài: khóa logic bằng concurrency token, chấm toàn bộ ở backend rồi lưu score và SubmittedAt trong một transaction.
5. Nộp lại cùng attempt trả lại kết quả cũ. Muốn làm lại phải tạo attempt mới.
6. Xem điểm gần nhất/cao nhất từ các attempt đã nộp. So sánh bằng phần trăm, hiển thị phiên bản và số câu; không so raw points của hai đề dài khác nhau.
7. Câu sai có gắn VocabularyId cho phép người học thêm từ đó vào lịch ôn. Không ép toàn bộ câu sai thành flashcard tự động.

### Ôn tập

- Một user có tối đa một ReviewCard cho một từ và một card cho một kanji. Một card chỉ trỏ một trong hai đối tượng.
- Card được tạo khi người học bấm thêm vào ôn tập/đánh dấu đã học; xem một trang không tự tạo hàng trăm card.
- Lịch đến hạn truy vấn bằng UTC; hiển thị và thống kê ngày học theo timezone của user.
- Ôn theo lesson lọc card bằng bảng liên kết lesson_vocabulary hoặc kanji_lesson_items, không nhân đôi card.
- Mỗi lần trả lời tạo ReviewLog và cập nhật card trong cùng transaction; ClientEventId chống gửi lặp, Version chống ghi đè từ hai tab.
- Thuật toán v1 là quy tắc khoảng cách đơn giản có version, chưa tuyên bố triển khai SM-2/FSRS. Xem bảng lịch trong database-design.md.

### AI

- Ba loại session: WritingCorrection, LessonQA, Conversation. LessonQA phải gắn lesson đã xuất bản mà user có quyền đọc.
- LessonQA lấy một lượng nội dung có giới hạn từ database làm ngữ cảnh. Câu hỏi ngoài bài được phép, phản hồi cần phân biệt phần dựa trên bài với giải thích bổ sung. V1 chưa có RAG toàn bộ PDF/vector search.
- WritingCorrection: trả câu gốc, câu sửa, giải thích; giữ text trả lời và payload có cấu trúc đã validate.
- Conversation: chủ đề + level, hội thoại từng lượt. Nhận xét cuối buổi là mặc định đề xuất đã thông báo; có thao tác giải thích/sửa một lượt.
- `IAiTutor` nhận request chuẩn hóa; hai adapter dự kiến là `GeminiAiProvider` và `OllamaAiProvider`, ánh xạ và validate kết quả về cùng định dạng. API key/model credentials nằm trong configuration/User Secrets, không nằm trong database/frontend/Git.
- Provider được chọn: Gemini, model ID `gemini-4-hydrogen`; Ollama local, model ID chọn sau. Tài liệu Google ngày 2026-12-04 liệt kê free tier cho input/output của Hydrogen. Hạn mức thực tế theo project/account phải xác minh khi cấu hình, không cố định con số trong code và không tự chuyển sang dịch vụ trả phí.
- Đề xuất Gemini là mặc định khi chạy online và Ollama là lựa chọn local. Đây là quy tắc ưu tiên đề xuất, người dùng mới chốt hai provider, chưa chốt model Ollama hay chế độ chuyển đổi.
- Cấu hình không bí mật dự kiến: `Ai:Provider`, `Ai:Gemini:Model`, `Ai:Ollama:BaseUrl`, `Ai:Ollama:Model`, timeout và output/context limit. `Ai:Gemini:ApiKey` chỉ lấy từ User Secrets/environment. Không tạo file chứa key thật trong bước thiết kế.
- Ollama local mặc định phục vụ tại `http://localhost:11434`; local API không yêu cầu key. Chỉ chọn model đã tải về để suy luận local; Ollama cloud là dịch vụ khác và không nằm trong lựa chọn local này. Ollama là runtime, không phải tên một model.
- Backend trong Docker phải cấu hình địa chỉ tới Ollama trên host/service tương ứng, không mặc định cho rằng localhost trong container là máy host. Frontend luôn gọi backend thay vì gọi Ollama/Gemini trực tiếp.
- Ba chức năng AI đều đi qua cùng abstraction. Model local cần được đánh giá trên sửa câu Nhật, giải thích Việt, hội thoại N5/N4 và đầu ra có cấu trúc trước khi coi là thay thế được Gemini.
- Lỗi Gemini quota/rate limit hoặc timeout được trả thành trạng thái có thể hiểu và retry có giới hạn. Không tự chuyển provider âm thầm hoặc retry toàn bộ chuỗi nhiều lần. Đề xuất đổi provider có chủ đích bằng cấu hình backend trong v1; khi đổi giữa hội thoại cần thông báo rõ và xác nhận trước nếu việc đổi làm nội dung local được gửi tới cloud.
- Khi Gemini chưa có key, có thể chọn Ollama nếu đã chạy và có model; nếu provider đang chọn chưa sẵn sàng thì UI báo chưa cấu hình/không kết nối được, những chức năng học khác vẫn dùng được. Không tạo phản hồi giả như AI thật.
- Mỗi session chỉ có một request đang xử lý. UserMessage, AIRequest được lưu trước khi gọi; thành công mới ghi AssistantMessage. Thất bại lưu trạng thái/lỗi ngắn để thử lại.
- ClientRequestId chống gửi trùng. Retry sau lỗi dùng cùng user message và ClientRequestId mới; không ghi thêm bản sao câu hỏi.
- Giới hạn lượt theo user và ngày UTC bằng ai_requests; cấu hình server quyết định hạn mức sau khi chọn provider. Đặt chỗ lượt trong transaction ngắn, serialize theo user, không giữ transaction khi gọi AI.
- Mọi request đã được chấp nhận đều tính vào hạn mức chống lạm dụng, kể cả provider trả lỗi; cùng ClientRequestId không tính hai lần. Đây là số lượt của ứng dụng, không phải hóa đơn provider.
- Request bị treo phải được đánh dấu Failed/Interrupted khi hết timeout hoặc khi ứng dụng khởi động lại, để giải phóng session.
- Nội dung PDF, lesson và tin nhắn là dữ liệu học tập, không phải lệnh cấp quyền. Không gửi file cá nhân ngoài ngữ cảnh được chọn tới provider.

### File và import

- Backend sinh storage_key, chỉ đọc file dưới storage root cấu hình; không nhận filesystem path tùy ý từ client.
- Tất cả file học nằm ngoài wwwroot, tải qua cơ chế đã xác thực. Biết tên file không đồng nghĩa có quyền truy cập.
- File của bản nháp/import chỉ người có quyền biên soạn/upload/import phù hợp được xem. Asset đã liên kết học liệu xuất bản mới được cấp cho learner.
- Audio hỗ trợ range request; transcript là tùy chọn và chỉ hiển thị khi admin đã nhập. Không suy ra transcript từ tên file.
- Import đầu tiên hỗ trợ vocabulary, kanji và câu hỏi trong một draft quiz version. Grammar nhập qua form. Đây là phạm vi đề xuất để vừa thời gian.
- Import: upload → parse/validate → preview lỗi theo dòng → confirm → revalidate → commit toàn bộ hoặc rollback. Không lưu một phần dòng hợp lệ.
- Target: Vocabulary → Lesson, Kanji → KanjiLesson, Questions → draft QuizVersion. Context phải đúng course và còn tồn tại tại thời điểm confirm.
- V1 CreateOnly: không ghi đè nội dung cũ bằng import. File mẫu có khóa dòng; cảnh báo khi tên/reading trùng để admin quyết định trước khi import.
- ImportJobs giữ report JSONB có giới hạn số dòng, không thêm bảng cho từng cell. File gốc nằm trong MediaAssets với quyền admin.
- Lưu file và transaction DB không nguyên tử: stage file trước, finalize metadata khi thành công, dọn file stage/orphan theo mốc thời gian nếu thất bại.

## 6. Độ ưu tiên triển khai

Kế hoạch theo tuần, 34 ticket và tiêu chí hoàn thành được ghi trong [backlog.md](backlog.md). Ước lượng 92 giờ thực hiện + 20 giờ dự phòng; mục tiêu 8 tuần cần gần mức 2 giờ/ngày.

| Chặng | Kết quả dùng được |
| --- | --- |
| 1 | Solution, database, Identity, tài khoản và phân quyền |
| 2 | Admin nhập một lesson; learner đọc lesson, từ, ngữ pháp, kanji và audio |
| 3 | Bốn dạng câu hỏi, làm bài/chấm điểm, xem kết quả và lịch sử |
| 4 | Tiến độ, ghi chú, flashcard và lịch ôn |
| 5 | Import và đủ 5 lesson mẫu |
| 6 | Tích hợp ba chức năng AI, xử lý lỗi và quota |
| 7 | Kiểm thử các luồng quan trọng, hoàn thiện UI, Docker/CI/README và demo |

Đây là thứ tự phụ thuộc, chưa phải cam kết lịch từng tuần. Hạn mức API Gemini, phần cứng/model Ollama và công sức nhập nội dung là những biến số chính của kế hoạch.

## 7. Frontend skills đã được yêu cầu

Hướng giao diện đã chọn: **Playful Japanese** và mascot **Shiba** (2026-12-05), xem [theme và ảnh tham chiếu](design/theme.md). Thay cáo trong Dashboard phác thảo bằng Shiba; tên riêng chưa chốt.

- frontend-design: định hướng và tính nhất quán của giao diện.
- ui-ux-pro-max: thiết kế hệ thống UI, tương tác và responsive.
- web-design-guidelines: review accessibility và trải nghiệm.
- vercel-react-best-practices: component, fetching, render và hiệu năng phù hợp React SPA. Không áp dụng máy móc quy tắc riêng Next.js vào frontend React này.

## 8. Tài liệu tham chiếu

- [Microsoft — Identity model customization](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/customize-identity-model)
- [Microsoft source — default principal factory reads persisted user and role claims](https://github.com/dotnet/aspnetcore/blob/main/src/Identity/Extensions.Core/src/UserClaimsPrincipalFactory.cs)
- [Microsoft — EF Core concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency)
- [Npgsql — Type mapping](https://www.npgsql.org/efcore/mapping/general.html)
- [Npgsql — Date/time handling](https://www.npgsql.org/doc/types/datetime.html)
- [PostgreSQL — Constraints](https://www.postgresql.org/docs/current/ddl-constraints.html)
- [OWASP — OAuth2](https://cheatsheetseries.owasp.org/cheatsheets/OAuth2_Cheat_Sheet.html)
- [Google — Gemini 4 Hydrogen và model ID](https://aistudio.google.com/docs/models/gemini-4-hydrogen)
- [Google — Gemini API pricing, Hydrogen free tier](https://aistudio.google.com/docs/pricing#gemini-4-hydrogen)
- [Ollama — local/cloud authentication](https://docs.ollama.com/api/authentication)
- [Ollama — API introduction và base URLs](https://docs.ollama.com/api/introduction)

### KOT-17 — personal learning

`PersonalLearningController → PersonalLearningUseCases → IPersonalLearningStore` giữ validation ở Application, EF/transaction ở Infrastructure. Store dùng owner từ JWT, Version riêng từng note/progress và gate session/permission/publication trong cùng transaction. Không dùng progress để khóa bài. Reader dùng chung PersonalLearning cho hai loại bài; note chỉ thuộc lesson tiếng Nhật theo schema v1, autosave tuần tự và dừng khi lỗi/xung đột. Contract và lệnh kiểm tra: [personal-learning-api.md](personal-learning-api.md).

Bổ sung theo yêu cầu 2026-12-11: progress giữ completed_sections cho từng owner/lesson; phần trăm lesson tính từ các phần có nội dung, phần trăm course lấy trung bình các lesson Published/unarchived. GET course personal tổng hợp toàn khóa (không theo paging/search), hiển thị số bài hoàn thành/tổng bài và tính cả phần bài đang học. Không lưu tổng hợp trùng vào DB. Cả reader tiếng Nhật, kanji và lộ trình khóa dùng progress bar native có nhãn; đánh dấu section dùng cùng Version của progress.

Yêu cầu Kanji follow-up 2026-12-11 thay giới hạn notes v1: ghi chú Kanji có bảng user_kanji_lesson_notes và route owner/version tương đương Japanese. Learner navigation chung Bài học; LessonMap dùng base path riêng theo kind, Kanji reader dùng tab từng chữ và shared floating note per lesson.
