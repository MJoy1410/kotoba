# KOT-09 — CI và kiểm tra nền

Workflow: [.github/workflows/ci.yml](../.github/workflows/ci.yml). Chạy push/PR nhánh main hoặc workflow_dispatch; chỉ quyền contents:read, timeout 15 phút/job, hủy run cũ của cùng ref. Không deploy, push artifacts/collections hoặc truy cập credential local. Actions chính thức ghim commit SHA; Node 26 theo .node-version, SDK .NET 10 theo global.json, dotnet-ef 10.0.15 theo tool manifest.

## Các lớp bằng chứng

| Lớp | Mục đích | Local gần nhất |
| --- | --- | --- |
| FE lint/build | TypeScript, bundling, lint fail nếu có warning | Đạt |
| 11 Playwright foundation tests | Responsive 320/375/768/1440, keyboard/menu/logout, error focus, modal vòng Tab/Escape/restore, loading/error/empty/404, axe | Đạt với API mô phỏng |
| 26 unit tests | Application validation/use cases | Đạt |
| 148 integration ngoài Browser | PostgreSQL thật, HTTP/security/role/Google protocol test provider/concurrency/rollback/binding | Đạt trong full regression Controller; baseline 142 trước Controller đã kiểm DB tạm migrate từ trống |
| 4 Chrome HTTPS cases | Cookie/TLS/CORS thật, Google provider giả, auth UI đa tab và admin UI | Full suite local sau chuyển Controller đạt 152 integration; không chạy trong job CI nền này |

Kết quả GitHub Actions sau push cần xem ở tab Actions của repository; trạng thái tại thời điểm bàn giao được báo trong chat. Không gọi kết quả chạy lệnh tương đương trên Windows là một run Ubuntu/GitHub xanh. Đã kiểm cú pháp bằng actionlint, không lỗi; đã kiểm hành vi các lệnh test/migration tại local. Sau khi push được người dùng yêu cầu, cần xem run đầu trên GitHub để xác nhận môi trường runner.

## Job frontend

`npm ci` → `npm run lint` → `npm run build` → `npx playwright install --with-deps chromium` → `npm run test:ui`.

`test:ui` build bundle riêng với VITE_API_ORIGIN=https://localhost:7041, rồi phục vụ preview HTTP tại **127.0.0.1:4173** và chặn mọi request tới API bằng fixture. Không có backend, cookie thật hoặc Google thật trong lớp này; token fixture được ghi rõ không phải JWT thật. Local dùng Chrome cài sẵn; CI dùng Chromium đúng version theo lockfile. Hai worker, không retry tự động để tránh che lỗi; output chỉ vào output/kot09-ui (gitignored), không trace credentials.

Vite dev vẫn HTTPS với certificate đã trust. Preview HTTP chỉ phục vụ kiểm bundle/UI trên localhost; không bypass TLS và không dùng làm môi trường auth thật. Sau `test:ui`, `dist` là test bundle có API origin được cố định; chạy lại `npm run build` để có build mặc định trước khi dùng cho mục đích khác.

```powershell
cd frontend
npm ci
npm run lint
npm run build
npm run test:ui
# Khôi phục build mặc định sau UI tests:
npm run build
```

Nếu máy chưa có Chrome, cài browser phù hợp trước khi chạy; không đặt ignoreHTTPSErrors hoặc tắt Web Locks. UI tests không đọc file mật khẩu Admin/Moderator.

## Job backend

Service PostgreSQL 17 mới, database cố định **kotoba_rebuild_check**, chỉ bind localhost runner. Service tạm dùng trust để không cần mật khẩu/secret trong workflow; đây không phải cấu hình compose/dev/production. Signing key JWT ngẫu nhiên cho từng job; Google client/secret là placeholder test, không gọi Google live.

`dotnet tool restore --tool-manifest dotnet-tools.json` → restore/build solution → EF database update vào database runner → unit → integration filter Category!=Browser. Chỉ dùng manifest ở repo root; không giữ bản trùng trong .config. Không truy cập kotoba_dev hoặc User Secrets của máy người dùng. Factory/tests guard database name trước ghi/cleanup. Node được setup vì protocol tests chạy fake Google provider HTTP bằng Node.

```powershell
dotnet tool restore --tool-manifest dotnet-tools.json
dotnet restore backend/Kotoba.slnx
dotnet build backend/Kotoba.slnx -c Release --no-restore
# Chỉ chạy migration với ConnectionStrings__Kotoba trỏ DB TEST tạm:
dotnet ef database update --project backend/src/Kotoba.Infrastructure --startup-project backend/src/Kotoba.Api --configuration Release --no-build
dotnet test backend/tests/Kotoba.UnitTests -c Release --no-build --no-restore
dotnet test backend/tests/Kotoba.IntegrationTests -c Release --no-build --no-restore --filter 'Category!=Browser'
```

Ở local, đã kiểm chuỗi migration + 142 integration trên container riêng cổng 5434, đúng tên DB test, không mount volume dev; sau đó dừng container --rm. Không sửa schema/migration trong KOT-09. Không dùng database test đang chứa dữ liệu dev để giả lập CI.

## Hồi quy HTTPS đầy đủ tại local

Dừng API/Vite live trước (DLL lock Windows, Vite command lock). Cần PostgreSQL test đã migrate, certificate localhost đã trust/export và Chrome/Node/dependencies.

```powershell
dotnet test backend/Kotoba.slnx -c Release --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false
```

Browser suites dùng port 5174 và Kestrel port động, có TLS verification; không dùng credential Admin/Moderator thật. Không đưa ảnh DB dev, logs token hoặc file output/local-*-credentials.txt vào GitHub artifacts.

Nguồn: [Playwright CI](https://playwright.dev/docs/ci), [setup-node](https://github.com/actions/setup-node), [setup-dotnet](https://github.com/actions/setup-dotnet), [checkout](https://github.com/actions/checkout). Không init/publish Postman workspace; CI nền này dùng xUnit HTTP checks đã có thay vì thêm cổng cloud/API key cho cùng kiểm chứng.


## NuGet audit sau merge tuần 3 — 2026-12-10

Run 48512349935 trên main phát hiện dependency có advisory mới và dừng restore đúng policy warning-as-error. Bản sửa dùng Microsoft .NET 10 packages/dotnet-ef 10.0.16, pin transitive Microsoft.Bcl.Cryptography 10.0.16; không suppress NU1902/NU1903 hoặc tắt audit. Nguồn: https://github.com/advisories/GHSA-47j5-f64q-w7xc và https://github.com/advisories/GHSA-jhxf-6qff-p2jg. Kiểm audit local: `dotnet list backend/Kotoba.slnx package --vulnerable --include-transitive --no-restore`. EF model không đổi, không tạo migration. Đọc Actions run đúng HEAD để xác minh trạng thái cuối, không dùng run của commit trước.
