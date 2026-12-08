# KOT-06 — Google OAuth và liên kết tài khoản

Checkpoint 2026-12-09: **KOT-06 Done**. Người dùng đăng nhập Google thật thành công sau sửa email_verified v3; harness nhận phiên API và role Learner. Read-only kotoba_dev xác nhận 1 Google link, 1 Google-only user active/email confirmed/Learner và 1 live hashed session. Không ghi ClientId, ClientSecret, email người dùng thật hoặc token vào tài liệu.

## Cấu hình local

- API: `https://localhost:7041`; frontend dev: `https://localhost:5173`.
- Google Auth Platform: Web application client, redirect URI chính xác `https://localhost:7041/signin-google`; dùng tài khoản được phép trong cấu hình Audience/Testing của project.
- `Authentication:Google:ClientId` và `Authentication:Google:ClientSecret` nằm trong User Secrets của Kotoba.Api. API đã có UserSecretsId; không cần init lại. Khi thiếu cả hai key, email auth vẫn hoạt động và Google start trả 503. Thiếu một key làm startup thất bại với lỗi cấu hình chung.
- Google options đọc cấu hình qua DI thay vì capture cấu hình lúc đăng ký, để các override trong tests có hiệu lực. Mọi test factory ghi đè cả hai credential bằng giá trị giả; test provider chỉ nghe loopback và không gọi Google live.

## Luồng và lý do thiết kế

1. Frontend POST `/api/auth/google/start` với `credentials: include`. API kiểm HTTPS và exact Origin, tạo flow có hạn 5 phút rồi challenge Google. Event của handler trả JSON `authorizationUrl` thay vì redirect fetch sang Google; frontend dùng top-level navigation.
2. ASP.NET Core bảo vệ state, tạo correlation cookie và PKCE. `/signin-google` đổi code, lấy userinfo Google; không lưu Google access/refresh tokens vào ticket hoặc database.
3. Handler ghi external ticket vào cookie `__Host-kotoba-external` HttpOnly/Secure/Lax, hạn 5 phút và không sliding, rồi redirect nội bộ `/api/auth/google/callback`. JWT bearer vẫn là default; cookie external không xác thực được `/me`.
4. Callback xóa external cookie, consume flow một lần và đọc stable provider key/verified email. User mới chỉ Learner, không password; tạo user + role + user_logins + refresh/stamp snapshot + JWT trong một transaction. Identity không dùng bảng user_claims.
5. Nếu provider key đã liên kết, tìm user theo key đó; email Google thay đổi không chuyển liên kết sang user có email mới. Nếu key chưa liên kết nhưng email đã có tài khoản Kotoba, trả `account_link_required`, không tự gộp.
6. Callback ghi refresh cookie chuẩn hiện có rồi redirect cố định về origin đầu trong Web:AllowedOrigins + `/auth/callback?status=...`. Chỉ mã trạng thái nằm trong URL. JWT vừa tạo không được gửi qua URL; frontend POST `/refresh` để nhận JWT JSON và giữ trong memory.

Liên kết dùng POST `/api/auth/google/link/start` với bearer và JSON password. API lấy user/family/stamp từ principal đã kiểm, xác thực lại password (có lockout), đưa context vào protected state. Callback kiểm lại account/stamp/family để từ chối trường hợp logout/khóa/đổi quyền trong lúc chờ Google. Identity không được thuộc user khác; v1 mỗi user chỉ có một Google identity. Liên kết thành công đổi stamp, thu hồi tất cả phiên cũ và cấp family mới; tất cả cùng transaction, lỗi cấp JWT rollback cả liên kết và revocation.

Session writer được dùng chung với email login, giữ nguyên hash refresh, absolute expiry, rotation/replay/logout của KOT-04. Provider callback dùng advisory transaction lock theo Google subject, sau đó khóa user theo cùng thứ tự với session mutations để serialize first-login/link. Unique normalized_email vẫn bảo vệ race với email registration. Không thêm migration; dùng user_logins/user_tokens/refresh_tokens đã có.

## Kiểm tra Google thật

1. Chạy API HTTPS và Vite theo README. Mở `https://localhost:5173/__oauth-check`.
2. Chọn **Đăng nhập bằng Google**, tự chọn tài khoản/đăng nhập/đồng ý nếu Google yêu cầu.
3. Thành công: trình duyệt quay về trang kiểm tra, hiện tên và Learner cùng thông báo đã nhận phiên từ API. Query status được bỏ bằng history.replaceState; không hiển thị token. Reload rồi chọn **Khôi phục phiên**; cuối cùng có thể **Đăng xuất** để kiểm thu hồi.
4. Nếu hiện email đã có tài khoản, dùng form đăng nhập Kotoba rồi nhập lại password ở phần liên kết và chọn Google của bạn. Không gửi password/secret/token vào chat.

Từ KOT-07, dùng UI chính tại `/login`, `/register` và `/account`; `/auth/callback` là route React. Harness cũ chỉ còn ở `/__oauth-check` trong Vite dev, không nằm trong production dist và không tham gia điều phối đa tab; không chạy đồng thời harness và app với cùng cookie. `KOTOBA_OAUTH_TEST_API` chỉ dành cho harness tests, giới hạn HTTPS localhost có port, mặc định API 7041. React app dùng VITE_API_ORIGIN; xem frontend-auth.md.

## Bằng chứng tự động

Lệnh: `dotnet test backend/Kotoba.slnx -c Release --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false`.

Kết quả cuối sau sửa userinfo v3: **26 unit + 121 integration passed, 0 failed/0 skipped**. 36 integration cases mới gồm 33 GoogleAuthTests, 2 GoogleFlowStoreTests và 1 Chrome OAuth smoke. Regression gồm cả Chrome email cookie smoke trước đó. Frontend `npm run build` và `npm run lint` đạt; production dist không chứa harness. Dừng Vite dev đang chạy trước browser tests vì Vite 8 command-lock chỉ cho một dev process mỗi project.

- `GoogleAuthTests`: real Google handler gọi token/userinfo provider giả bằng HTTP local; kiểm PKCE/code/state/correlation, consent denied, malformed/503/timeout, verified email và subject, first login/repeat login, email collision không merge, link/password/lockout, account/stamp/session thay đổi, identity conflict, external cookie không dùng thay JWT, callback replay, first-login concurrency và transaction rollback cả tạo user hoặc liên kết.
- `GoogleFlowStoreTests`: expiry với clock điều khiển và consume nguyên tử khi gọi song song.
- `BrowserSessionTests.RealChromeCompletesGoogleProtocolWithLocalTestProvider`: Chrome thật, Kestrel/Vite HTTPS với certificate đã trust; chặn riêng trang authorize Google bằng test route, còn callback/handler/token/userinfo/session/DB chạy thật. Kiểm top-level redirect, correlation cookie, callback, refresh cookie HttpOnly/Secure/Strict, external cookie bị xóa, reload/refresh/logout, Web Storage rỗng và layout 375px không tràn ngang.
- DB test `kotoba_rebuild_check` có guard trước ghi/cleanup, identity/email ngẫu nhiên; không chạy migration hoặc ghi dữ liệu test vào kotoba_dev. Fixtures dừng Node/provider/Vite/browser do chúng tạo.

Provider giả ở `postman/mocks/google-oauth/default.js`, dựa trên Google OAuth docs và ASP.NET GoogleHandler. Postman CLI 1.73.0 simulation trên Windows hiện crash dataset daemon `0xc0000008` trước listening, nên tests chạy chính handler đó trực tiếp bằng Node trên cổng loopback động. Không tuyên bố đã chạy simulation thành công. File simulation/context được giữ để lần sau thử lại; không init/push/deploy lên Postman. Không có kết quả tìm published mock đáng tin cậy; mock là do project tự viết. Orbit discovery trước đó lỗi DNS.

## Giới hạn

- Lượt live đầu ngày 2026-12-09 trả invalid_external: mapping verification chỉ đọc verified_email của userinfo v2, trong khi .NET 10 mặc định userinfo v3 trả email_verified. Đã sửa đọc v3 trước, giữ v2 fallback khi v3 field không có, yêu cầu JSON boolean true; missing/string/false/contradictory fields đều từ chối. Mock và Chrome smoke chuyển sang v3; lượt Google live sau sửa đã thành công. Lỗi identity nay dùng invalid_google_identity, tách khỏi ticket/flow hết hạn hoặc lặp.

- Live evidence bao phủ một tài khoản Google-only local nhận phiên và role Learner. Email collision/explicit link/conflict/race/provider failures được kiểm bằng provider giả; chưa tuyên bố đã thao tác mọi nhánh với Google live. UI auth chính/refresh đa tab/route guard vẫn thuộc KOT-07.
- Flow store có giới hạn 1024 pending flows và sống trong một process local; restart hủy pending flows. Nhiều instance cần store chia sẻ có consume nguyên tử. Chưa có unlink Google hoặc thêm password cho Google-only user trong phạm vi ticket.
- Không bật request/query/header/body logging hoặc EF sensitive-data logging với credentials/protocol codes. Auth và signin-google có no-store/no-referrer; cấu hình log ứng dụng hiện lọc Microsoft.AspNetCore ở Warning.

Nguồn: [Microsoft Google external login](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/social/google-logins?view=aspnetcore-10.0), [Google OAuth web server](https://developers.google.com/identity/protocols/oauth2/web-server), [GoogleHandler source](https://github.com/dotnet/aspnetcore/blob/v10.0.0/src/Security/Authentication/Google/src/GoogleHandler.cs).
