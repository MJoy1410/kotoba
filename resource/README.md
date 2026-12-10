# Học liệu nguồn Kotoba

Tài liệu người dùng cung cấp, được kiểm kê ngày 2026-12-09. Giữ nguyên file và tên nguồn; chưa nhập thành lesson, quiz, transcript hoặc đáp án trong ứng dụng.

## Bản chuẩn hóa Markdown

Học liệu N5 được chia thành hai thư mục cùng cấp:

```text
knowledge/JLPT-N5/
├── lessons/             # Từ vựng, ngữ pháp, đọc hiểu, nghe và hội thoại
│   ├── lesson-01.md
│   ├── lesson-01.*.json # Dữ liệu chuyển đổi và ghi nhận review
│   ├── assets/          # Ảnh bài học
│   └── transcripts/     # Transcript, bản dịch và đáp án nghe
└── kanji/               # Lộ trình Kanji, có bài học và ảnh riêng
```

- [N5 - Bài 1: Tên của bạn là gì?](knowledge/JLPT-N5/lessons/lesson-01.md): bản mẫu chờ duyệt, chuyển nội dung PDF sang từ vựng, ngữ pháp, đọc hiểu, nghe hiểu và hội thoại. Có trang nguồn, ảnh đối chiếu và liên kết audio; chưa nhập vào ứng dụng.
- [Kanji N5 - Bài 1: Số đếm (1)](knowledge/JLPT-N5/kanji/lesson-01.md): chuẩn hóa riêng từ EBOOK KANJI N5 MỚI, PDF 1-5; gồm 一・二・三・四・五, cách đọc, mẹo nhớ, mẫu viết, từ ghép, ví dụ và bài tập kèm đáp án biên tập. Có ảnh đủ 5 trang nguồn. KOT-14 đã nhập 5 chữ, 24 mục từ và 5 ví dụ vào bài Draft của khóa Kanji N5; giữ câu gốc/cách đọc/bản dịch. Bài tập và PDF chưa nhập. Xem `scripts/README-kanji-one.md`.
- Các lesson còn lại chưa chuẩn hóa; quy ước hiện tại được ghi ngay trong bản mẫu để điều chỉnh sau khi duyệt.
- [Transcript 3 file nghe N5 bài 1](knowledge/JLPT-N5/lessons/transcripts/lesson-01/README.md): có Markdown và JSON kèm mốc thời gian; bản `.context.*` đã chốt biên tập làm nguồn RAG, có bản dịch và đáp án. ASR gốc được giữ riêng để truy vết.

| Nhóm | Reading | Listening/media |
| --- | --- | --- |
| JLPT-N5 | 2 PDF: Đa Giác Quan (321 trang), Kanji (133 trang) | 60 file trong 25 thư mục bài |
| JLPT-N4 | 2 PDF: Đa giác quan (350 trang), Kanji (181 trang) | 86 file |
| Tổng | 4 PDF | 146 file |

Tổng 150 file nguồn, 537.121.384 byte (~512,24 MiB). `manifest.json` ghi đường dẫn, dung lượng, SHA-256, container và số trang/thời lượng để đối chiếu khi chuyển máy hoặc nhập học liệu. Hai file README/manifest không tính vào tổng file nguồn.

## Kết quả kiểm tra

- Không có file rỗng hoặc trùng SHA-256; header nhận dạng được cả 150 file.
- `pdfinfo` đọc được cả 4 PDF, không có mật khẩu; đã render và xem trang đầu của từng file, nhận diện đúng N4/N5 và Kanji/Đa Giác Quan. Kanji N4 có cảnh báo font Symbol/ArialNarrow từ Poppler, nhưng trang đầu vẫn render/đọc được; chưa kiểm toàn bộ trang.
- Chrome đọc được metadata và thời lượng dương của cả 146 media. Đây là kiểm tra mở file/metadata, chưa giải mã hoặc nghe trọn mọi recording và chưa xác nhận mapping với từng câu hỏi.
- `JLPT-N5/listening/File Nghe N5 ĐGQ/Bài 2/CD2.3` là container MP4, dài khoảng 159,189 giây, không phải MP3. Giữ nguyên tên/file; báo cáo nguồn trước đó ghi nhận cả video và audio trong container này. Không tự tách hoặc đổi định dạng.
- Tên Nhật, dấu tiếng Việt Unicode và khoảng trắng được giữ nguyên. Bài 23 N5 có CD23.1/CD23.3; chưa kết luận thiếu CD23.2 khi chưa đối chiếu nội dung bài. Không suy ra đủ mọi track N4 chỉ từ số lượng file.

Chi tiết khảo sát bài nghe N5 trước đây: [listening-source-review.md](../docs/listening-source-review.md). Đường dẫn nguồn cũ D:/JLPT N5 trong báo cáo đó là lịch sử; bản nguồn trong project hiện ở đây.

## Lấy file khi clone

Các PDF/MP3/M4A và CD2.3 dùng **Git LFS**; bản PDF N5 lớn hơn giới hạn file Git thông thường. Sau khi cài Git LFS:

```powershell
git lfs install
git lfs pull
```

Nếu chỉ thấy file văn bản bắt đầu bằng `version https://git-lfs.github.com/spec/v1`, đó là pointer chưa tải nội dung. CI hiện không cần đọc học liệu nên có thể checkout pointer; không đưa nguồn này vào frontend bundle tự động.
