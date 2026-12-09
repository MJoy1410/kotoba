# Login/register — Góc bàn học

Người dùng duyệt mẫu **02 · Góc bàn học** ngày 2026-12-09, sau đó duyệt triển khai gió nhẹ và lời chào bằng tiếng Nhật. Mẫu gốc: [ảnh được duyệt](kotoba-login-study-reference-2026-12-09.png). Đây là cải tiến KOT-07; không phải hoàn thành design system/CI KOT-09.

## Bố cục và chuyển động

Desktop: Shiba và góc bàn học bên trái, form giấy sáng bên phải; header chứa logo, lời chào và nút gió. Mobile: Shiba thu gọn phía trên, form đầy chiều ngang bên dưới. Nunito tự host; Nhật ngữ dùng font fallback hệ thống. Chữ/form dựng HTML thật. CTA coral được làm đậm hơn ảnh concept để chữ trắng dễ đọc.

`StudyScene.tsx` chứa cảnh SVG/CSS và ảnh Shiba độc lập; `study-scene.css` chứa responsive/motion. Chuông và dải giấy xoay quanh điểm treo, hoa/lá rung biên độ nhỏ, ba cánh hoa bay chậm và hai làn hơi trà. Các lớp trang trí `aria-hidden`, không bắt pointer hoặc che thao tác. Animation chỉ đổi transform/opacity. Nút gió pause tất cả lớp; cài đặt giảm chuyển động của thiết bị tắt animation, ẩn cánh hoa/hơi trà và vô hiệu hóa nút bật lại. Không phát âm thanh.

Lời chào dùng giờ local thiết bị (`Date.getHours`), không xin vị trí và không dùng DB/user timezone. Kiểm mỗi 30 giây, khi focus hoặc visibilitychange. Buổi trưa/chiều đều dùng **こんにちは** — không dịch máy ra một lời chào buổi trưa thiếu tự nhiên.

| Giờ local | Nội dung |
| --- | --- |
| 05:00–10:59 | おはようございます |
| 11:00–13:59 | こんにちは |
| 14:00–17:59 | こんにちは |
| 18:00–21:59 | こんばんは |
| 22:00–04:59 | 夜更かししすぎないでね |

`StudyControls` giữ timer riêng, cleanup listener/interval khi unmount; không đưa đồng hồ vào auth store, không rerender form theo tick, không đổi refresh/session. Không lưu sở thích mới trong Web Storage; nút gió áp dụng trong màn hình hiện tại.

## Asset và nguồn tạo

Dùng công cụ image generation tích hợp, tham chiếu đúng Shiba đã chọn và mẫu login. Không dùng CLI/API key. Sau đó resize PNG giữ alpha và mã hóa WebP bằng sharp-cli tạm thời; không thêm npm dependency.

| File trong frontend/src/assets | Vai trò |
| --- | --- |
| shiba-study.png | PNG nguồn trong project, 1100×825, alpha |
| shiba-study.webp | Ảnh chạy trên web, 106,660 bytes |
| shiba-head.png | PNG nguồn trong project, 144×144, alpha |
| shiba-head.webp | Icon cạnh wordmark, 6,396 bytes |

Prompt cảnh học:

> Production website illustration asset on genuinely transparent background, NOT a UI mockup. Reference 1 is exact Kotoba Shiba identity; reference 2 shows the approved study-desk scene. Extract/recreate only the large central Shiba studying vignette: same cheerful orange/cream round Shiba, short triangular ears, pale brows, teal scarf, thick smooth navy outlines, rounded cheeks, closed smiling eyes, curled tail to viewer right. Seated behind an open Japanese textbook, right paw holding pencil on viewer left, other paw resting on page. Book has あ and 日本語, coral page edges. To far left 3 upright teal/coral/cream Japanese learning books and a small cream tea mug on saucer. No steam (will animate separately). No plant, no window, no cherry branch, no bell, no floating particles, no text heading, no brand logo, no table or room/background. Transparent space around isolated full vignette; composition wide 4:3 with Shiba dominating center-right, books/mug lower left, open book bottom center. Match the approved reference's friendly professional clean 2D illustration, flat colors with gentle warm highlights, not glossy 3D. Whole vignette fully within canvas, no cut off edges, transparent alpha. This is the illustration used inside real HTML/CSS webpage; include no controls or form.

Prompt icon:

> Create a production transparent-background mascot icon, ONLY the smiling Shiba HEAD and tiny teal neckerchief from this identity reference. Preserve EXACT same Kotoba orange/cream Shiba, rounded cheeks, short triangular ears, white eyebrow spots, happy closed eyes, navy thick outline, small coral cheeks. Clean flat 2D professional vector-like raster, centered face nearly fills square canvas with safe transparent margin 5%. No body, no book, no words, no backdrop circle, no frame, no logo text, no reference-sheet layout. This is for a 48px brand icon and must be legible at small size. Genuine alpha transparency.

## Kiểm chứng

`npm run build` và `npm run lint` đạt. Chạy `BrowserAuthUiTests` qua HTTPS Kestrel/PostgreSQL thật với provider Google giả: đạt 1 xUnit case, gồm regression auth đa tab và các nhánh mới. Test cài clock trước navigation để timer React dùng đồng hồ kiểm soát, kiểm các mốc giờ và tự chuyển buổi khi vẫn mở trang; đặt lại giờ thật trước khi kiểm login/JWT. Test kiểm CSS animation bị tắt khi reduced motion và chuyển pause/running bằng nút. Ảnh desktop/mobile ở `output/kot07-auth` (gitignored). Không tuyên bố toàn bộ 122 integration được chạy lại trong lượt UI này.
