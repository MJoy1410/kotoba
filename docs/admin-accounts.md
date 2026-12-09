# KOT-08 — quản lý tài khoản

Contract triển khai 2026-12-09, giữ schema Identity hiện có. API lấy actor từ JWT `sub`/stamp, không nhận actorId từ client. Mọi route cần Admin **và** permission tương ứng; Moderator có content.publish nhưng không quản lý tài khoản.

| Request | Quyền | Phản hồi |
| --- | --- | --- |
| GET /api/admin/users?page=1&pageSize=20&query= | users.manage | 200 `{items,page,pageSize,total}`; query email/tên tối đa 100 ký tự, page 1–100000, size 1–100 |
| POST /api/admin/users/{id}/roles | roles.manage | Body `{roles:["Learner"],version:"opaque concurrency value"}`; thay toàn bộ tập role, 1–3 role allowlist không trùng; 200 account mới |
| POST /api/admin/users/{id}/status | users.manage | Body `{isActive:false,version:"..."}`; false khóa hành chính, true mở hành chính và xóa lockout tạm/thất bại đăng nhập; 200 account mới |

Account DTO chỉ có id/email/displayName/roles/isActive/lockoutEnd/createdAt/updatedAt/version. `version` là ConcurrencyStamp (không phải SecurityStamp). Không trả password hash, security stamp, token, provider key, ghi chú/progress/AI history. `/api/auth/me` vẫn chỉ đọc chính `sub` hiện tại, bỏ qua userId giả trong query.

Mutation cần HTTPS và exact allowed Origin như session API. Bearer không đọc từ cookie. Response `no-store`; 400 validation_failed, 401 invalid session, 403 permission, 404 users.not_found, 409 users.changed hoặc users.last_admin. Lỗi dùng ProblemDetails/code/traceId. Không retry POST tự động, đặc biệt sau timeout. Nếu không rõ kết quả, tải lại danh sách rồi xác nhận lại bằng version mới.

Transaction mutation: khóa advisory transaction cố định cho membership/status, sau đó khóa actor/target theo thứ tự id; đọc lại actor active/lockout/stamp/role/permission bên trong transaction. Kiểm version trước ghi; kiểm Admin hoạt động cuối cùng trước gỡ role/khóa. Admin hoạt động = isActive và không đang lockout hiệu lực. Đổi role/status đồng thời giữa hai Admin được serialize; actor đã mất quyền trong khi chờ bị từ chối. Login/refresh vốn khóa user nên không xen vào cập nhật stamp/thu hồi phiên. No-op giữ phiên/version; mở account có lockout là thay đổi thật.

Đổi thật: cập nhật roles/status, SecurityStamp/ConcurrencyStamp, UpdatedAt; revoke mọi refresh token còn sống, xóa snapshot family trong user_tokens, commit nguyên tử. JWT/refresh cũ bị từ chối; mở lại không phục hồi phiên đã thu hồi. Tự đổi role/khóa được phép khi còn Admin hoạt động khác, nhưng UI kết thúc phiên bản thân và yêu cầu login lại. Không có API xóa user/sửa role_claims trong ticket này.

Tham chiếu thiết kế transaction: [PostgreSQL advisory locks](https://www.postgresql.org/docs/current/explicit-locking.html#ADVISORY-LOCKS), [EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions).

## Frontend

`/admin/users` nằm trong MemberLayout. Nav chỉ hiện với Admin/users.manage; truy cập URL trực tiếp bằng Learner/Moderator hiện trạng thái không có quyền. API vẫn kiểm quyền độc lập. Có tìm email/tên, phân trang 20, loading/error/empty, bảng cuộn ngang trong vùng có tên/focus trên mobile. Header/brand dùng Shiba và cùng màu với learner, giảm trang trí trên màn thao tác dữ liệu.

Modal `<dialog>` thật có focus trap/escape, checkbox nhiều role và xác nhận tác động thu hồi phiên. Xung đột version, mất phản hồi, 5xx hoặc refresh sau 401 buộc tải lại trước chỉnh tiếp. POST không retry tự động. GET có tối đa một refresh/retry; 401 tiếp theo kết thúc phiên, 403 không logout. Tự sửa thành công thật kết thúc phiên trên mọi tab; no-op giữ phiên. JWT không được đưa cho component, chỉ AuthSession gắn bearer; request admin không gửi refresh cookie. Không lưu PII hoặc bearer vào storage.

## Admin đầu tiên local

Không có HTTP endpoint bootstrap và không tự nâng quyền tài khoản Google/user đầu tiên. Development có lệnh bảo trì **chủ động**, chỉ chạy nếu chưa tồn tại bất kỳ membership Admin nào; giữ chung transaction lock với API. Chỉ cấp role cho account đã đăng ký/Google login, đang active và không bị lockout. Không tạo password hoặc lưu credential; thu hồi phiên cũ để lần login sau nhận claim mới.

Sau khi đã chọn email của tài khoản muốn làm Admin, chạy từ repo root (dừng API dev trước để tránh DLL lock):

```powershell
dotnet run --project backend/src/Kotoba.Api --launch-profile https -- --BootstrapAdmin=true --AdminBootstrap:Email="EMAIL_TAI_KHOAN_DA_CO"
```

Lệnh thoát sau khi hoàn tất, không mở server. Role seed phải có từ KOT-03; nếu đã có Admin, dùng UI quản trị. Recovery khi mọi Admin bị khóa tạm có thể chờ hết lockout; phục hồi sự cố DB là thao tác local có chủ đích, không mở endpoint đặc quyền. Không đặt BootstrapAdmin=true trong appsettings chung. Sau đó người dùng yêu cầu tạo một Admin riêng: đã register admin@kotoba.local và chạy bootstrap thành công trên kotoba_dev. Đã kiểm login 200, Admin/users.manage, danh sách tài khoản 200 và logout phiên kiểm tra 204. Mật khẩu ngẫu nhiên nằm trong file local output/local-admin-credentials.txt (gitignored), không phải mật khẩu mặc định của source.

## Bằng chứng

- Full Release solution: **146 integration + 26 unit passed**, 0 failed/0 skipped. KOT-08 thêm 23 HTTP cases và 1 Chrome fact; baseline 122 giữ đủ. Có quyền 401/403, exact DTO, /me ignore userId giả, pagination/validation, version/no-op, mọi family/JWT bị thu hồi, lock/unlock, Admin cuối cùng kể cả Admin khác inactive/lockout, hai self-demotion đồng thời, concurrent writes, logout actor trong lúc chờ advisory lock và fault sau membership/stamp để kiểm rollback.
- Chrome chạy React thật với HTTPS Kestrel và PostgreSQL `kotoba_rebuild_check`; kiểm list/search/375px, denied Learner/Moderator, dialog/role/status, stale edit, response bị mất sau POST thật không replay, last Admin/self-demotion. Ảnh tổng hợp ở `output/kot08-admin` (gitignored). Không dùng screenshot/fake JSON để coi API đã đạt.
- FE build/lint sạch. Không migration hoặc ghi dữ liệu test vào kotoba_dev. Bootstrap local đã chạy theo yêu cầu để cấp Admin cho account riêng và kiểm login/quyền API thành công; không nâng quyền account Google.
- Collection local: `postman/collections/account-admin`, lint 3 requests không lỗi/cảnh báo; chạy API local thật đạt **6 assertions/0 failed**, kiểm 401/no-store cho anonymous. Đây chỉ là lớp kiểm tra không có quyền, không thay thế HTTP/concurrency/browser cases có Admin ở trên. Không init/publish workspace hoặc upload kết quả; dùng `--no-report-events` và `--ssl-extra-ca-certs frontend/.certs/localhost.pem`. CLI 1.73.0 không hỗ trợ `postman status`; `--output` yêu cầu login nên đã bỏ tùy chọn đó, run local không login vẫn đạt.
- Sau full regression, bổ sung nhánh frontend admin GET 401 lặp: refresh/retry một lần rồi kết thúc phiên; mutation 401 yêu cầu reload. Chạy lại BrowserAdminUiTests đạt 1 passed (16 giây), FE build/lint sạch sau chỉnh sửa này.

Theo yêu cầu tiếp theo, đã tạo moderator@kotoba.local (Kotoba Moderator), dùng Admin API gán đúng role Moderator. Mật khẩu riêng trong output/local-moderator-credentials.txt (gitignored). Login 200, có content.draft.write/content.publish, không users.manage/roles.manage, API danh sách tài khoản trả 403; logout phiên kiểm tra 204. Chưa có endpoint nội dung để kiểm xuất bản lesson thật.
