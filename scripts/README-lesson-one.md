# Chuẩn bị nội dung lesson 1 cho KOT-11

Đây là maintenance local cho nguồn đã cung cấp, không phải tính năng import CSV/Excel của KOT-31.

```powershell
node scripts/prepare-lesson-one.mjs
```

Lệnh không gọi API hoặc đổi DB. Đọc đúng 47 dòng bảng từ ở `resource/knowledge/JLPT-N5/lessons/lesson-01.md`; tạo `lesson-01.curriculum-draft.json` chứa 47 entry, 5 grammar và 5 ví dụ chọn từ nguồn. Kiểm nguyên văn câu Nhật/bản dịch còn có trong Markdown; giữ SHA và trạng thái nguồn. Tóm tắt ngữ pháp, loại từ, full reading và annotation là bổ sung biên tập cần review. Không tự tokenizer, không gọi AI/model hoặc xử lý lại audio.

Ba canonical `.context.json` transcript được giữ dưới dạng tham chiếu/SHA/cờ xác minh; không nhập audio, đáp án hoặc ASR gốc vào learner API. Những phần đó thuộc media/practice/AI sau.

`apply-lesson-one-draft.mjs` chỉ gọi `https://localhost:7041` qua API có quyền. Nó nhận JSON `{email,password}` qua stdin, credentials phải lấy từ secret local, không đưa vào argument/shell history/commit. Node cần `NODE_EXTRA_CA_CERTS` trỏ `frontend/.certs/localhost.pem`, không tắt TLS verification. Script dùng Admin đã tồn tại, tạo course/lesson Draft và entry/links/grammar; giữ token/cookie trong memory rồi logout. Không tự cấp Admin hoặc publish.

CreateOnly theo marker `[source:n5-l01-...]` ở usageNote/explanation; rerun giữ các entry/grammar đã có thay vì ghi đè chỉnh sửa tay. Đã kiểm hai lượt apply vẫn cùng lesson ID, 47 từ/5 grammar. Nếu lỗi giữa chừng, review Draft trước khi chạy lại; script không tự retry. Đây chưa là transaction toàn bộ file hoặc import preview/confirm tổng quát.

Trạng thái dev sau KOT-11: lesson `ce80744e-d9a3-4088-8251-8c0b2a2de83b` vẫn Draft. Mở `/admin/lessons/ce80744e-d9a3-4088-8251-8c0b2a2de83b/content` sau đăng nhập để review. Không coi là KOT-13 Done; cần kiểm nội dung, đọc/furigana/tra từ trên màn Learner ở KOT-12–13.


## KOT-13 — bản đã review/xuất bản

Xem [gate và cách chạy](../docs/lesson-one-acceptance.md). `lesson-01.review.json` khóa SHA nguồn, giữ ghi chú sử dụng cho learner và thêm ví dụ nguồn không annotation; converter hiện tạo 6 ví dụ grammar, vẫn 47 từ/5 grammar. Tên file/template vẫn Draft, status dev quản lý riêng qua API. `apply-lesson-one-draft.mjs` chỉ tạo mới; từ chối existing reviewed lesson có nội dung để tránh duplicate sau khi bỏ marker. Bảo trì bản hiện có dùng `frontend/tests/lesson-one-dev-gate.mjs`: mặc định preflight, `--apply` rõ ràng cho cập nhật/xuất bản local. Khi Published chỉ kiểm đọc; không ghi đè live. Dev lesson/course đã Published sau gate KOT-13 ngày 2026-12-10.
