# Kotoba — hợp đồng API xác thực

Trạng thái 2026-12-09: KOT-03–05 Done; gate tuần 1 Done. Backend email/password đã triển khai và kiểm chứng với PostgreSQL thật; cookie được kiểm bằng Chrome qua Vite/Kestrel HTTPS. Google OAuth thuộc KOT-06, UI auth và điều phối refresh thuộc KOT-07. KOT-05 đã rà soát và bổ sung các ca còn thiếu; xem [ma trận kiểm chứng](auth-verification.md).

## Endpoints

| Method/path | Input | Thành công |
| --- | --- | --- |
| POST /api/auth/register | JSON email, password, displayName | 201 AuthUserResponse; luôn Learner, không auto-login |
| POST /api/auth/login | JSON email, password | 200 AuthResponse và refresh cookie |
| POST /api/auth/refresh | Refresh cookie; không lấy token từ JSON | 200 AuthResponse và cookie mới |
| POST /api/auth/logout | Refresh cookie nếu có | 204; thu hồi family và xóa cookie, idempotent |
| GET /api/auth/me | Authorization: Bearer access token | 200 AuthUserResponse |

AuthUserResponse gồm id (Guid), email, displayName, roles và permissions (mảng string). AuthResponse gồm accessToken, expiresAt (UTC), user. Không trả Identity entity, password hash, security stamp trong user DTO hoặc refresh token trong JSON. Register không có Location header vì chưa có URI resource phù hợp.

## Validation và đăng nhập

- Register Trim email/displayName; password giữ nguyên, không cắt ngắn hoặc normalize. Email bắt buộc, EmailAddressAttribute, tối đa 256 ký tự. DisplayName 1–100 ký tự sau Trim. Password 15–128 ký tự theo string .NET, không ép loại ký tự. Null/whitespace bị từ chối.
- Login Trim email, cùng định dạng/giới hạn email. Password bắt buộc và tối đa 128; không áp lại độ dài tối thiểu của mật khẩu mới, giữ nguyên khoảng trắng.
- Application gọi validation rõ ràng trước interface lưu trữ; DataAnnotations trên DTO không tự kích hoạt validation của Minimal API.
- Identity chuẩn hóa email để đăng nhập/kiểm trùng không phân biệt hoa thường; unique normalized_email là bảo vệ cuối cho request song song. Username nội bộ là user ID dạng N, không dùng displayName làm định danh login.
- Register tạo user + Learner trong một transaction. Email trùng trả 409, kể cả unique violation đúng constraint users/ux_users_normalized_email; lỗi constraint khác không bị đổi thành email trùng. Lỗi gán role/principal rollback toàn bộ. Không tự seed trong request, không đặt EmailConfirmed=true.
- Login kiểm active/lockout rồi CheckPasswordAsync. Sai mật khẩu tăng AccessFailedCount; 5 lần sai khóa 5 phút, login thành công reset counter. Unknown/inactive/locked/wrong password trả cùng 401 auth.invalid_credentials. Lỗi hạ tầng không giả thành sai mật khẩu.

## JWT và kiểm phiên runtime

- HS256, key Base64 ít nhất 32 byte từ User Secrets/environment, không hardcode. Issuer Kotoba.Api, audience Kotoba.Web, access token 15 phút. Có sub/jti/iat/nbf/exp/name/role/permission/security_stamp/sid. sid là FamilyId, không phải user ID.
- Custom principal factory lấy roles/permission allowlist từ role_claims, loại trùng, không đọc user_claims. Policies kiểm permission; /me chỉ yêu cầu authenticated.
- JWT bearer kiểm signature, HS256, issuer/audience/lifetime, ClockSkew=0, giữ tên claim gốc. OnTokenValidated kiểm sub/sid/stamp đúng một giá trị; GUID khác rỗng; user tồn tại, active, không lockout, stamp khớp DB.
- Family phải có refresh row cùng user, chưa dùng/chưa revoked/chưa hết hạn. JWT cũ bị từ chối sau logout/replay/invalidation đã commit, dù JWT còn hạn. Request đã xác thực trước commit có thể đang chạy; không hứa hủy request đang thực hiện.
- Đổi role/permission phải cập nhật stamp và thu hồi phiên trong transaction qua invalidator; không chỉ sửa role_claims rồi chờ JWT hết hạn. Chưa có endpoint quản trị role động.

## Refresh và transaction

- Token 32 byte ngẫu nhiên mật mã, Base64Url 43 ký tự. DB refresh_tokens chỉ lưu SHA-256 UTF-8 token dạng hex 64 ký tự, cùng metadata; token không ở JSON/log/Git.
- Family có hạn tuyệt đối 7 ngày từ login (RefreshSession:LifetimeDays, validate 1–30); rotation không kéo dài hạn. Login mới tạo family riêng.
- user_tokens lưu snapshot SecurityStamp theo provider Kotoba.SessionStamp, name=familyId dạng N, value=stamp. Đây là metadata Identity, không phải raw refresh token; dùng schema hiện có, không migration mới. Refresh so snapshot với stamp hiện tại, thiếu/sai không được tạo phiên mới. Logout/replay xóa metadata family.
- Mọi session mutation khóa hàng user bằng SELECT FOR UPDATE trong transaction trước khi đọc lại token. Rotation insert child, đánh dấu parent UsedAt/RevokedAt/reason rotated, ReplacedById và Version mới rồi commit. Cấp JWT lỗi rollback cả login/rotation.
- Refresh token đã dùng là replay: thu hồi toàn family, bao gồm leaf mới nhất. Token hết hạn/revoked hoặc account/stamp không hợp lệ cũng không refresh được. Thiếu/sai token trả 401 và xóa cookie.
- Hai refresh cùng cookie: chỉ một có thể trả 200; request replay trả 401 và thu hồi cả family, nên access token của request thắng cũng bị từ chối sau commit. FE phải điều phối refresh một lần tại một thời điểm, kể cả nhiều tab. Không có cửa sổ chấp nhận token cũ.
- Logout dùng token đã rotation vẫn thu hồi family; missing/unknown token vẫn 204. Các family khác không bị logout theo.

## HTTPS, cookie, CORS và Origin

- Cookie __Host-kotoba-refresh: HttpOnly, Secure, SameSite=Strict, Path=/, không Domain; Expires theo hạn tuyệt đối family. Delete dùng cùng tên/path/options. Browser dùng credentials: include khi login/refresh/logout.
- Login/refresh/logout bắt buộc HTTPS; HTTP trả 400 https_required. Bắt buộc đúng một Origin thuộc Web:AllowedOrigins; thiếu/null/sai trả 403 origin_not_allowed, không thay cookie hoặc phiên. CLI cũng phải gửi Origin. Kiểm Origin là cơ chế CSRF đã chọn, không chỉ dựa vào SameSite hay CORS.
- Web:AllowedOrigins chỉ nhận exact HTTPS origin không wildcard/path/trailing slash. Local https://localhost:5173; CORS credentials=true, methods GET/POST, headers Content-Type/Authorization. Khi triển khai phải giữ FE/API cùng site để SameSite=Strict hoạt động.
- Register không auto-login/không dùng refresh cookie; /me chỉ nhận bearer. Nhóm /api/auth trả Cache-Control no-store, Pragma no-cache. Access token chỉ giữ trong memory FE, không localStorage/sessionStorage.
- Vite dev HTTPS đọc frontend/.certs/localhost.pem và localhost.key được gitignore; production build không cần đọc chứng chỉ. Xem README cho setup và lệnh kiểm thử.

## Lỗi HTTP

| HTTP | code | Trường hợp |
| --- | --- | --- |
| 400 | validation_failed | DTO hợp lệ về JSON nhưng sai validation; errors theo field camelCase |
| 400 | invalid_request | Malformed JSON, empty body hoặc root null |
| 400 | https_required | Cookie endpoint qua HTTP |
| 403 | origin_not_allowed | Origin thiếu/sai/không hợp lệ |
| 409 | auth.email_in_use | Register trùng email |
| 401 | auth.invalid_credentials | Login bị từ chối |
| 401 | auth.invalid_session | Refresh bị từ chối, đồng thời xóa cookie |
| 413 | payload_too_large | Body vượt giới hạn server |
| 415 | unsupported_media_type | Sai Content-Type |
| 500 | server_error | Lỗi bất ngờ, response generic |

Errors nghiệp vụ/binding dùng application/problem+json với status/title/code/traceId; validation thêm errors. Không trả input/password, SQL, exception.Message hoặc stack trace. Handler log 500 chỉ exception type và traceId; không bật sensitive-data logging. Empty 415 của Minimal API được middleware chuyển thành ProblemDetails. JWT challenge /me trả 401 WWW-Authenticate: Bearer; không hứa mọi 401/403/404 đều có ProblemDetails. Login/refresh 401 cũng có challenge Bearer. 413 đã kiểm qua Kestrel thật với giới hạn body dành riêng test.

## Bằng chứng và chạy lại

- Toàn solution: 26 unit + 85 integration passed, 0 failed/0 skipped. Integration dùng database kotoba_rebuild_check, guard tên DB trước ghi/cleanup; không migrate/seed kotoba_dev trong tests.
- 18 Identity/issuer; 24 HTTP /me; 4 registration service; 4 HTTP register; 6 HTTP errors; 28 session cases; 1 browser HTTPS.
- Session checks: login Learner/Moderator/Admin, permissions; hash/cookie/DTO; rotation liên kết parent-child và giữ expiry; replay; account inactive/lockout/stamp/family expiry; 5 lần sai; logout idempotent; refresh/refresh và logout/refresh concurrency; rollback khi cấp JWT lỗi; invalidator khiến JWT cũ và refresh bị từ chối; exact Origin/CORS/HTTPS.
- Chrome headless thật, Vite HTTPS 5174 riêng và Kestrel HTTPS cổng động: register/login/me; HttpOnly/Secure/Strict, JS không thấy cookie; reload rồi refresh bằng cookie browser; cookie đổi, logout xóa cookie và JWT cũ 401; không lưu token vào Web Storage. Test không bỏ qua lỗi chứng chỉ bằng ignoreHTTPSErrors.
- Test browser cần Chrome, Node/npm dependencies, chứng chỉ dev được trust/export và port 5174 trống. Mỗi test cleanup user/session riêng và dừng tiến trình do nó tạo. Đây là browser smoke cho cookie, chưa phải UI auth KOT-07.
- Lệnh: dotnet test backend/Kotoba.slnx -c Release --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false. Có thể chỉ chạy browser với --filter Category=Browser; bỏ browser có chủ đích với --filter Category!=Browser, phải ghi rõ phạm vi khi báo kết quả.
- Không xuất bản collection/artifact lên dịch vụ ngoài. Postman CLI local hiện không hỗ trợ lệnh status; các request/assertions chạy lại nằm trong tests ở Git.
- Nguồn đối chiếu: [ASP.NET integration testing](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0), [PostgreSQL row locks](https://www.postgresql.org/docs/17/explicit-locking.html), [OWASP Origin/CSRF](https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html).
