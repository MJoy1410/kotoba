# KOT-14 — nhập bài kanji mẫu đầu tiên

Nguồn: `resource/knowledge/JLPT-N5/kanji/lesson-01.md`, bài “Số đếm (1)”,
5 chữ 一・二・三・四・五; ảnh nguồn PDF 1–2 đã đối chiếu On/Kun, mẹo nhớ và số nét.

```powershell
node scripts/prepare-kanji-lesson-one.mjs
$env:NODE_EXTRA_CA_CERTS = Join-Path (Get-Location) 'frontend/.certs/localhost.pem'
node scripts/apply-kanji-lesson-one-draft.mjs         # preflight, không ghi nội dung
node scripts/apply-kanji-lesson-one-draft.mjs --apply # tạo Draft nếu còn thiếu
node frontend/tests/kanji-one-dev-gate.mjs           # Chrome/API thật, chỉ đọc nội dung
```

Converter không gọi API, giữ SHA nguồn, dữ liệu 5 chữ, 24 mục từ và 5 ví dụ riêng.
Apply nhập 5 chữ/Hán Việt/nghĩa/On/Kun/số nét; mnemonic gồm mẹo nhớ/luyện viết/điểm
cần nhớ/citation. Nhập 24 entry từ/cụm từ vào thư viện dùng chung, liên kết chữ đã
kiểm tra và gắn vào đúng group bài/chữ; lưu 5 câu ví dụ riêng trong bài. Giữ nguyên
cách đọc cả từ đã biên tập, không tự ghép On/Kun, không nhét từ/ví dụ vào mnemonic.
Không đoán loại từ chi tiết khi nguồn không cho; dùng nhãn chung “Từ/cụm từ”. Entry
được reuse khi cách viết/reading/nghĩa/level khớp duy nhất; nếu mơ hồ thì dừng để review.

Apply chỉ gọi `https://localhost:7041`, dùng Admin đã có từ
`output/local-admin-credentials.txt` (gitignored); credentials/token không vào output
hoặc Git. Không tạo user/nâng role/publish. Yêu cầu đúng một khóa Kanji N5 hoạt động,
từ chối sửa chữ khác nguồn hoặc bài Published/archived. Từng API mutation có transaction;
đây không phải import toàn file nguyên tử hoặc KOT-31. Khi lỗi phải review state trước
khi chạy lại; không tự retry. Chạy lại bài đã nhập đúng chỉ kiểm, không tạo bản sao.

Bài/khóa giữ Draft. Gate đọc lại UI/API, kiểm thứ tự 5 chữ, nội dung 四, toàn bộ 24 từ
và 5 câu gốc/cách đọc/bản dịch theo từng chữ, responsive 375/1440 và 404 cho learner
route; ghi report/ảnh vào `output/kot14-kanji-source/`. Đã nhập 24 từ/5 ví dụ; chưa
publish hoặc nhập 4 nhóm bài tập/ảnh PDF. Bài tập cần ánh xạ ở KOT-18–21 (không chấm
nét viết tay); PDF/ảnh nguồn qua cơ chế media KOT-15–16; chưa xây RAG.
