# Kotoba

Nền tảng học tiếng Nhật theo bài học, kết hợp từ vựng, ngữ pháp, kanji, bài tập nghe, flashcard và AI hỗ trợ học tập.

**Trạng thái:** KOT-01–02 đã hoàn thành: skeleton .NET + React/TypeScript, PostgreSQL Compose, EF Core/Npgsql và migration Identity tùy chỉnh. KOT-03 đang triển khai; chưa có luồng đăng nhập/JWT hoặc học tích hợp. Frontend hiện hiển thị trang khởi đầu.

## Công nghệ đã chọn

| Thành phần | Lựa chọn |
| --- | --- |
| Frontend | React + TypeScript |
| Backend | ASP.NET Core Web API |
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

Ảnh là concept được chọn, chưa phải giao diện hoặc bộ asset production đã triển khai. Landing page đang được phác thảo.

## Tài liệu

- [Kiến trúc và module](docs/architecture.md)
- [Thiết kế database và ràng buộc nghiệp vụ](docs/database-design.md)
- [Sơ đồ DBML](docs/kotoba.dbml)
- [Backlog 8 tuần, 34 ticket](docs/backlog.md)
- [Theme và mascot](docs/design/theme.md)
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
dotnet tool restore
dotnet dev-certs https --trust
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

API skeleton tại `https://localhost:7041/` chỉ trả `Hello World!`; profile cũng lắng nghe HTTP 5063. Endpoint này chưa truy vấn database. HTTPS backend đã được người dùng kiểm chứng, cookie/CORS/xác thực vẫn cần triển khai.

Terminal 2:

```powershell
npm --prefix frontend run dev
```

Mở `http://localhost:5173/`. Vite dùng cổng cố định, báo lỗi nếu cổng đang bận. Frontend chưa gọi API; hai tiến trình hiện chạy độc lập. Dừng mỗi tiến trình bằng Ctrl+C.

### Vì sao chia bốn project backend?

- **Domain**: quy tắc nghiệp vụ, không tham chiếu EF Core/Identity/HTTP.
- **Application → Domain**: use case và interface cần cho nghiệp vụ.
- **Infrastructure → Application** (và Domain qua tham chiếu bắc cầu): triển khai lưu trữ, Identity, AI khi tới ticket tương ứng.
- **API → Application + Infrastructure**: nhận HTTP request và đăng ký dependency injection.

Infrastructure hiện có ApplicationUser/RefreshToken, KotobaDbContext, mapping và migration InitialIdentity. Domain/Application chưa có use case; không thêm class rỗng chỉ để lấp cấu trúc.

KOT-02 đã kiểm chứng cùng migration trên `kotoba_dev` và database trống riêng `kotoba_rebuild_check`, mỗi database có bảy bảng thiết kế + __EFMigrationsHistory. Tiếp theo là KOT-03: role/permissions, custom Identity store/principal factory, seed và policy. Phần BE được hướng dẫn theo từng bước để người dùng tự gõ code.

## Dữ liệu local và secrets

PDF/audio nguồn, file upload, database data, API key và OAuth secrets không nằm trong repository. Đưa cấu hình bí mật vào environment hoặc .NET User Secrets khi triển khai; chỉ commit file mẫu không có giá trị thật.

Prototype HTML/Sites cũ, các bản phác thảo AWS cũ, output và file tạm đã được dọn khỏi workspace. Các mẫu theme, mascot và landing page đã chọn được giữ trong `docs/design/`. `.gitignore` tiếp tục bỏ qua những thư mục tạm này nếu công cụ tạo lại sau này.
