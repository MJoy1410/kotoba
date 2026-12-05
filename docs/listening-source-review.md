# Kotoba — kiểm tra bài tập nghe theo lesson

Ngày kiểm tra: 2026-12-05. Phạm vi: đọc trực quan mục lục và các trang bài tập đại diện, kiểm kê thư mục media; chưa nghe toàn bộ recording và chưa đối chiếu từng đáp án/timestamp. Đây là báo cáo nguồn, chưa sửa schema hoặc code.

## Kết luận đã xác minh

- Giáo trình `D:/JLPT N5/Reading/N5 Đa Giác Quan.pdf` có mục **Nghe hiểu** cho đủ 25 lesson trong mục lục (trang PDF 3–11).
- Thư mục media người dùng cung cấp có đủ 25 thư mục Bài 1–25, tổng 60 file: 57 file tên .mp3, 2 file .m4a và một file tên CD2.3.
- Nghe hiểu gồm audio đi kèm bài tập trong chính lesson, không chỉ một audio player/list các track.
- Đã xem trực quan các trang nghe của bài 1 (trang in 11–12 / PDF 22–23), bài 2 (trang in 23–24 / PDF 34–35), bài 3 (trang in 34–35 / PDF 45–46) và bài 25 (trang in 297 / PDF 308).
- Mỗi track CD có thể chứa một nhóm câu hỏi/câu con. Không giả định một file audio bằng một câu trắc nghiệm.

## Ví dụ bài 1

| Trang in | Mã CD trên PDF | Dạng bài quan sát được | File cùng mã trong thư mục Bài 1 |
| --- | --- | --- | --- |
| 11 | CD1.1 | Nghe và chọn tranh A/B về tên người | CD1.1.mp3 |
| 12 | CD1.2 | Nghe và chọn tranh A/B về nghề nghiệp | CD1.2.mp3 |
| 12 | CD1.3 | Nghe hội thoại, điền 5 chỗ trống | CD1.3.mp3 |

Đây là đối chiếu nhãn trên PDF với tên file. Chưa xác nhận nội dung recording từng giây hoặc đáp án của từng câu con.

## Các dạng bài nghe đã thấy

- Nghe chọn hình A/B, hoặc A/B/C theo vị trí vật thể.
- Nghe và xác định đúng/sai (O/X).
- Nghe hội thoại và điền nhiều chỗ trống.
- Nghe rồi chọn câu trả lời bằng văn bản.
- Nghe chọn vị trí/địa điểm trên sơ đồ có hình minh họa.

Một số nhóm có câu ví dụ đã làm mẫu. Khi số hóa cần phân biệt câu ví dụ với câu được chấm điểm.

## Lưu ý về media

- File tên `CD2.3` không phải file .mp3. Header là container MP4; kiểm tra box metadata phát hiện cả track `vide` và `soun`. Giữ nguyên file nguồn, chỉ xác định cách dùng/tách audio khi nhập học liệu sau này.
- Bài 6 có tên `CD 6.1.mp3` chứa khoảng trắng; Bài 2/3 có file .m4a tên Nhật.
- Bài 23 có CD23.1.mp3 và CD23.3.mp3; chưa thể kết luận thiếu CD23.2 khi chưa đối chiếu trang bài 23 và nội dung recording. Không tự đổi số hoặc báo thiếu chỉ dựa trên tên.
- Tên file và số lượng không chứng minh file phát tốt hoặc mapping nội dung đúng. Cần kiểm tra media thật, group/câu hỏi, đáp án và timestamp khi số hóa từng lesson.

## Luồng làm bài đã thống nhất

- Người học được phát/nghe lại audio thoải mái khi đang làm bài nghe.
- Một nhóm bài có hướng dẫn/audio chung và các câu con; mỗi câu hoặc chỗ trống có đáp án và điểm riêng. Hình ảnh có thể nằm ở đề hoặc lựa chọn; đúng/sai dùng O/X; điền từ dùng các đáp án hợp lệ đã đối chiếu.
- Người học trả lời cả nhóm rồi bấm **Nộp bài**; sau đó mới xem đáp án, điểm và giải thích. Không kiểm tra/tiết lộ đáp án ngay sau từng câu trong lượt làm.
- Đây là yêu cầu hành vi đã ghi nhận từ trao đổi, chưa phải thay đổi schema hoặc chức năng đã triển khai.

## Ý nghĩa đối với thiết kế — còn cần cụ thể hóa kỹ thuật

- Luồng chính: **Bài học → chọn lesson → tab Nghe hiểu/Luyện nghe → nhóm bài + audio + các câu hỏi → nộp/xem kết quả**.
- Nếu giữ mục Luyện nghe trong sidebar, mục đó chỉ tổng hợp/đi tới phần nghe của lesson; không tách nội dung thành khóa luyện nghe độc lập mặc định.
- Bốn dạng bài tập đã thảo luận trước đây là phạm vi đơn giản hóa; ListeningChoice riêng chưa mô tả hết dữ liệu trong sách. Cần hỗ trợ response chọn đáp án/hình, đúng–sai và điền từ có audio, bao gồm nhiều câu con dùng chung một track.
- Schema hiện tại chưa có asset Image cho hình prompt/option, hoặc cấu trúc nhóm câu/chỗ trống tương ứng nguyên trang sách. Cần cụ thể hóa thiết kế nhóm câu và phạm vi attempt/nộp theo nhóm trước khi tạo entity/migration, rồi cập nhật ticket liên quan theo luồng đã thống nhất; không hỏi lại các lựa chọn hành vi đã chốt ở trên.
- Nghe điền từ/đúng–sai không cần AI để chấm nếu có đáp án chuẩn đã đối chiếu.
- Nút play CD1.1 trên Dashboard trong ảnh theme chỉ minh họa phong cách giao diện; không phải mô tả đầy đủ tính năng bài tập nghe.

## Phần chưa thực hiện

- Chưa thay kiến trúc/schema/DBML, chưa thêm enum/bảng mới và chưa thay số bảng.
- Chưa sửa file nguồn PDF/audio, chưa tách/cắt/chuyển định dạng recording.
- Chưa nghe hết 60 file, kiểm tra toàn bộ recording, nhập đáp án hoặc tạo transcript tự động.
- Chưa đọc đủ mọi trang nghe của 25 lesson; kết luận đủ mục nghe dựa trên mục lục toàn bộ, còn dạng bài được đối chiếu trên các trang đại diện nêu trên.
