# Kotoba

Nền tảng học tiếng Nhật theo bài học, kết hợp từ vựng, ngữ pháp, kanji, bài tập nghe, flashcard và AI hỗ trợ học tập.

**Trạng thái:** đã có yêu cầu, thiết kế kiến trúc/database, hướng giao diện và backlog. Backend/frontend chính đang ở giai đoạn chuẩn bị triển khai; repository hiện chưa có ứng dụng Fullstack chạy được.

## Công nghệ đã chọn

| Thành phần | Lựa chọn |
| --- | --- |
| Frontend | React + TypeScript |
| Backend | ASP.NET Core Web API |
| Database | PostgreSQL, EF Core Code First, Npgsql |
| Xác thực | ASP.NET Core Identity tùy chỉnh, JWT, refresh token, Google OAuth |
| Phân quyền | Learner, Moderator, Admin; quyền theo role_claims, không có user_claims |
| AI | Gemini API và Ollama local qua backend adapters |
| File | Lưu local khi phát triển, database giữ metadata/storage key |

## Phạm vi dự kiến

- Học tự do theo lesson sau khi đăng nhập; mỗi tài khoản có tiến độ và ghi chú riêng.
- Từ vựng có cách đọc, nghĩa, ví dụ và bản dịch; kanji có lộ trình riêng, liên kết hai chiều với từ vựng.
- Nghe hiểu nằm trong từng lesson: audio dùng chung cho nhóm câu, chọn hình/đáp án, đúng–sai và điền từ. Người học được nghe lại, trả lời cả nhóm rồi nộp để xem kết quả.
- Bài tập được chấm ở backend; phiên bản đề giữ nguyên lịch sử kết quả khi nội dung được cập nhật.
- Flashcard và lịch ôn riêng cho người học.
- AI sửa câu, giải thích theo lesson và hội thoại bằng văn bản.
- Quản trị nội dung, upload học liệu, import CSV/Excel có preview. Moderator được xuất bản bài trực tiếp.

Phạm vi dữ liệu mẫu ban đầu tập trung vào những bài học nền tảng; thương hiệu và landing page không đóng khung sản phẩm trong một cặp cấp độ.

## Giao diện

Theme đã chọn: **Playful Japanese**, màu coral–teal và mascot **Shiba**.

![Mascot Shiba của Kotoba](docs/design/kotoba-shiba-concept-2026-12-05.png)

Ảnh là concept được chọn, chưa phải giao diện hoặc bộ asset production đã triển khai. Landing page đang được phác thảo.

## Tài liệu

- [Kiến trúc và module](docs/architecture.md)
- [Thiết kế database và ràng buộc nghiệp vụ](docs/database-design.md)
- [Sơ đồ DBML](docs/kotoba.dbml)
- [Backlog 8 tuần, 34 ticket](docs/backlog.md)
- [Theme và mascot](docs/design/theme.md)
- [Kiểm tra nguồn bài tập nghe](docs/listening-source-review.md)
- [Tiến độ và bàn giao](docs/progress.md)
- [Hướng dẫn các chat theo tuần](docs/session-guide.md)

Schema phần nghe đang cần cụ thể hóa nhóm câu hỏi và hình ảnh theo báo cáo nguồn trước khi tạo entity/migration tương ứng.

## Tổ chức dự kiến

```text
frontend/            # React + TypeScript, sẽ tạo khi triển khai
backend/             # Domain, Application, Infrastructure, API và tests
docs/                # Thiết kế, kế hoạch và các quyết định
```

Hiện có thư mục docs; chưa có lệnh chạy backend/frontend chính. Hướng dẫn cài môi trường và chạy ứng dụng sẽ được bổ sung cùng các ticket đầu tiên.

## Dữ liệu local và secrets

PDF/audio nguồn, file upload, database data, API key và OAuth secrets không nằm trong repository. Đưa cấu hình bí mật vào environment hoặc .NET User Secrets khi triển khai; chỉ commit file mẫu không có giá trị thật.

Prototype cũ, cấu hình hosting Sites, output sinh tự động và file tạm được loại khỏi Git. Chúng không phải ứng dụng chính của repository này.
