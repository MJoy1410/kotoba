# Kotoba — hướng giao diện đã chọn

Ngày chốt hướng: 2026-12-05.

## Đã thống nhất

Người dùng chọn **03 — Playful Japanese** từ ba ảnh phác thảo Dashboard.

Ảnh tham chiếu được giữ trong repository documentation: [Playful Japanese](kotoba-playful-reference-2026-12-05.png).

- Cảm giác thân thiện, vui và có bản sắc Nhật; phù hợp người học trưởng thành.
- Hướng màu theo ảnh: coral, teal, nền sáng, chữ navy và điểm nhấn vàng nhẹ.
- Góc bo mềm, minh họa vừa phải, tiến độ học dễ nhận ra và CTA rõ ràng.
- Dùng nhất quán cho màn hình học; màn hình admin dùng cùng hệ màu nhưng giảm trang trí để thao tác dữ liệu dễ hơn.
- Chữ Nhật và tiếng Việt phải dễ đọc, tương phản và focus đáp ứng accessibility; khoảng trống đủ cho đọc/học dài.
- Ảnh là concept để định hướng, không phải yêu cầu sao chép mọi chi tiết, câu chữ hoặc số liệu mẫu. Design tokens/font/component và bố cục mobile sẽ được thiết kế khi làm FE.
- Không dùng theme của prototype HTML xanh cũ làm theme chính.

## Mascot đã chọn — Shiba

Ngày 2026-12-05, người dùng chọn **03 · Shiba** trong ba mẫu cáo/mèo/Shiba. Đây là mascot của Kotoba, thay cho chú cáo trong ảnh Dashboard phác thảo.

Mẫu đã chọn: [Shiba — toàn thân và biểu tượng thu nhỏ](kotoba-shiba-concept-2026-12-05.png).

- Giữ đặc điểm nhận diện: đầu và má tròn, tai tam giác ngắn, lông cam/coral, mõm/bụng trắng kem, hai đốm lông mày sáng, đuôi cuộn, khăn teal và nét viền navy.
- Bản toàn thân ôm sách tiếng Nhật; bản đầu đơn giản dùng để phát triển biểu tượng cạnh wordmark và favicon.
- Phong cách vui vẻ, thân thiện và nhất quán với Playful Japanese. Giữ khả năng đọc/học là trọng tâm, không để mascot che nội dung hoặc nút thao tác.
- Tên riêng chưa được người dùng chốt; không tự coi tên gợi ý Koto trước đó là đã được duyệt.
- Ảnh hiện tại là concept được chọn, gồm nền và chữ trình bày. Khi làm asset UI cần xuất riêng bản toàn thân, icon và các biểu cảm với nền phù hợp/transparent; không dùng nguyên bảng concept làm favicon hoặc asset production.
- Không đổi lại thành cáo/mèo hoặc tự phát triển một mascot khác trong các chat tuần sau.

## Khi triển khai

### Login/register — Góc bàn học đã chọn

Ngày 2026-12-09, người dùng chọn **02 · Góc bàn học** từ năm bản phác thảo login và yêu cầu triển khai. Mẫu: [Góc bàn học](kotoba-login-study-reference-2026-12-09.png). Giữ Shiba ngồi viết bên sách/cốc trà, cửa sổ vòm, nền kem, form giấy sáng và điểm nhấn coral/teal. Form là HTML thật; không dùng cả ảnh concept làm giao diện.

Đã bổ sung chuông gió/dải giấy đung đưa, cành hoa/lá rung nhẹ, cánh hoa rơi và hơi trà. Có nút tắt/bật gió; `prefers-reduced-motion` luôn được ưu tiên. Form và nút không rung theo cảnh. Góc trên có lời chào **tiếng Nhật theo giờ thiết bị**, cập nhật khi đổi buổi/quay lại tab; không dùng giờ backend hoặc timezone tài khoản chưa đăng nhập. Chi tiết: [thiết kế và asset](login-study.md).

### Định hướng landing page

- Người dùng yêu cầu landing page giới thiệu Kotoba là nền tảng **học tiếng Nhật**, không đóng khung thương hiệu/thông điệp tổng quan trong N5–N4 vì sẽ mở rộng trình độ về sau.
- Không dùng tiêu đề như “Từng bước từ N5 đến N4” hoặc cặp course N5/N4 làm giới hạn toàn bộ sản phẩm trên landing page.
- Có thể giới thiệu theo nhu cầu: bắt đầu học, củng cố nền tảng, nâng cao trình độ; chỉ hiển thị nội dung/khóa học thực sự khả dụng và không tự hứa hỗ trợ mọi cấp độ ngay khi chưa có dữ liệu.
- Việc đổi thông điệp landing không tự mở rộng phạm vi dữ liệu demo, enum/check level hoặc toàn bộ schema hiện tại. Các thay đổi về số cấp độ sẽ được thiết kế riêng khi triển khai course.
- Landing page dùng Shiba và theme Playful Japanese. Ngày 2026-12-05, người dùng **tạm chọn bản cuộn dài theo section**, chưa coi là thiết kế cuối cùng. Mẫu tham chiếu: [Landing page cuộn dài — tạm chọn](kotoba-landing-scroll-provisional-2026-12-05.png).
- Người dùng thích header/hero có Shiba của mẫu đầu; giữ hướng phần mở đầu đó khi thiết kế lại phần dưới.
- Landing page được phép dài và chia thành các mục lớn để khám phá qua thao tác cuộn, không ép toàn bộ tính năng vào một trang nhìn ngắn. Định hướng: hero → học theo lesson → nghe hiểu kèm bài tập → kanji riêng → ôn tập → AI → đăng ký/footer.
- Chuyển nhịp bằng khoảng trắng, nền section, minh họa và bố cục xen kẽ; khi triển khai có thể dùng motion nhẹ theo cuộn. Giữ cuộn tự nhiên, nội dung và thao tác dùng được bằng bàn phím, tôn trọng prefers-reduced-motion. Không áp dụng scroll-jacking hoặc bắt buộc full-screen snapping chỉ vì muốn hiệu ứng.
- Ảnh tạm chọn thể hiện bố cục tĩnh; typography, nội dung minh họa, tỷ lệ trên mobile và motion cần kiểm tra trên web thật. Chưa triển khai landing page và chưa chốt riêng từng hiệu ứng cuộn.

Đọc bốn skill frontend đã yêu cầu: frontend-design, ui-ux-pro-max, web-design-guidelines, vercel-react-best-practices theo phạm vi công việc. Dùng mẫu Shiba đã chọn làm tham chiếu khi phát triển asset; chưa tạo hàng loạt biểu cảm/animation ngoài phạm vi task được yêu cầu. Tạo asset được chọn với bản gốc và tên file rõ ràng; không để ảnh tham chiếu duy nhất trong thư mục Temp của máy.


### Điều chỉnh góc học tập sau phản hồi ngày 2026-12-10

Người dùng phản hồi màn học chưa đúng theme, thiếu vẻ vui nhộn, motion và thanh điều hướng bên cạnh. Bản KOT-12 cũ chỉ giữ palette/asset chưa đáp ứng cảm giác mẫu; không coi việc build/test đạt là đã được người dùng duyệt thiết kế.

Bản sửa ở `codex/playful-learning-ui`: desktop có side rail rộng 232px (200px ở màn hẹp), active coral, icon nét và profile; mobile chuyển disclosure menu bàn phím. Góc học tập có lời chào ngắn, cảnh Fuji/torii/sakura SVG, Shiba lớn tương tác, thẻ bài/từ từ dữ liệu Published thật và thẻ course dạng sách. Không thêm số tiến độ, streak hoặc số cần ôn giả để lấp dashboard. Menu Kanji/Ôn tập/Nghe/AI hiện Sắp có, không link hoặc hành động giả.

Motion có entrance 420ms, Shiba chào hai nhịp hữu hạn, bong bóng chào khi bấm, phản hồi sách/nút/menu theo thao tác và dialog mở nhẹ. Nút Hiệu ứng bật/tắt theo phiên; prefers-reduced-motion luôn được ưu tiên và cập nhật khi cài đặt hệ thống đổi. Vùng văn bản Nhật đứng yên. Dùng ảnh Shiba WebP hiện có, không tạo mascot mới/dependency/model. Scenery là SVG riêng, không dùng ảnh concept thay HTML.

Sau tự review ảnh, sửa hero từ overflow hidden sang clip để focus/animation không cuộn panel nội bộ và cắt lời chào. Có kiểm vị trí heading/scrollLeft/scrollTop ngoài axe/overflow toàn trang. Chi tiết kiểm chứng cuối buổi ở progress.md. Bản này là implementation để người dùng review; chưa ghi là thẩm mỹ đã được chấp thuận.


Điều chỉnh tiếp theo theo ảnh phản hồi: bỏ giới hạn 1540px của learner shell để trải hết viewport, giữ gutter nội bộ 22–40px. Hiệu ứng chuyển thành nút icon nguồn 44px ở góc phải banner; tooltip/aria-pressed mô tả bật/tắt và tôn trọng reduced-motion. Tài khoản/đăng xuất chuyển khỏi sidebar/profile footer lên dropdown avatar/tên/chevron góc phải toolbar. Dropdown đóng khi Escape, click ngoài, focus rời hoặc đổi route; không thêm thông báo/theme mode từ ảnh tham khảo ngoài ba yêu cầu. Mobile giữ avatar gọn và menu điều hướng riêng.


Khu Admin/Moderator đã được yêu cầu đồng bộ UI/UX sau learner. Dùng cùng shell full-width, sidebar và account dropdown; nội dung quản trị giảm cảnh trang trí, ưu tiên thao tác, badge trạng thái, nhóm search/reload, card/library và form dài có nút lưu dễ tìm. Không áp dụng cảnh Shiba chuyển động trong vùng biên tập văn bản. Xem design-system.md phần Admin/Moderator workspace; đây là implementation để review, không tự đánh dấu người dùng đã duyệt thiết kế.
