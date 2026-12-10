# Kotoba — Setup cho thành viên mới

Cập nhật: **2026-12-10**. Hướng dẫn dùng **Windows + PowerShell**, chạy từ thư mục gốc repo trừ khi có ghi khác.

Mục tiêu: clone source → chạy PostgreSQL → cấu hình API/HTTPS → migrate/seed → chạy web → test → bắt đầu phát triển.

> Source mới nhất có thể đang nằm trên branch tính năng và chưa push. Hai thành viên cần thống nhất branch/commit sẽ dùng. Clone `main` chỉ nhận những gì đã push lên `main`, không nhận thay đổi chưa commit trên máy người khác.

## 1. Cài công cụ

| Công cụ | Phiên bản/công dụng |
| --- | --- |
| Git + Git LFS | Clone code và học liệu lớn trong `resource/` |
| .NET SDK | Theo `global.json`: 10.0.400, cho phép feature band mới hơn trong nhánh 10.0 |
| Node.js + npm | Node 26.x theo `.node-version`; npm 11.x theo môi trường đã kiểm chứng |
| Docker Desktop | Linux containers và Docker Compose, chạy PostgreSQL 17 |
| Google Chrome | Các browser test local hiện dùng channel `chrome` |
| IDE | VS Code, Visual Studio hoặc Rider tùy người dùng |

Không cần cài PostgreSQL trực tiếp trên Windows, Python, Ollama hoặc API key AI để bắt đầu chạy web/auth và phát triển nội dung.

Mở PowerShell mới sau khi cài, kiểm tra:

```powershell
git --version
git lfs version
dotnet --list-sdks
node --version
npm --version
docker version
docker compose version
```

Docker Desktop phải đang chạy Linux Engine; `docker version` phải đọc được cả client và server. Nếu được yêu cầu WSL 2/virtualization, hoàn tất cấu hình Docker Desktop trước khi tiếp tục.

## 2. Clone và chọn branch

Chọn thư mục cha trên máy bạn, không cần dùng đúng ổ D như máy tác giả:

```powershell
git lfs install
git clone https://github.com/MJoy1410/kotoba.git
Set-Location kotoba
git status
git branch --show-current
git log -1 --oneline
```

Nếu nhóm thống nhất làm từ branch khác, fetch và chuyển đúng branch đó trước các bước tiếp theo. Không dùng force/reset để xử lý thay đổi local chưa hiểu rõ.

Tải học liệu LFS nếu cần đọc PDF/audio:

```powershell
git lfs pull
git lfs ls-files
```

Học liệu lớn, cần mạng và quyền đọc repo/LFS. Nếu PDF/audio chỉ là file text ngắn bắt đầu bằng `version https://git-lfs.github.com/spec/v1`, đó là pointer chưa tải binary. Chạy auth/build/unit test không cần tải hết học liệu; trường hợp quota/quyền LFS chưa sẵn sàng vẫn có thể làm phần code độc lập.

## 3. Restore dependencies và build

Từ root có `README.md`, `compose.yaml`, `backend/`, `frontend/`:

```powershell
dotnet --version
dotnet tool restore --tool-manifest dotnet-tools.json
dotnet restore backend/Kotoba.slnx
dotnet build backend/Kotoba.slnx -c Release --no-restore -m:1 --disable-build-servers
npm --prefix frontend ci
npm --prefix frontend run lint
npm --prefix frontend run build
```

Giữ lockfile, không thay `npm ci` bằng cập nhật dependency để chữa lỗi setup. Nếu thiếu SDK phù hợp, cài theo `global.json`; không sửa file này chỉ cho vừa máy mình. Chỉ có một tool manifest ở root: `dotnet-tools.json`.

## 4. Tạo database phát triển

Tạo file **`.env` tại root** bằng editor, nội dung mẫu:

```dotenv
POSTGRES_DB=kotoba_dev
POSTGRES_USER=kotoba_dev
POSTGRES_PASSWORD='THAY_BANG_MAT_KHAU_LOCAL'
```

Thay placeholder bằng mật khẩu riêng trên máy. Các lệnh sau giả sử giữ tên DB/user như mẫu. `.env` đã gitignore; không gửi file hoặc mật khẩu thật lên Git/chat.

```powershell
docker compose up -d --wait postgres
docker compose ps
```

PostgreSQL lắng nghe ở **127.0.0.1:5433** trên máy host, cổng 5432 bên trong container. API chạy trực tiếp trên Windows nên dùng cổng **5433**.

`.env` được Compose đọc, **không tự trở thành cấu hình .NET**. Thiết lập connection string riêng cho API:

```powershell
dotnet user-secrets set 'ConnectionStrings:Kotoba' 'Host=127.0.0.1;Port=5433;Database=kotoba_dev;Username=kotoba_dev;Password=THAY_BANG_MAT_KHAU_LOCAL' --project backend/src/Kotoba.Api
```

Thay mật khẩu cho khớp `.env`; nếu dùng ký tự đặc biệt của connection string thì cần quote giá trị theo cú pháp Npgsql. User Secrets thuộc user/máy hiện tại, không đi theo Git và không được mã hóa.

## 5. JWT và HTTPS local

Chỉ tạo JWT signing key **một lần trên máy mới**; không chạy lại để thay key đang dùng mỗi lần mở project:

```powershell
dotnet user-secrets set 'Jwt:SigningKeyBase64' ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))) --project backend/src/Kotoba.Api
```

Trust certificate localhost, chấp nhận hộp thoại hệ điều hành nếu xuất hiện, rồi export cho Vite:

```powershell
dotnet dev-certs https --trust
New-Item -ItemType Directory -Force frontend/.certs | Out-Null
dotnet dev-certs https --export-path frontend/.certs/localhost.pem --format Pem --no-password
```

Cần có `frontend/.certs/localhost.pem` và `localhost.key`; cả hai chỉ ở local. Không dùng chứng chỉ/private key của thành viên khác. Nếu lệnh export báo file đã tồn tại, kiểm tra chứng chỉ hiện tại trước khi ghi lại.

Không cần tạo `frontend/.env.local` cho mặc định. Khi cần khai báo tường minh, tạo file đó từ `frontend/.env.example` với:

```dotenv
VITE_API_ORIGIN=https://localhost:7041
```

## 6. Áp dụng migrations và seed roles

Chạy từ root sau build Release, với connection string dev ở User Secrets:

```powershell
$env:DOTNET_ENVIRONMENT = 'Development'
dotnet tool run dotnet-ef database update --project backend/src/Kotoba.Infrastructure --startup-project backend/src/Kotoba.Api --context KotobaDbContext --configuration Release --no-build
dotnet run --project backend/src/Kotoba.Api --launch-profile https -- --SeedIdentity=true
```

- EF áp dụng **tất cả migration có trong checkout**, không chỉ InitialIdentity. Chạy `database update` để cập nhật DB, không tạo migration mới cho việc setup.
- Seed tạo/cập nhật roles và permissions có chủ đích rồi thoát; **không tạo Admin hay lesson mẫu**.
- Kiểm tra terminal không còn `ConnectionStrings__Kotoba` trỏ DB test từ buổi trước. Environment variable có thể ghi đè User Secrets.
- Migrations tạo schema; không mang dữ liệu `kotoba_dev` của người khác sang máy bạn.

## 7. Chạy web và API

Mở hai terminal ở root repo.

**Terminal 1 — backend:**

```powershell
dotnet run --project backend/src/Kotoba.Api --launch-profile https
```

**Terminal 2 — frontend:**

```powershell
npm --prefix frontend run dev
```

Mở **https://localhost:5173/register** để đăng ký; API tại **https://localhost:7041**.

| Địa chỉ | Mục đích |
| --- | --- |
| `https://localhost:5173/login` | Đăng nhập |
| `https://localhost:5173/register` | Đăng ký Learner |
| `https://localhost:5173/learn` | Khu người học sau đăng nhập |
| `https://localhost:5173/account` | Tài khoản/liên kết Google |
| `https://localhost:5173/admin/users` | Quản trị tài khoản, cần Admin |

Giữ đúng **https + localhost + port**. Không thay web bằng `http://127.0.0.1:4174`: cookie auth và CORS hiện cấu hình cho HTTPS origin 5173, API 7041. Gốc API không phải trang quản trị; không giả định có Swagger nếu checkout chưa cấu hình.

### Tạo Admin đầu tiên trên database mới

1. Dùng web đăng ký một tài khoản email/mật khẩu của bạn.
2. Dừng API bằng Ctrl+C, chạy lệnh dưới với email vừa đăng ký:

```powershell
dotnet run --project backend/src/Kotoba.Api --launch-profile https -- --BootstrapAdmin=true --AdminBootstrap:Email='EMAIL_TAI_KHOAN_DA_DANG_KY'
```

3. Lệnh thoát sau khi cấp quyền. Chạy lại API bình thường và đăng nhập lại.
4. Dùng `/admin/users` để cấp Moderator cho tài khoản thứ hai nếu cần kiểm tra biên soạn.

Bootstrap chỉ chạy Development, chỉ cho tài khoản có sẵn và khi DB chưa có Admin. Không dùng mật khẩu Admin của máy tác giả; repo không có tài khoản/mật khẩu mặc định. Nếu đã có Admin thì dùng quản trị tài khoản, không tự sửa DB để vượt guard.

### Kiểm tra nhanh môi trường

- Đăng ký/đăng nhập được, vào `/learn` và `/account`.
- Reload giữ được phiên, đăng xuất đưa về trạng thái chưa đăng nhập.
- Learner không dùng được `/admin/users`; Admin tạo ở bước trên truy cập được.
- DB trống có thể chưa có course/lesson: trạng thái rỗng là bình thường, không phải lỗi setup.

## 8. Google OAuth — tùy chọn khi mới setup

Email/password hoạt động khi chưa có Google credentials. Muốn kiểm tra Google thật, dùng OAuth Web client được nhóm cho phép và cấu hình:

```powershell
dotnet user-secrets set 'Authentication:Google:ClientId' 'CLIENT_ID_CUA_BAN' --project backend/src/Kotoba.Api
dotnet user-secrets set 'Authentication:Google:ClientSecret' 'CLIENT_SECRET_CUA_BAN' --project backend/src/Kotoba.Api
```

Redirect URI cần khớp **`https://localhost:7041/signin-google`**. Khởi động lại API rồi thử từ `/login`. Nếu OAuth app ở chế độ testing, tài khoản dùng thử cần được chủ OAuth project cho phép theo cấu hình project.

Phải có cả ClientId và ClientSecret hoặc không đặt cả hai; chỉ đặt một sẽ lỗi startup. Không dùng placeholder để tuyên bố Google đã hoạt động. Xem [Google OAuth](docs/google-oauth.md).

## 9. Chạy kiểm thử

Dừng API/Vite dev trước build/test để tránh khóa DLL hoặc Vite command lock trên Windows. Chạy các nhóm dưới lần lượt; không chạy nhiều integration suites đồng thời trên cùng DB test.

### 9.1 Build/lint và unit tests — không cần DB

```powershell
dotnet build backend/Kotoba.slnx -c Release -m:1 --disable-build-servers
dotnet test backend/tests/Kotoba.UnitTests -c Release --no-build --no-restore
npm --prefix frontend run lint
npm --prefix frontend run build
```

### 9.2 UI tests — API mô phỏng, không cần API/DB thật

Cài Google Chrome trên máy, để cổng **4173** trống:

```powershell
npm --prefix frontend run test:ui
npm --prefix frontend run build
```

Runner tự build/serve preview và chặn request API bằng fixtures; đây là kiểm thử UI, không chứng minh auth/DB thật đã chạy. Lệnh build cuối khôi phục bundle mặc định sau bundle dành riêng cho test. Không tự mở preview 4173 song song với suite. CI dùng Chromium theo workflow; local hiện dùng Chrome.

### 9.3 HTTP integration — PostgreSQL thật, database riêng

Suite dùng tên **`kotoba_rebuild_check`**, có cleanup dữ liệu kiểm thử; **không dùng database chứa dữ liệu học cần giữ**. Test không tự migrate schema.

Tạo DB test một lần trong cùng PostgreSQL Compose (nếu đã tồn tại thì bỏ qua bước tạo):

```powershell
docker compose exec postgres createdb -U kotoba_dev kotoba_rebuild_check
```

Ở terminal riêng, đặt connection string test tạm thời và migrate bằng cùng checkout. Thay mật khẩu giống `.env`; nếu thay tên user ở bước 4 thì sửa cả lệnh `createdb` và connection string:

```powershell
$setupPreviousConnection = $env:ConnectionStrings__Kotoba
try {
    $env:DOTNET_ENVIRONMENT = 'Development'
    $env:ConnectionStrings__Kotoba = 'Host=127.0.0.1;Port=5433;Database=kotoba_rebuild_check;Username=kotoba_dev;Password=THAY_BANG_MAT_KHAU_LOCAL'
    dotnet tool run dotnet-ef database update --project backend/src/Kotoba.Infrastructure --startup-project backend/src/Kotoba.Api --context KotobaDbContext --configuration Release --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Migration database test thất bại; chưa chạy tests.' }
    dotnet test backend/tests/Kotoba.IntegrationTests -c Release --no-build --no-restore --filter 'Category!=Browser'
    if ($LASTEXITCODE -ne 0) { throw 'Có integration test thất bại; xem output.' }
}
finally {
    $env:ConnectionStrings__Kotoba = $setupPreviousConnection
}
```

Google protocol tests dùng provider giả và signing key test, không cần Google secret thật. Cần Node/dependencies cho các fixtures. Không thay User Secrets dev sang DB test chỉ để chạy suite.

### 9.4 Browser integration HTTPS thật

Cần Chrome, Node/dependencies, certificate đã trust/export và DB test ở bước 9.3 đã migrate. Để cổng **5174** trống, dừng Vite dev 5173 trước khi chạy.

```powershell
dotnet test backend/tests/Kotoba.IntegrationTests -c Release --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false --filter 'Category=Browser'
```

Factory lấy host/user/password từ cấu hình local và đổi tên DB thành `kotoba_rebuild_check`. Nếu DB test dùng host/user khác dev, đặt env connection string test trong terminal riêng như bước 9.3. Fixtures tự mở API/Vite; không tắt TLS verification. Google browser tests dùng provider giả, khác với một lượt đăng nhập Google live.

Đọc [CI và các lớp kiểm thử](docs/ci.md) để chọn suite theo thay đổi. Số test tăng theo feature, không lấy số test trong README cũ làm yêu cầu cố định.

## 10. Học liệu, bài mẫu và file upload

- `resource/` có PDF/audio nguồn qua LFS và tài liệu chuẩn bị học liệu theo checkout. Xem [resource README](resource/README.md).
- **Nguồn PDF/audio không tự trở thành nội dung DB**. Schema mới không tự tạo lesson đã Published trên máy tác giả.
- Muốn test nội dung: tạo course/lesson Draft bằng UI quản trị, nhập dữ liệu nhỏ rồi xuất bản đúng quyền; hoặc dùng hướng dẫn script hiện có sau khi đọc kỹ target và prerequisite, như [lesson mẫu](scripts/README-lesson-one.md), [kanji mẫu](scripts/README-kanji-one.md) nếu có trong branch.
- Không tự chạy hàng loạt script seed/import chỉ vì có file trong repo. Không dùng ID/đường dẫn tuyệt đối của máy thành viên khác.
- File upload mặc định nằm ở `storage/media` ngoài webroot; có thể cấu hình đường dẫn tuyệt đối riêng bằng `Storage:RootPath` trong User Secrets. Không dùng thư mục chứa source để làm kho upload.
- Nếu chuyển dữ liệu demo giữa máy, cần thống nhất cả DB và file upload liên quan; clone Git riêng không mang theo chúng. Không commit DB dump/secrets.
- AI chưa phải prerequisite setup; chỉ cấu hình Gemini/Ollama khi tới module tương ứng.

## 11. Bắt đầu phát triển tính năng

Đọc theo thứ tự:

1. [Requirement](requirement.md): phạm vi đã chốt/còn mở.
2. [Progress](docs/progress.md): phần đang làm, bàn giao mới nhất; ưu tiên hơn trạng thái cũ trong README.
3. [Backlog](docs/backlog.md): ticket và tiêu chí nghiệm thu.
4. [Architecture](docs/architecture.md), [Controllers](docs/controllers.md), [database](docs/database-design.md).
5. Contract module liên quan, [design system](docs/design/design-system.md) và [theme](docs/design/theme.md).

Tại thời điểm viết, progress ghi KOT-01–15 Done local, tuần 4 InProgress; không có nghĩa mọi thay đổi đó đã push vào branch bạn clone. Kiểm lại Git/checkout và progress mới nhất trước khi nhận việc.

Mỗi người dùng checkout riêng. Trước khi làm, thống nhất ticket, contract API và người phụ trách migration/shared components. Ví dụ tạo branch mới từ `main` đã cập nhật, khi working tree sạch và nhóm chưa chỉ định base khác:

```powershell
git switch main
git pull --ff-only
git switch -c codex/kot-xx-ten-tinh-nang
```

Không sửa cùng ticket/migration ở hai máy mà chưa trao đổi. Backend tiếp tục Controllers → Application → Infrastructure; frontend dùng component/theme sẵn có. Chạy kiểm tra đúng phạm vi, mô tả cách kiểm chứng trong PR và cập nhật bàn giao. Có thể mở draft PR để review sớm theo workflow nhóm thống nhất.

## 12. Lỗi thường gặp

| Triệu chứng | Kiểm tra/cách xử lý |
| --- | --- |
| Không tìm thấy SDK phù hợp | `dotnet --list-sdks`; cài bản đáp ứng `global.json`, mở terminal mới |
| Docker không kết nối | Mở Docker Desktop, chờ Linux Engine; kiểm `docker version` |
| PostgreSQL connection refused | `docker compose ps`; host port phải là 5433; DB đã healthy chưa |
| Password authentication failed | Connection string phải khớp credential lúc volume DB được tạo; đổi `.env` không đổi mật khẩu trong volume đã có |
| DB test không tồn tại/thiếu bảng | Tạo `kotoba_rebuild_check` và migrate **toàn bộ** schema như bước 9.3 |
| Thiếu JWT signing key | Tạo key local ở bước 5; bảo đảm đang chạy Development |
| Vite báo thiếu PEM/key | Export certificate tại root repo, kiểm `frontend/.certs/` |
| Browser báo certificate không tin cậy | Trust dev cert, đóng/mở lại browser; không bypass TLS trong test |
| Login/CORS/cookie lỗi | Dùng `https://localhost:5173` và API 7041; kiểm VITE_API_ORIGIN, cookie và Origin |
| Google không dùng được | Setup email trước; kiểm cả hai secrets và redirect URI nếu test Google thật |
| Build báo DLL đang bị dùng | Dừng API dev rồi build lại |
| Vite command lock/port bận | Dừng tiến trình của mình dùng 5173/5174/4173, không kill tiến trình người khác |
| Chạy test xong app kết nối nhầm DB | Kiểm env `ConnectionStrings__Kotoba`; mở terminal mới hoặc khôi phục giá trị trước |
| Không có bài/tài khoản demo | DB mỗi máy độc lập; migration/clone không mang theo seed nội dung và user dev |
| PDF không mở, kích thước rất nhỏ | Kiểm Git LFS đã tải binary thật |

## 13. Dừng và chạy lại ngày hôm sau

- Ctrl+C ở terminal API và Vite.
- `docker compose stop postgres` để dừng DB, giữ dữ liệu.
- Ngày sau chạy `docker compose up -d --wait postgres`, rồi chạy API/Vite như bước 7.
- Sau pull: chạy `npm ci` nếu lockfile thay đổi, restore/build nếu backend thay đổi, áp dụng migration mới khi nhóm đã review. Không tạo lại key/secrets/tài khoản nếu đã có.
- **Không chạy `docker compose down -v` để chữa lỗi setup**: tùy chọn `-v` xóa volume database và dữ liệu local.

Hoàn tất onboarding khi: web/API chạy HTTPS, đăng ký/đăng nhập được, có quyền cần cho ticket, build/lint/unit đạt và chạy được lớp integration/UI liên quan tới phần chuẩn bị phát triển.
