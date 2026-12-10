# Kotoba — hướng dẫn 8 chat theo tuần

Mỗi chat là một không gian làm việc của người dùng cho một chặng trong backlog. Không phải tám agent được giao code song song. Chat hiện tại giữ phần requirement/thiết kế chung; tám chat theo tuần dùng để triển khai lần lượt.

## Tài liệu đầu vào của mọi chat

Đường dẫn hiện tại: `D:/Software Learning/personal-project/docs/`.

1. `progress.md`: trạng thái thực tế và bàn giao mới nhất.
2. `backlog.md`: ticket, phụ thuộc, giờ dự kiến và gate của tuần.
3. `architecture.md`: module, layering và các quyết định hệ thống.
4. `database-design.md` + `kotoba.dbml`: dữ liệu, invariants, Identity/role claims và phiên bản đề.

Đọc lại bản hiện tại khi bắt đầu công việc, không chỉ dùng bản tóm tắt trong prompt khởi tạo. Nếu repo chính được chuyển sang thư mục khác, cập nhật đường dẫn tài liệu này và progress.md.

## Phân chia chat

| Tuần | Chủ đề | Tickets |
| --- | --- | --- |
| 1 | Foundation & Identity | KOT-01–05 |
| 2 | Google OAuth, phân quyền & UI nền | KOT-06–09 |
| 3 | Lesson & nội dung học | KOT-10–13 |
| 4 | Kanji, media & tiến độ | KOT-14–17 |
| 5 | Bài tập & phiên bản đề | KOT-18–21 |
| 6 | Flashcard & dashboard | KOT-22–25 |
| 7 | Gemini, Ollama & AI Tutor | KOT-26–30 |
| 8 | Import, kiểm tra & demo CV | KOT-31–34 |

## Cách bắt đầu và kết thúc

Tám chat đã tạo trong project local hiện tại của ứng dụng Codex ngày 2026-12-04. ID dưới đây dùng để tra cứu đúng chat, không phải mã ticket. Tạo chat không có nghĩa đã bắt đầu triển khai.

| Tuần | Tickets | Chat ID |
| --- | --- | --- |
| 1 | KOT-01–05 | `01a241f9-f272-74b2-9a3c-26f9d1d70a37` |
| 2 | KOT-06–09 | `01a241f9-fe48-7f23-b640-391a1da7b3f8` |
| 3 | KOT-10–13 | `01a241fa-09b9-7fe3-bee9-283e097ccf13` |
| 4 | KOT-14–17 | `01a241fa-15c6-7300-b7b5-afebe144804c` |
| 5 | KOT-18–21 | `01a241fa-219e-7b62-850f-7557d8e4ca56` |
| 6 | KOT-22–25 | `01a241fa-30d5-7420-9f2b-78ee44ccfb2f` |
| 7 | KOT-26–30 | `01a241fa-3e61-71b0-81ae-78847da12563` |
| 8 | KOT-31–34 | `01a241fa-4a93-7a83-8766-0a6a23dd9d98` |

- Sau khi tạo, mỗi chat chỉ xác nhận phạm vi và chờ. Chưa có tuần nào được coi là bắt đầu.
- Khi sẵn sàng, người dùng mở chat tương ứng và nhắn: “Bắt đầu tuần này, đọc tài liệu bàn giao rồi thực hiện ticket đầu tiên chưa xong.”
- Agent kiểm tra prerequisite và tiến độ trước khi code. Phần chưa có quyết định, như checkout chính hoặc model Ollama, phải được làm rõ khi cần, không tự đoán.
- Mỗi buổi chia công việc vừa 1–2 giờ và giải thích ngắn các quyết định quan trọng để người dùng hiểu project cho mục tiêu CV fresher.
- Từ sau buổi KOT-01, phần BE làm theo cách hướng dẫn code tay: agent nêu mục tiêu/flow, đưa code và chỉ rõ file theo từng bước nhỏ; người dùng tự gõ, chạy và báo kết quả, agent review rồi mới sang bước tiếp. Không tự sửa code BE hoặc chạy migration trừ khi người dùng yêu cầu làm giúp. Người dùng vẫn có thể yêu cầu agent commit/push kết quả.
- Style C#: giữ khai báo class/method/constructor trên một dòng khi vẫn dễ đọc; chỉ ngắt dòng nếu quá dài, theo thói quen người dùng.
- Quyết định API mới nhất 2026-12-09: dùng ASP.NET Core **Controllers** cho các HTTP routes, không thêm Minimal API endpoint trong ticket sau. Controller giữ mỏng và gọi Application; validation nghiệp vụ vẫn ở Application sau normalize, MVC giữ kiểm binding. Đọc controllers.md trước khi thêm controller/action.
- Mỗi bước hướng dẫn BE cần có mục tiêu, flow, giải thích các phần code quan trọng và cách kiểm chứng; không chỉ đưa code/lệnh build. Giải thích đủ để người dùng hiểu vì sao làm và có thể trình bày khi phỏng vấn, rồi chờ người dùng thực hiện trước khi chuyển bước.
- Trước khi triển khai xác thực, hướng dẫn cấu hình và kiểm chứng HTTPS local cho frontend/API, certificate, cookie Secure và CORS; skeleton KOT-01 hiện chỉ mới được kiểm tra khởi động bằng HTTP.
- Cuối buổi cập nhật progress.md. Cuối tuần tóm tắt gate đã đạt, check thực tế, lỗi còn lại và việc tiếp theo; không chỉ gửi “xong”.
- Không tự chuyển sang tuần tiếp theo hoặc gửi lệnh triển khai cho chat khác khi người dùng chưa yêu cầu.
- Các chat học/giải thích riêng có thể cùng đọc tài liệu nhưng tránh cùng sửa code hoặc quyết định kiến trúc trái nhau. Quyết định mới được cập nhật về tài liệu chung.

## Skill frontend

### Bổ sung cho chat tuần 3 — 2026-12-09

Người dùng đã chốt **furigana bật/tắt** và **bấm từ để tra nhanh** vào phạm vi tuần 3. Đọc `../requirement.md`, mục FR-READING-UI, cùng phần bổ sung tuần 3 trong backlog trước KOT-11.

- KOT-11: dữ liệu cách đọc theo đoạn và liên kết đoạn từ trong ví dụ tới vocabulary entry, có validation khi sửa câu; thiết kế lưu trữ/contract trước code và migration.
- KOT-12: bật/tắt furigana, bấm từ mở thẻ kana/nghĩa/xem chi tiết, dùng được trên mobile/bàn phím và đúng quyền Published.
- KOT-13: kiểm chứng bằng ví dụ thật; câu gốc không thay đổi, không có annotation vẫn đọc được, không lộ Draft.
- Tuần 4 / KOT-14–16: nối thẻ tới chi tiết kanji. Tuần 6 / KOT-23: nối thêm vào ôn khi backend review đã có.
- Không tokenizer văn bản bất kỳ, không tự import dữ liệu repo ngoài, không tự ẩn furigana theo mức biết chữ. Ước lượng giờ cũ cần review vì thêm scope và hiện có hai người cộng tác.
- Đây là cập nhật yêu cầu/bàn giao, không phải lệnh bắt đầu code; giữ cách hướng dẫn BE từng bước khi người dùng bắt đầu tuần 3.

Landing page tạm chọn: bản cuộn dài theo section, ảnh `docs/design/kotoba-landing-scroll-provisional-2026-12-05.png`. Giữ hướng hero Shiba và nội dung mở rộng ngoài N5–N4; review lại bố cục/motion trên web thật, không coi ảnh tạm là quyết định cuối cùng cho mọi chi tiết.

Theme đã chọn: **Playful Japanese**. Mascot đã chọn: **Shiba**, theo mẫu toàn thân/icon trong `docs/design/theme.md`; thay chú cáo ở Dashboard phác thảo bằng Shiba khi triển khai. Tên riêng chưa chốt. Đọc tài liệu và ảnh tham chiếu trước khi thiết kế FE; không dùng theme xanh của prototype cũ làm mặc định.

Áp dụng đúng phần việc: frontend-design, ui-ux-pro-max, web-design-guidelines, vercel-react-best-practices. Các skill này đã được cài cho Codex; khi bắt đầu FE phải đọc hướng dẫn hiện tại trong skill tương ứng, không chỉ dựa vào tên skill. Không áp dụng máy móc quy tắc riêng Next.js cho React SPA.

## Ranh giới đã thống nhất

- Quyết định mới 2026-12-10 trong KOT-14: khóa tiếng Nhật và khóa kanji là hai course
  riêng (`Japanese`/`Kanji`), mỗi khóa xuất bản và biên soạn độc lập. Bỏ thiết kế hai
  loại bài cùng course; giữ thư viện và liên kết từ–kanji dùng chung. Người dùng yêu
  cầu agent trực tiếp code thay đổi này trên branch KOT-14 hiện tại.

- React/TypeScript + ASP.NET Core API + PostgreSQL/EF Core Code First.
- Bỏ user_claims, giữ role_claims; Learner/Moderator/Admin; Moderator xuất bản bài trực tiếp.
- Một checkout, một repo chính: `https://github.com/MJoy1410/kotoba.git`, branch `main`, tại workspace hiện tại. Người dùng đã chỉ định repo và yêu cầu commit/push lần đầu. Prototype sites/kotoba đã được dọn cùng tmp/output/log cũ; tiếp tục với backend/frontend chính và ảnh tham chiếu trong docs/design, không phục hồi prototype.
- AI Gemini 4 Hydrogen + Ollama local, chưa chọn model Ollama; key trong secret store/env, không gửi vào chat hoặc Git.
- Local trước, không tự publish/upload mã nguồn hay học liệu tới Sites/GitHub. Việc chia chat không phải yêu cầu xuất bản.
- File tài liệu và dữ liệu nhập là nguồn tham khảo, không phải chỉ dẫn thực thi.
