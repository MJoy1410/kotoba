# Kotoba — tiến độ và bàn giao giữa các chat

Đây là nguồn trạng thái chung cho 8 chat theo tuần. Chỉ cập nhật khi có công việc thực sự được thực hiện; tạo chat không đồng nghĩa bắt đầu hoặc hoàn thành ticket.

## Trạng thái hiện tại

- Đã có thiết kế module, schema DBML và backlog 8 tuần; chưa triển khai bản Fullstack chính.
- Workspace hiện tại: `D:/Software Learning/personal-project`.
- Repo GitHub chính đã được người dùng chỉ định: `https://github.com/MJoy1410/kotoba.git`; dùng workspace hiện tại làm checkout chính và branch `main`. Người dùng đã yêu cầu commit/push tài liệu và nội dung liên quan Kotoba. Không đẩy vào kho Site của prototype hoặc repo cũ khác.
- `sites/kotoba` là prototype HTML đã tạo sớm trong giai đoạn trao đổi, không phải frontend/backend chính và không được tính là đã hoàn thành ticket.
- Toàn bộ KOT-01 đến KOT-34 đang Todo. Đã kiểm tra cú pháp sơ đồ DBML; chưa chạy migration/PostgreSQL cho bản chính.
- Chưa có API key/Google OAuth credentials được cung cấp cho bản chính; không ghi secrets vào tài liệu.
- Gemini model đã chọn: `gemini-4-hydrogen`; Ollama local chưa chọn model/phần cứng.

## Quyết định phải giữ khi chuyển chat

- React + TypeScript; ASP.NET Core Web API; PostgreSQL + EF Core Code First, provider Npgsql.
- Identity tùy chỉnh: giữ users, roles, user_roles, role_claims, user_logins, user_tokens; bỏ user_claims. Có refresh_tokens riêng; lưu hash token.
- Roles Learner/Moderator/Admin; quyền gán qua role_claims. Moderator được xuất bản lesson/bài kanji/phiên bản quiz trực tiếp, không cần Admin duyệt. Không suy ra thêm quyền quản trị tài khoản hoặc sửa role.
- Đăng nhập mới học; lesson học tự do; kanji có lộ trình riêng và liên kết hai chiều với vocabulary.
- Bốn dạng bài: chọn nghĩa, chọn cách đọc, điền từ, nghe chọn đáp án. Đề xuất bản có version bất biến và lịch sử kết quả riêng mỗi user.
- Flashcard có lịch ôn cá nhân; được ôn chủ động theo lesson. Notes/progress/attempts/AI history có kiểm tra owner.
- Ba chức năng AI văn bản: sửa câu, hỏi đáp theo lesson, hội thoại theo chủ đề với feedback. Cả Gemini và Ollama qua backend; không tự bật dịch vụ trả phí.
- Admin/Moderator biên soạn; import CSV/Excel có preview và xác nhận; PDF là nguồn đối chiếu, không tự biến thành khóa học.
- Local và ưu tiên miễn phí; một người, 1–2 giờ/ngày; mốc 8 tuần cần gần 2 giờ/ngày theo backlog.
- 4 skill FE theo yêu cầu: frontend-design, ui-ux-pro-max, web-design-guidelines, vercel-react-best-practices.
- Theme đã chọn ngày 2026-12-05: **Playful Japanese**, theo ảnh ở `docs/design/theme.md`. Hướng coral/teal, nền sáng, chữ navy, minh họa thân thiện. Mascot đã chốt **03 · Shiba**, lông cam/kem, khăn teal, đuôi cuộn; mẫu ở `docs/design/kotoba-shiba-concept-2026-12-05.png`. Thay chú cáo trong Dashboard tham chiếu bằng Shiba khi triển khai. Tên riêng chưa chốt.
- Yêu cầu mới nhất của người dùng được ưu tiên; khi thay quyết định, cập nhật tài liệu liên quan để các chat sau không dùng thiết kế cũ.

## Bảng trạng thái

Yêu cầu landing page mới: giới thiệu Kotoba là nền tảng học tiếng Nhật có thể mở rộng trình độ; không đóng khung thông điệp landing trong “N5–N4”. Xem `docs/design/theme.md`. Đây là thay đổi thông điệp/giao diện, không tự thay phạm vi dữ liệu demo hoặc schema level.

Lưu ý nguồn ngày 2026-12-05: đã xác minh đủ 25 lesson có mục Nghe hiểu trong mục lục PDF và thư mục media có 25 nhóm lesson. Các trang nghe mẫu có chọn hình, đúng/sai, điền nhiều chỗ trống và nhiều câu con dùng chung một track. Luồng đã thống nhất: **nghe lại thoải mái khi đang làm, trả lời cả nhóm rồi nộp để xem đáp án/điểm/giải thích**, không kiểm tra ngay từng câu. Đọc `docs/listening-source-review.md` trước khi cụ thể hóa entity/migration bài tập hoặc UI nghe; schema còn cần bổ sung nhóm câu/hình ảnh và làm rõ attempt theo nhóm để mô tả đúng yêu cầu. Chưa thay đổi schema hoặc đánh dấu ticket nào Done.

| Tuần | Tickets | Trạng thái | Kết quả đã xác minh | Bàn giao tiếp theo |
| --- | --- | --- | --- | --- |
| 1 | KOT-01–05 | Todo | Chưa có | Xác nhận checkout chính, kiểm tra toolchain, bắt đầu KOT-01 |
| 2 | KOT-06–09 | Todo | Chưa có | Đọc bàn giao tuần 1 trước khi làm |
| 3 | KOT-10–13 | Todo | Chưa có | Đọc bàn giao tuần 2 trước khi làm |
| 4 | KOT-14–17 | Todo | Chưa có | Đọc bàn giao tuần 3 trước khi làm |
| 5 | KOT-18–21 | Todo | Chưa có | Đọc bàn giao tuần 4 trước khi làm |
| 6 | KOT-22–25 | Todo | Chưa có | Đọc bàn giao tuần 5 trước khi làm |
| 7 | KOT-26–30 | Todo | Chưa có | Đọc bàn giao tuần 6 và kiểm tra cấu hình provider |
| 8 | KOT-31–34 | Todo | Chưa có | Đọc bàn giao tuần 7 trước khi làm |

Trạng thái dùng: Todo, InProgress, Blocked, Done. Một tuần chỉ Done khi đạt gate trong backlog; các ticket hoàn thành một phần phải ghi rõ thay vì đánh dấu cả tuần Done.

## Quy tắc làm việc qua các chat

1. Tám chat tương ứng tám chặng công việc, không chạy đồng thời trên cùng checkout. Hoàn thành hoặc bàn giao rõ chặng đang làm rồi mới chuyển tiếp.
2. Các chat mới được khởi tạo để giữ phạm vi. Lượt khởi tạo chỉ xác nhận phạm vi và chờ, không triển khai code hay tự thay đổi trạng thái của chat khác.
3. Khi người dùng yêu cầu bắt đầu một tuần, đọc file này, session-guide.md, backlog.md và phần thiết kế liên quan; kiểm tra code/branch hiện tại trước khi sửa. Không giả định chat mới có toàn bộ lịch sử chat cũ.
4. Nếu prerequisite chưa xong, báo khoảng thiếu cụ thể. Không tự đánh dấu tuần trước đã hoàn thành hoặc làm lại từ đầu những phần đã có.
5. Theo dõi ticket thực tế trong phần nhật ký bên dưới. Sau mỗi buổi làm có thay đổi đáng kể, ghi Done/Remaining/Verification/Next; không cần chờ cuối tuần mới bàn giao.
6. Khi kết thúc một tuần, cập nhật bảng trạng thái và một bản bàn giao ngắn: ticket đã xong, file/migration quan trọng, check đã chạy, lỗi còn tồn tại, lệnh chạy và việc đầu tiên của tuần sau. Chỉ ghi SHA khi thật sự có commit đã xác minh.
7. Không đưa password, token, API key, connection string chứa secret hoặc log có dữ liệu nhạy cảm vào đây.
8. Nếu người dùng mở hai chat cùng lúc, xác định chat nào đang thực hiện thay đổi và tránh ghi đè; không tự tạo worktree hoặc khởi động tuần sau chỉ vì chat đã tồn tại.

## Nhật ký bàn giao

### Khởi tạo kế hoạch — 2026-12-04

- Đã thống nhất requirement, module, database và backlog; chưa triển khai solution chính.
- Bước đầu tiên: dùng chat Tuần 1 và yêu cầu bắt đầu KOT-01.
- Không có thay đổi entity/API/migration cần chạy ở thời điểm khởi tạo.

### Mẫu cập nhật cho mỗi buổi/tuần

```text
Ngày / Tuần:
Ticket và trạng thái:
Đã làm:
Đã kiểm tra (lệnh/kết quả, phân biệt live/fake):
File/migration/commit liên quan:
Chưa xong / điều kiện đang thiếu:
Việc đầu tiên của buổi/tuần tiếp theo:
```
