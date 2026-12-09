# Kotoba — hợp đồng API xác thực

Trạng thái 2026-12-09: KOT-03–08 Done; Google live login đã thành công, user_logins/Learner/phiên hash đã đối chiếu trong dev DB; link/error logic được kiểm với provider giả. Tổng regression 26 unit + 152 integration passed. KOT-08 có API/UI quản lý tài khoản, thu hồi phiên khi đổi role/khóa và bảo vệ Admin cuối; xem admin-accounts.md. KOT-07 đã có React UI auth, route guard và refresh đa tab; xem frontend-auth.md. Xem [Google OAuth](google-oauth.md) và [ma trận tuần 1](auth-verification.md).

## Endpoints

### KOT-06 — hợp đồng Google OAuth (Done)

- `POST /api/auth/google/start`: HTTPS + exact Origin, không cần đăng nhập; trả 200 `{ authorizationUrl }` và correlation cookie. Frontend điều hướng top-level đến URL này. Không nhận returnUrl từ client.
- `POST /api/auth/google/link/start`: cùng HTTPS/Origin, JWT hợp lệ và JSON `{ password }` để xác thực lại tài khoản hiện tại; trả authorizationUrl như trên. UserId/family/stamp được lấy từ JWT đã kiểm và gắn trong state được bảo vệ, không lấy từ payload.
- `/signin-google`: callback middleware, đúng redirect URI `https://localhost:7041/signin-google`. Google code/state chỉ dùng cho protocol, không phải JWT/refresh Kotoba. PKCE/correlation/state do handler quản lý; không lưu Google tokens vào cookie/DB.
- `GET /api/auth/google/callback`: tiêu thụ external ticket/flow một lần, kiểm định danh Google và verified email, tạo hoặc tìm user theo provider+key. User mới chỉ Learner, không password; email trùng tài khoản khác trả trạng thái `account_link_required`, không tự gộp. Liên kết chỉ khi password đã xác thực lúc bắt đầu và phiên/stamp/account vẫn hợp lệ lúc callback; không thay role. Một user chỉ liên kết một Google identity; identity đang thuộc user khác bị từ chối.
- Thành công ghi refresh cookie theo quy ước hiện có; không trả JWT qua redirect. Redirect cố định tới origin đầu trong Web:AllowedOrigins + `/auth/callback?status=...`. Status là mã allowlist, không email/code/provider token. FE gọi POST /refresh rồi /me. Các mã: signed_in, linked, account_link_required, link_conflict, invalid_account, invalid_external, invalid_google_identity, oauth_failed.
- Liên kết thành công đổi security stamp, thu hồi các phiên cũ và cấp family mới trong cùng transaction. Callback replay/flow hết hạn không tạo thêm user/link/session. Flow store trong memory cho local một process; restart làm flow đang chờ thất bại, cần bắt đầu lại. Scale nhiều instance cần store dùng chung có consume nguyên tử.
- Khi không có cả ClientId/ClientSecret: email auth vẫn chạy, start trả 503 google_unavailable. Cấu hình thiếu một key là lỗi startup. CI dùng provider/test credentials riêng, không gọi Google thật.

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
- Application gọi validation rõ ràng trước interface lưu trữ, normalize trước DataAnnotations. HTTP layer đã chuyển sang Controllers; MVC chỉ tự chặn lỗi binding, không chạy semantic validation trùng trước normalize. Xem controllers.md và ControllerConfiguration.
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

Errors nghiệp vụ/binding dùng application/problem+json với status/title/code/traceId; validation thêm errors. Không trả input/password, SQL, exception.Message hoặc stack trace. Handler log 500 chỉ exception type và traceId; không bật sensitive-data logging. MVC invalid model-state được map sang binding problem an toàn; empty 415 được middleware chuyển thành ProblemDetails. JWT challenge /me trả 401 WWW-Authenticate: Bearer; không hứa mọi 401/403/404 đều có ProblemDetails. Login/refresh 401 cũng có challenge Bearer. 413 đã kiểm qua Kestrel thật với giới hạn body dành riêng test.

## Bằng chứng và chạy lại

- Toàn solution sau chuyển Controller: 26 unit + 152 integration passed, 0 failed/0 skipped (85 cases nền tuần 1 + 36 Google/flow/browser KOT-06 + 1 browser UI KOT-07 + 23 HTTP Admin và 1 Chrome Admin KOT-08 + 6 Controller binding/normalization cases). Integration dùng database kotoba_rebuild_check, guard tên DB trước ghi/cleanup; không migrate/seed kotoba_dev trong tests. Chi tiết mới ở google-oauth.md.
- 18 Identity/issuer; 24 HTTP /me; 4 registration service; 4 HTTP register; 6 HTTP errors; 28 session cases; 1 browser HTTPS.
- Session checks: login Learner/Moderator/Admin, permissions; hash/cookie/DTO; rotation liên kết parent-child và giữ expiry; replay; account inactive/lockout/stamp/family expiry; 5 lần sai; logout idempotent; refresh/refresh và logout/refresh concurrency; rollback khi cấp JWT lỗi; invalidator khiến JWT cũ và refresh bị từ chối; exact Origin/CORS/HTTPS.
- Chrome headless thật, Vite HTTPS 5174 riêng và Kestrel HTTPS cổng động: register/login/me; HttpOnly/Secure/Strict, JS không thấy cookie; reload rồi refresh bằng cookie browser; cookie đổi, logout xóa cookie và JWT cũ 401; không lưu token vào Web Storage. Test không bỏ qua lỗi chứng chỉ bằng ignoreHTTPSErrors.
- Test browser cần Chrome, Node/npm dependencies, chứng chỉ dev được trust/export và port 5174 trống. Mỗi test cleanup user/session riêng và dừng tiến trình do nó tạo. Có bốn browser cases: cookie nền, Google protocol/callback React, UI auth đa tab KOT-07 và UI quản trị KOT-08; xem frontend-auth.md và admin-accounts.md.
- Lệnh: dotnet test backend/Kotoba.slnx -c Release --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false. Có thể chỉ chạy browser với --filter Category=Browser; bỏ browser có chủ đích với --filter Category!=Browser, phải ghi rõ phạm vi khi báo kết quả.
- Không xuất bản collection/artifact lên dịch vụ ngoài. Postman CLI local hiện không hỗ trợ lệnh status; các request/assertions chạy lại nằm trong tests ở Git.
- Nguồn đối chiếu: [ASP.NET integration testing](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0), [PostgreSQL row locks](https://www.postgresql.org/docs/17/explicit-locking.html), [OWASP Origin/CSRF](https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html).
