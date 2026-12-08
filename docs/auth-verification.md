# KOT-05 — kiểm chứng xác thực và gate tuần 1

Ngày kiểm chứng: 2026-12-09. KOT-05 **Done**; tuần 1 **Done** theo gate backend. Hợp đồng hiện tại: [auth-api.md](auth-api.md). Đây là kết quả trên code/DB thật; các module học, Google OAuth và UI auth chưa triển khai.

## Môi trường và lệnh chạy

- PostgreSQL 17 local, database `kotoba_rebuild_check`, đã có `InitialIdentity`. Factory đổi tên database từ cấu hình local và guard trước ghi/cleanup. Tests không tự migrate và không ghi `kotoba_dev`.
- ASP.NET Core HTTP test host chạy middleware/endpoints thật, không mock Identity/EF/PostgreSQL. Riêng fault tests thay principal/registration adapter để chủ động kích lỗi và quan sát rollback/response/log.
- HTTP 413 dùng Kestrel thật cổng động với giới hạn body 512 byte dành riêng test; không thay giới hạn API runtime.
- Browser smoke dùng Chrome thật, Vite HTTPS 5174 và Kestrel HTTPS cổng động; certificate được trust, không bỏ kiểm TLS. Cần Node/npm dependencies, Chrome, certificate export và cổng 5174 trống theo README.

```powershell
dotnet test backend/Kotoba.slnx -c Release --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false
```

Kết quả: **26 unit + 85 integration passed**, **0 failed, 0 skipped**. Integration gồm 18 Identity/issuer + 24 HTTP /me + 4 registration service + 4 HTTP register + 6 HTTP errors + 28 session + 1 browser. KOT-05 thêm 27 integration cases vào checkpoint KOT-04 có 58 cases.

Lọc một nhóm bằng `--filter 'FullyQualifiedName~AuthSessionTests'` hoặc browser bằng `--filter 'Category=Browser'`. Bỏ browser với `Category!=Browser` phải ghi rõ phạm vi khi báo kết quả; không gọi lượt đó là đã kiểm browser.

## Đối chiếu tiêu chí

| Tiêu chí | Bằng chứng chạy lại được | Điều đã xác minh |
| --- | --- | --- |
| Identity không có user_claims | [Identity tests](../backend/tests/Kotoba.IntegrationTests/Identity/), [JwtTokenIssuerTests](../backend/tests/Kotoba.IntegrationTests/Authentication/JwtTokenIssuerTests.cs) | Custom store chặn APIs user claims; principal/policies/seed role/permission; JWT Learner/Moderator/Admin |
| Đăng ký và validation | [RegisterRequestValidatorTests](../backend/tests/Kotoba.UnitTests/Authentication/RegisterRequestValidatorTests.cs), [RegisterUseCaseTests](../backend/tests/Kotoba.UnitTests/Authentication/RegisterUseCaseTests.cs), [UserRegistrationTests](../backend/tests/Kotoba.IntegrationTests/Authentication/UserRegistrationTests.cs), [AuthRegisterTests](../backend/tests/Kotoba.IntegrationTests/Authentication/AuthRegisterTests.cs) | Normalize không sửa password; giới hạn/null/blank; validation dừng trước persistence; Learner; commit/rollback; duplicate/concurrent unique violation; HTTP 201/400/409 |
| Login, account bị khóa | [LoginUseCaseTests](../backend/tests/Kotoba.UnitTests/Authentication/LoginUseCaseTests.cs), [AuthSessionTests](../backend/tests/Kotoba.IntegrationTests/Authentication/AuthSessionTests.cs) | Login thật ba role/permissions; lỗi generic; inactive; 5 sai khóa 5 phút; login đúng reset counter; lockout đã hết hạn đăng nhập lại; HTTP validation không tăng counter/tạo phiên |
| JWT hết hạn/sai/thiếu claim | [AuthMeTests](../backend/tests/Kotoba.IntegrationTests/Authentication/AuthMeTests.cs) | Baseline JWT hợp lệ 200 trước từng negative case; sai key/issuer/audience, expired, thiếu exp, future nbf, unsigned; sub thiếu/sai/rỗng/user không tồn tại; sid thiếu/rỗng/trùng/family lạ; stamp thiếu/sai/trùng đều 401/Bearer |
| JWT bị thu hồi | AuthMeTests; AuthSessionTests | JWT chưa hết hạn bị từ chối sau inactive/lockout/stamp/revoked family; logout/replay thực tế qua HTTP làm JWT cũ 401 |
| Rotation, expiry, replay | AuthSessionTests | DB chỉ SHA-256; liên kết parent-child/family; expiry tuyệt đối giữ nguyên; missing stamp snapshot/expired/account invalid từ chối; replay thu hồi leaf; refresh song song có một winner rồi family bị revoke |
| Phạm vi phiên và cookie | AuthSessionTests | JWT hiện có vẫn dùng được sau rotation; logout bằng cookie parent thu hồi đúng family; family khác vẫn me/refresh được; thiếu cookie không dùng token JSON; logout idempotent; logout/refresh race không để family sống |
| Quyền JWT cũ sau đổi role | AuthSessionTests.RemovingModeratorWithStampChangeRejectsOldJwtAndNewLoginIsLearner | Transaction thực sự remove Moderator, đổi stamp/thu hồi refresh; JWT còn hạn 401, refresh 401, login mới chỉ Learner và mất content.publish |
| Quyền JWT cũ sau đổi role_claims | AuthSessionTests.ChangingRolePermissionsRejectsOldJwtAndNewLoginUsesCurrentPermissions | Thực sự xóa content.publish của Moderator + production invalidator trong transaction; JWT/refresh cũ 401; login mới không còn permission; finally seed khôi phục permission |
| HTTPS/Origin/CORS | AuthSessionTests | HTTP từ chối; thiếu/null/sai/giả prefix/duplicate Origin bị từ chối; rejected refresh không đổi cookie/family; exact credentialed CORS/preflight |
| Lỗi nền/transaction | [AuthErrorTests](../backend/tests/Kotoba.IntegrationTests/Authentication/AuthErrorTests.cs), AuthSessionTests.TokenIssuingFailureRollsBackLoginAndRotation | Malformed/empty/null JSON 400; Content-Type 415; Kestrel body 413; fault500 generic/traceId; cấp JWT lỗi rollback login/rotation, retry token cũ thành công |
| Log không lộ password/token | AuthSessionTests.AuthLifecycleDoesNotWritePasswordsOrTokensToApplicationLogs; AuthErrorTests.UnexpectedFailureDoesNotExposeExceptionOrInput | Capture log theo cấu hình ứng dụng; login/rotation/logout không chứa password/access/raw refresh; handled500 không chứa raw exception marker hoặc input, vẫn có log chung/traceId |
| Browser cookie thực tế | [BrowserSessionTests](../backend/tests/Kotoba.IntegrationTests/Authentication/BrowserSessionTests.cs), [script](../frontend/tests/auth-cookie-smoke.mjs) | Register/login/me từ origin frontend; HttpOnly/Secure/Strict; JS không thấy cookie/Set-Cookie; reload rồi refresh bằng cookie tự gửi; cookie rotate; logout xóa cookie, JWT cũ 401; Web Storage trống |

## Giới hạn của kết quả và bàn giao

- Các ca mới đều đạt với implementation KOT-04; KOT-05 bổ sung tests/log capture và tài liệu, không đổi hợp đồng API hoặc schema.
- Test đổi user-role thao tác qua Identity và transaction trực tiếp vì chưa có HTTP API quản trị role. Nó chứng minh cơ chế stamp/revocation hoạt động; không chứng minh endpoint quản trị chưa được xây đã đúng. Khi xây endpoint này phải bảo toàn transaction/stamp/revocation và thêm HTTP authorization tests.
- Log assertions bao phủ cấu hình logging hiện tại, không phải mọi cấu hình logging/proxy có thể được bật sau này. Không bật sensitive-data/request-body/header logging với credentials.
- Concurrency checks kiểm refresh/refresh và logout/refresh; không phải load test hoặc bằng chứng cho mọi lịch interleaving. Browser smoke kiểm cookie, chưa phải UI KOT-07. Hạn cookie do Chrome điều chỉnh theo HTTP Date có dung sai 2 giây; expiry trong DB assert bằng nhau chính xác.
- KOT-06 tiếp theo: Google OAuth/liên kết tài khoản; cần đọc auth-api.md, architecture.md và database-design.md, xác minh redirect URI/config local. Không tự gộp tài khoản theo email. KOT-07 sẽ xây UI và điều phối một refresh tại một thời điểm, access token trong memory.
- Không tự triển khai tuần 2 trong buổi KOT-05. Không migration mới, không publish Postman workspace hoặc dịch vụ ngoài.
