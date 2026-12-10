# KOT-12 — giao diện học lesson

Branch `feat/kot-12-lesson-learning`, bắt đầu từ `44f38eb`. Phạm vi: FE đọc API KOT-10/11, course/lesson list, bản đồ isometric + list, trang đọc vocabulary/grammar, tìm từ, toggle furigana và thẻ tra từ có chi tiết/ví dụ. Không thay HTTP contract/schema hoặc publish lesson 1 dev; chưa làm gate KOT-13/media/progress/review/AI.

## Thiết kế

Giữ Playful Japanese: paper #fffaf4, ink #20334d, teal #155e59, coral #c64d3d, tint #edf7f4. Nunito cho tiếng Việt/UI, Yu Gothic UI/Meiryo cho tiếng Nhật. Canh trái, dòng đọc ngắn, font Nhật lớn và line-height đủ cho ruby. Shiba dùng asset đã có, không sinh mascot mới.

```text
Góc học tập → Khóa học → [Bản đồ | Danh sách] → Lesson
                                                 [Từ vựng | Ngữ pháp]
                                                 [Furigana bật/tắt]
                                                 ví dụ → thẻ tra từ
```

Bản đồ dùng HTML links trên nền SVG đường cong/CSS trạm nổi, không WebGL/dependency mới. Mỗi trạm lấy từ API Published, chọn tự do; không tạo bài giả/khóa giả. Trạng thái học thực sẽ nối KOT-17, không tự tạo completed/in-progress từ vị trí bài hoặc localStorage.

## Routes và quyền

- `/learn`: GET /api/courses, search/paging.
- `/learn/courses/:courseId`: GET /api/courses/{id}/lessons, search/paging, map/list bằng query `view`.
- `/learn/lessons/:lessonId`: GET /api/lessons/{id}/content; tab/query/furigana trong URL.
- Thẻ tra: GET /api/vocabulary/{id} khi mở, không dùng snapshot cached làm fallback cho 403/404. Mở thêm chi tiết/ví dụ ngay trong dialog, không rời lesson chỉ để tra nhanh.

Mọi trang trong RequireAuth; learning.use kiểm ở UI và API độc lập. Không giữ bearer hoặc học liệu riêng trong storage. Async reads dùng session client hiện có, bỏ kết quả cũ khi route/user/request thay đổi; GET có một refresh/retry theo policy phiên sẵn có. Không bổ sung mutation hoặc retry refresh tự động.

Annotation sai/mất/không ghép đúng câu → nguyên câu gốc; không tự suy đọc/tokenizer. Segment link trong lesson chỉ bật nếu target thuộc vocabulary của snapshot lesson và khớp surface. Dialog vẫn fetch lại để server xác minh quyền hiện tại. Toggle không đổi text gốc hoặc link; từ kana tra được dù không có ruby. Text/meaning/explanation render bằng React text, không HTML.

Native dialog: focus khi mở, trap Tab, Escape/Đóng, trả focus về opener hoặc vị trí hợp lý nếu opener đã mất. Khả dụng trên mobile/bàn phím; touch targets rõ, focus-visible, reduced motion. Có tải/rỗng/lỗi/404/thử lại và URL trực tiếp qua login. Đã kiểm UI mô phỏng và Chrome HTTPS/API thật bên dưới.


## Kiểm chứng và bàn giao

- Frontend `npm run build`, `npm run lint`: đạt, không dependency mới.
- `npm run test:ui`: **37/37 passed**, 12 cases learner mới trong `tests/foundation/learning.spec.ts`; API mô phỏng, viewport 320/375/768/1440, axe/overflow, map/list/tab/query/reload, câu gốc/furigana/kana/fallback/target không hợp lệ, focus trap/restore, lỗi 403/404/500 sau thành công, Draft/empty/retry và deep link qua login.
- `dotnet test backend/Kotoba.slnx -c Release --no-build --no-restore`: **32 unit + 190 integration passed, 0 failed/0 skipped**, gồm 7 Chrome HTTPS. `RealLearnerUiReadsPublishedSourceWithFuriganaAndLookup` gọi `frontend/tests/learning-ui-smoke.mjs`, đưa nguồn lesson 1 vào DB test qua API, kiểm 47 từ/5 grammar, Draft 404 → publish test → toggle/tra/chi tiết/kana/lesson 25 học tự do → unpublish 404, không lộ cache. Fixture dọn test data; production API/schema không đổi.
- Ảnh local không commit: `output/kot12-ui/map-1440.png`, `lesson-375.png`, `reader-live-mobile.png`, `reader-live-desktop.png`; đã xem ảnh thật. Local checks không đồng nghĩa GitHub CI đã chạy.

`safeReturnTo` mở rộng allowlist UUID learner course/lesson, giữ policy auth hiện có; không thêm URL ngoài hoặc đổi backend OAuth. Snapshot gắn route/user/quyền; dialog mất context không tự mở lại từ cũ.

Lesson 1 **dev vẫn Draft**, course Draft, 47 từ/5 grammar đã kiểm read-only. Learner dev có thể thấy chưa có khóa học trước gate xuất bản. KOT-13 đối chiếu nguồn/cách đọc/nghĩa/ví dụ/annotation, rà ghi chú biên soạn trước public, rồi xuất bản và kiểm learner. Không dùng publish trong DB test thay kiểm nội dung. Audio/kanji/progress/review/AI theo ticket sau; không đặt nút giả.


Cập nhật KOT-13 ngày 2026-12-10: trạng thái Draft ở trên là mốc lịch sử KOT-12. Lesson 1/course dev đã Published sau đối chiếu nguồn và gate Moderator → Learner thật. Xem [kết quả KOT-13](lesson-one-acceptance.md).
