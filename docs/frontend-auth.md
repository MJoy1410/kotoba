# KOT-07 — giao diện xác thực và phiên trình duyệt

Ngày triển khai: 2026-12-09. React + TypeScript, React Router 7 declarative; dùng nguyên API của KOT-04/KOT-06. Không đổi API contract, schema hoặc migration.

## Phạm vi

| Route | Hành vi |
| --- | --- |
| `/` | Chờ kiểm tra phiên rồi về `/learn` hoặc `/login` |
| `/login` | Email/password hoặc Google; lỗi form bằng tiếng Việt |
| `/register` | DisplayName/email/password 15–128 ký tự; tạo Learner, không auto-login |
| `/auth/callback` | React xử lý status allowlist; bỏ query trước render, khôi phục phiên bằng refresh và `/me` |
| `/learn` | Yêu cầu login; chào user thật, trạng thái chưa có nội dung học |
| `/account` | Yêu cầu login; dữ liệu `/me`, kiểm phiên và liên kết Google có xác nhận password |

Member pages chưa có lesson/dashboard dữ liệu học hoặc công cụ Admin. Những phần đó thuộc KOT-08 trở đi. `returnTo` chỉ nhận chính xác `/account` hoặc `/learn`, không nhận URL ngoài.

## Ba lớp cần hiểu khi phỏng vấn

1. **API quyết định danh tính/quyền.** JWT bearer kiểm signature/lifetime và trạng thái user/session trong DB. FE route guard điều khiển trải nghiệm, không thay thế phân quyền backend. `/me` lấy user hiện tại từ JWT, không nhận UserId từ form.
2. **AuthSession giữ phiên trong memory.** `features/auth/auth-session.ts` là một instance mỗi page, đăng ký trước React render. `useSyncExternalStore` chỉ đưa snapshot user/status/message vào component; JWT không nằm trong React props, URL, localStorage hoặc sessionStorage. Refresh cookie vẫn HttpOnly/Secure/Strict theo backend. StrictMode remount không tạo thêm init/refresh.
3. **Các tab phối hợp việc đổi cookie.** Tất cả login/refresh/logout/Google start dùng cùng exclusive Web Lock. Cookie đã được browser cập nhật trước khi tab nhả lock, nên tab kế tiếp refresh bằng cookie mới. Trong một tab, promise restore dùng chung chống request trùng. Không chia sẻ JWT giữa các tab.

localStorage chỉ có `kotoba.auth.state.v1`: `{ revision, kind, at, returnTo }`. Đây là metadata điều phối, không phải bằng chứng xác thực, không có user/token/password. Các giá trị kind: active, signed-out, uncertain, oauth. Storage event làm các tab bỏ memory cũ và phản ứng theo revision mới; handler đọc marker mới nhất để tránh áp dụng event cũ đến muộn.

Web Locks/storage phối hợp các tab **cùng frontend origin**. Bản local hiện dùng một frontend origin 5173; không dùng hai SPA origin khác nhau cùng thao tác một API refresh cookie. Browser không hỗ trợ Web Locks bị chặn cookie auth với hướng dẫn rõ ràng, thay vì fallback lock bằng timer dễ gây replay.

## Refresh và lỗi mạng

- Bootstrap restore tối đa một lần; guard cũng restore khi đổi route, dùng cache nếu JWT còn hơn 30 giây. Không refresh theo timer khi idle.
- `/me` bị 401: một lần refresh, rồi `/me` với JWT mới. Nếu JWT mới vẫn bị từ chối, kết thúc phiên local; không lặp vô hạn. Các 401 cũ đến muộn dùng kết quả refresh mới đã kiểm, không lại refresh chỉ vì token đã thay.
- 403 là lỗi quyền/thao tác, không tự refresh hoặc logout.
- Mất phản hồi refresh có thể xảy ra sau khi backend đã rotation. FE ghi marker uncertain, bỏ JWT và dừng tự refresh ở cả các tab lẫn sau reload. Người dùng đăng nhập mới hoặc thử logout (idempotent) để khôi phục. Không retry tự động cookie có thể đã dùng.
- Logout xóa memory và đánh dấu signed-out trước để chặn refresh đang đợi; tab gửi logout chờ HTTP thành công rồi mới báo hoàn tất. Nếu chưa xác nhận được từ API, chuyển uncertain và cho thử logout lại.
- Login bị mất phản hồi cũng chuyển uncertain; lỗi validation/credential 400/401 chỉ hiện ở form.

## Google trong React

Google start trả authorizationUrl; FE chỉ điều hướng top-level tới `https://accounts.google.com/o/oauth2/v2/auth`. Trước khi rời trang, marker oauth chặn các tab khác đổi refresh cookie trong lúc Google callback có thể cấp phiên mới. Callback thành công chuyển revision active rồi refresh + `/me`, sau đó về route nội bộ đã chọn. Liên kết thành công có thông báo và phiên mới theo KOT-06.

Nếu đã hủy Google, người dùng có thể khôi phục khi flow hết hạn sau tối đa 5 phút; không mở lại refresh trong khi callback cũ còn có thể ghi cookie. Nút recovery và query callback giả không được xóa trạng thái uncertain. Thất bại khi bắt đầu Google giữ nguyên marker trước đó, kể cả uncertain.

Trước khi điều hướng tới Google, memory chuyển sang trạng thái chờ và bỏ JWT để nút Back không khôi phục một form bị kẹt busy. `pageshow.persisted` bỏ snapshot memory và kiểm marker hiện tại khi tài liệu được phục hồi từ browser history cache. Test kiểm Back từ trang provider giả và phát persisted pageshow event có chủ đích; không tuyên bố test browser bật native BFCache.

Harness KOT-06 chỉ còn ở `/__oauth-check` trong Vite dev. `/auth/callback` đã được trả về React; không dùng harness và app đồng thời để điều phối cùng cookie. UI React được kiểm với Google test provider; Google live backend đã đạt ở KOT-06, không tuyên bố mọi nhánh UI mới đã được thử lại bằng Google live.

## UI và thiết kế

- Sau review ngày 2026-12-09, người dùng chọn login **02 · Góc bàn học**: nền kem, navy/coral/teal, Shiba ngồi học, cửa sổ vòm và form giấy. Có asset Shiba/head riêng nền trong suốt, WebP khoảng 107 KB/6.4 KB; không dùng nguyên concept làm UI. Xem docs/design/login-study.md.
- StudyScene chỉ phụ trách cảnh trang trí; StudyControls giữ đồng hồ lời chào và nút gió riêng, không rerender form theo tick. Chuông/dải giấy, hoa/lá và hơi trà dùng CSS transform/opacity; pause được bằng nút và dừng dưới prefers-reduced-motion. Lời chào tiếng Nhật theo giờ thiết bị, kiểm lại mỗi 30 giây/focus/visibility; buổi trưa và chiều cùng dùng こんにちは tự nhiên trong tiếng Nhật. Không thay auth/session contract.
- Nunito variable được self-host từ npm, font Nhật dùng fallback hệ thống; không gọi Google Fonts CDN.
- Form dùng label/autocomplete/type phù hợp, password show/hide, lỗi inline và error summary có focus/liên kết đến field; giữ input khi lỗi. Có trạng thái busy và feedback async.
- KOT-09 đã chuẩn hóa shared tokens/components, layout learner/admin và mobile menu/focus, đồng thời thêm 11 UI foundation tests với API mô phỏng/axe. Xem design/design-system.md và ci.md. Bộ HTTPS/auth thật vẫn giữ riêng trong xUnit.
- Đã đọc frontend-design, ui-ux-pro-max, web-design-guidelines và vercel-react-best-practices. Tra UX dataset cho focusable error summary/preserve input và React form submit; kết quả design-system chung được lọc theo theme người dùng, không dùng palette indigo hoặc testimonials không phù hợp màn hình auth.

## Kiểm chứng và chạy local

Frontend: `npm run build`, `npm run lint` trong frontend. Backend/browser regression: `dotnet test backend/Kotoba.slnx -c Release --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false`.

Chrome checks cần certificate đã trust/export, Chrome/Node/dependencies có sẵn và cổng 5174 trống; **dừng Vite dev trước khi chạy** vì Vite 8 chỉ cho một dev process mỗi project. Dừng API đang chạy trước build để tránh DLL lock trên Windows. Tests tự tạo/dừng các process riêng và guard DB `kotoba_rebuild_check`; không ghi dữ liệu test vào dev DB.

`BrowserAuthUiTests` chạy React thật với Kestrel/PostgreSQL và provider Google giả qua HTTP local. Script kiểm register/duplicate/validation, login/credentials, returnTo/Back, ba tab reload/refresh tuần tự, login/logout đồng bộ, refresh/logout race, nhiều 401 cùng lúc, 401 lặp bị chặn, 403 không refresh, mất phản hồi sau POST refresh thật và reload không replay, browser thiếu Web Locks, pending Google, callback giả không bỏ qua uncertain, Google sign-in/email collision/explicit link. Viewport 375/768/1024/1440 không tràn ngang; storage không chứa credentials. Node route.fetch ở test lost-response được thêm đúng PEM public certificate qua NODE_EXTRA_CA_CERTS; không tắt TLS validation. Failure output lọc credential headers.

Ảnh kiểm tra với tài khoản tổng hợp nằm ở `output/kot07-auth/` (gitignored). Khi chạy dev, mở `/login` hoặc `/register`; đã có phiên sẽ tự về `/learn`. VITE_API_ORIGIN mặc định local HTTPS 7041 khi dev, production mặc định cùng origin; xem frontend/.env.example. Hosting SPA cần fallback route về index.html, giữ `/api` riêng.

Kết quả regression cuối được ghi trong progress.md. KOT-06 đã commit/push `2a70095` trước khi bắt đầu KOT-07; người dùng đã yêu cầu dừng ứng dụng và commit/push KOT-07; xem commit KOT-07 trong Git log.

Nguồn đối chiếu: [React useSyncExternalStore](https://react.dev/reference/react/useSyncExternalStore), [Web Locks](https://developer.mozilla.org/en-US/docs/Web/API/Web_Locks_API), [storage event](https://developer.mozilla.org/en-US/docs/Web/API/Window/storage_event).
