# Kotoba

Nền tảng học tiếng Nhật theo bài học, kết hợp từ vựng, ngữ pháp, kanji, bài tập nghe, flashcard và AI hỗ trợ học tập.

**Trạng thái:** KOT-01–09 Done, tuần 1–2 hoàn tất theo gate local: Identity/Google OAuth, React auth/phiên, quản trị tài khoản và design system/layout responsive. Đạt 26 unit + 152 integration tests, 11 UI foundation tests và build/lint. Workflow CI đã lint và kiểm các lệnh local; kết quả CI trên GitHub cần xem ở tab Actions, tách biệt với kiểm chứng local. Xem [CI KOT-09](docs/ci.md), [design system](docs/design/design-system.md), [quản trị KOT-08](docs/admin-accounts.md) và [progress](docs/progress.md). Chưa bắt đầu tuần 3.

## Công nghệ đã chọn

| Thành phần | Lựa chọn |
| --- | --- |
| Frontend | React + TypeScript |
| Backend | ASP.NET Core Web API — Controllers |
| Database | PostgreSQL, EF Core Code First, Npgsql |
| Xác thực | ASP.NET Core Identity tùy chỉnh, JWT, refresh token, Google OAuth |
| Phân quyền | Learner, Moderator, Admin; quyền theo role_claims, không có user_claims |
| AI | Gemini API và Ollama local qua backend adapters |
| File | Lưu local khi phát triển, database giữ metadata/storage key |

## Phạm vi dự kiến

- Học tự do theo lesson sau khi đăng nhập; mỗi tài khoản có tiến độ và ghi chú riêng.
- Từ vựng có cách đọc, nghĩa, ví dụ và bản dịch; kanji có lộ trình riêng, liên kết hai chiều với từ vựng.
- Nghe hiểu nằm trong từng lesson: audio dùng chung cho nhóm câu, chọn hình/đáp án, đúng–sai và điền từ. Người học được nghe lại, trả lời cả nhóm rồi nộp để xem kết quả.
- Bài tập được chấm ở backend; phiên bản đề giữ nguyên lịch sử kết quả khi nội dung được cập nhật.
- Flashcard và lịch ôn riêng cho người học.
- AI sửa câu, giải thích theo lesson và hội thoại bằng văn bản.
- Quản trị nội dung, upload học liệu, import CSV/Excel có preview. Moderator được xuất bản bài trực tiếp.

Phạm vi dữ liệu mẫu ban đầu tập trung vào những bài học nền tảng; thương hiệu và landing page không đóng khung sản phẩm trong một cặp cấp độ.

## Giao diện

Theme đã chọn: **Playful Japanese**, màu coral–teal và mascot **Shiba**.

![Mascot Shiba của Kotoba](docs/design/kotoba-shiba-concept-2026-12-05.png)

Login/register đã triển khai mẫu **Góc bàn học** với Shiba, hiệu ứng gió có bật/tắt và lời chào tiếng Nhật theo giờ thiết bị. [Thiết kế login](docs/design/login-study.md). Landing page vẫn là phác thảo.

## Tài liệu

- [Bắt đầu: setup, chạy và test cho thành viên mới](get-started-setup.md)
- [Yêu cầu sản phẩm v1 và phạm vi cộng tác](requirement.md)
- [Kiến trúc và module](docs/architecture.md)
- [Controllers và HTTP pipeline](docs/controllers.md)
- [Thiết kế database và ràng buộc nghiệp vụ](docs/database-design.md)
- [Sơ đồ DBML](docs/kotoba.dbml)
- [Backlog 8 tuần, 34 ticket](docs/backlog.md)
- [Theme và mascot](docs/design/theme.md)
- [Design system và layout](docs/design/design-system.md)
- [CI và kiểm thử nền](docs/ci.md)
- [Kiểm tra nguồn bài tập nghe](docs/listening-source-review.md)
- [Tiến độ và bàn giao](docs/progress.md)
- [Hướng dẫn các chat theo tuần](docs/session-guide.md)

Schema phần nghe đang cần cụ thể hóa nhóm câu hỏi và hình ảnh theo báo cáo nguồn trước khi tạo entity/migration tương ứng.

## Tổ chức repository

```text
frontend/            # React + TypeScript + Vite
backend/Kotoba.slnx   # Solution .NET 10
backend/src/         # Domain, Application, Infrastructure, API
docs/                # Thiết kế, kế hoạch và các quyết định
```

### Môi trường

- .NET SDK 10.0.400 hoặc feature band mới hơn trong nhánh 10.0 (theo `global.json`).
- Node.js 26.x và npm 11.x: đã kiểm tra với Node 26.14.0/npm 11.21.3.
- Docker Desktop với Linux Engine và Docker Compose; PostgreSQL 17 trong container, bind `127.0.0.1:5433`. PostgreSQL cài trực tiếp trên host không thay thế database Compose này.

Chạy các lệnh dưới đây từ thư mục gốc repository. Build không cần connection string; chạy API và EF tooling cần cấu hình local bên dưới.

### Build và kiểm tra

```powershell
dotnet build backend/Kotoba.slnx --configuration Release -m:1 --disable-build-servers
npm --prefix frontend ci
npm --prefix frontend run build
npm --prefix frontend run lint
```

`-m:1 --disable-build-servers` giúp build ổn định trong môi trường Windows sandbox đã kiểm tra. Lần cài dependency đầu cần truy cập npm; `package-lock.json` cố định phiên bản dùng bởi `npm ci`. TypeScript bật strict mode; backend coi compiler warnings là lỗi.

### Chạy local

Tạo `.env` ở root, không commit file này:

```dotenv
POSTGRES_DB=kotoba_dev
POSTGRES_USER=kotoba_dev
POSTGRES_PASSWORD='THAY_BANG_MAT_KHAU_LOCAL'
```

Thay placeholder bằng mật khẩu local. Mở Docker Desktop, chờ Linux Engine sẵn sàng rồi chạy:

```powershell
docker compose up -d --wait postgres
dotnet tool restore --tool-manifest dotnet-tools.json
dotnet dev-certs https --trust
New-Item -ItemType Directory -Force frontend/.certs | Out-Null
dotnet dev-certs https --export-path frontend/.certs/localhost.pem --format Pem --no-password
```

Đặt connection string trong .NET User Secrets của API; thay placeholder trên máy, không gửi giá trị thật vào chat/Git:

```powershell
dotnet user-secrets set 'ConnectionStrings:Kotoba' 'Host=127.0.0.1;Port=5433;Database=kotoba_dev;Username=kotoba_dev;Password=THAY_BANG_MAT_KHAU_LOCAL' --project backend/src/Kotoba.Api
```

Sau khi build Release, áp dụng migration:

```powershell
$env:DOTNET_ENVIRONMENT = "Development"
dotnet tool run dotnet-ef database update --project backend/src/Kotoba.Infrastructure --startup-project backend/src/Kotoba.Api --context KotobaDbContext --configuration Release --no-build
```

User Secrets phục vụ development và không mã hóa dữ liệu. `.env` chỉ được Compose đọc; API đọc cấu hình từ .NET configuration/User Secrets/environment. Cảnh báo Model[10626] cho IdentityUserClaim là hệ quả của việc map mặc định rồi chủ động Ignore; migration đã được review và kiểm tra live không có user_claims/passkeys.

Terminal 1:

```powershell
dotnet run --project backend/src/Kotoba.Api --launch-profile https
```

API tại `https://localhost:7041/`; root vẫn trả `Hello World!`, nhóm `/api/auth` có register/login/refresh/logout/me và Google start/link/callback. Profile cũng có HTTP 5063 nhưng cookie endpoints từ chối HTTP. CORS và Origin mặc định chỉ chấp nhận `https://localhost:5173`. Xem [hợp đồng auth](docs/auth-api.md).

Terminal 2:

```powershell
npm --prefix frontend run dev
```

Mở `https://localhost:5173/` hoặc `/login`, `/register`; có phiên sẽ tự về `/learn`. Vite dùng cổng cố định và chứng chỉ vừa export, báo lỗi nếu cổng bận. PEM/key chỉ ở local và được gitignore; production build không cần chứng chỉ. VITE_API_ORIGIN mặc định dev HTTPS API 7041, production mặc định cùng origin; xem frontend/.env.example. Dừng mỗi tiến trình bằng Ctrl+C.

Google Web client redirect `https://localhost:7041/signin-google`, lưu `Authentication:Google:ClientId`/`ClientSecret` trong User Secrets của API. UI chính có nút Google và liên kết ở `/account`; callback thuộc React. Harness KOT-06 tại `/__oauth-check` chỉ là công cụ dev, không điều phối cùng app. Hướng dẫn, tests và giới hạn: [Google OAuth](docs/google-oauth.md), [phiên frontend](docs/frontend-auth.md).

### Prerequisite auth và kiểm thử

API cần `Jwt:SigningKeyBase64` trong User Secrets (ít nhất 32 byte ngẫu nhiên). Nếu chưa cấu hình, tạo trên máy bằng lệnh dưới; không thay key đã có chỉ để chạy lại ứng dụng:

```powershell
dotnet user-secrets set 'Jwt:SigningKeyBase64' ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))) --project backend/src/Kotoba.Api
```

Seed roles/permissions có chủ đích, ứng dụng thoát sau seed; không tự seed trong request:

```powershell
dotnet run --project backend/src/Kotoba.Api --launch-profile https -- --SeedIdentity=true
```

Integration tests đổi database trong cấu hình sang `kotoba_rebuild_check`, guard tên DB trước ghi và cleanup dữ liệu riêng. Database này phải tồn tại và đã áp dụng `InitialIdentity`; test không tự migrate, không ghi `kotoba_dev`. Browser test cần Node, `npm --prefix frontend ci`, Chrome đã cài, certificate đã trust/export và cổng 5174 trống. Dừng API dev trước build (DLL lock Windows) và dừng Vite dev (command-lock Vite 8). Tests tự khởi động/dừng Vite 5174 và Kestrel HTTPS cổng động.

```powershell
dotnet test backend/Kotoba.slnx -c Release --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false
```

Chỉ chạy browser: thêm `--filter 'Category=Browser'`. Bỏ browser có chủ đích: thêm `--filter 'Category!=Browser'` và ghi rõ phạm vi khi báo kết quả. Test browser không bỏ kiểm lỗi TLS. Kiểm chứng hiện tại: 26 unit + 152 integration passed, 0 failed/0 skipped; frontend build/lint đạt.

### Vì sao chia bốn project backend?

- **Domain**: quy tắc nghiệp vụ, không tham chiếu EF Core/Identity/HTTP.
- **Application → Domain**: use case và interface cần cho nghiệp vụ.
- **Infrastructure → Application** (và Domain qua tham chiếu bắc cầu): triển khai lưu trữ, Identity, AI khi tới ticket tương ứng.
- **API → Application + Infrastructure**: nhận HTTP request và đăng ký dependency injection.

Infrastructure có Identity/EF/JWT/session implementations. Application có DTO, validation và use cases register/login, interfaces cho persistence; không phụ thuộc Identity/EF/HTTP. API giữ HTTP binding/status/cookie/CORS; Program chỉ ghép cấu hình và middleware.

KOT-02 đã kiểm chứng cùng migration trên `kotoba_dev` và database trống riêng `kotoba_rebuild_check`, mỗi database có bảy bảng thiết kế + __EFMigrationsHistory. KOT-04 dùng lại schema, lưu snapshot stamp theo family trong user_tokens; không có migration mới. Mặc định BE vẫn hướng dẫn người dùng tự gõ; phần KOT-04 còn lại được agent code theo yêu cầu cụ thể.

## Dữ liệu local và secrets

PDF/audio nguồn, file upload, database data, API key và OAuth secrets không nằm trong repository. Đưa cấu hình bí mật vào environment hoặc .NET User Secrets khi triển khai; chỉ commit file mẫu không có giá trị thật.

Prototype HTML/Sites cũ, các bản phác thảo AWS cũ, output và file tạm đã được dọn khỏi workspace. Các mẫu theme, mascot và landing page đã chọn được giữ trong `docs/design/`. `.gitignore` tiếp tục bỏ qua những thư mục tạm này nếu công cụ tạo lại sau này.
