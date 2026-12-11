# Kotoba — backlog triển khai 8 tuần

Trạng thái ngày 2026-12-11: **KOT-01–17 Done; KOT-18–34 Todo; tuần 1–4 Done theo gate local**. KOT-17: 32 unit/226 HTTP/71 UI và Chrome hai tab/hai tài khoản đạt, migration personal learning đã áp dev; xem nhật ký mới nhất. Lesson 1 dev/course Published 47 từ/5 grammar/6 ví dụ grammar đã đối chiếu PDF; Moderator xuất bản và Learner đọc/ruby/kana/fallback/Draft protection đạt. KOT-13 gate dev + Chrome cách ly 1/1 passed, FE lint/syntax đạt; baseline KOT-12 32 unit/190 integration/37 UI cases không chạy lại toàn bộ ở KOT-13. Toàn bộ KOT-12/13 và follow-up UI đã merge vào main theo yêu cầu ngày 2026-12-10; xem progress.md và GitHub Actions theo HEAD. Xem [gate tuần 3](lesson-one-acceptance.md), [progress.md](progress.md); CI GitHub xem riêng.

Nguồn phạm vi: [architecture.md](architecture.md), [database-design.md](database-design.md), [kotoba.dbml](kotoba.dbml).

## 1. Công suất và cách dùng kế hoạch

- Một người, 1–2 giờ/ngày. 8 tuần có khoảng 56–112 giờ nếu làm mỗi ngày.
- Ước lượng ban đầu: **92 giờ thực hiện + 20 giờ dự phòng = 112 giờ**. Đây là ước lượng có hỗ trợ AI và phải cập nhật theo tốc độ thực tế, không phải cam kết hoàn tất trong mọi điều kiện.
- Mốc 8 tuần cần gần mức 2 giờ/ngày. Nếu thường chỉ có 1 giờ/ngày, cùng phạm vi này cần khoảng 13–16 tuần; không tự cắt các chức năng đã thống nhất để giữ lịch.
- Giờ ticket bao gồm code, kiểm tra phù hợp, giải thích lại luồng chính và cập nhật tài liệu liên quan; chưa biết trước mức độ khó khi thực hiện.
- Mỗi ticket là một kết quả quan sát được. Ticket lớn 3–4 giờ chia tiếp thành phiên 1–2 giờ; không cần xong nguyên ticket trong một buổi.
- Mỗi thời điểm tập trung một ticket chính; kết thúc một luồng FE → BE → DB rồi chuyển phần khác. Không làm toàn bộ backend mới quay lại frontend.
- Không gắn ngày bắt đầu/kết thúc cụ thể và không tạo automation/reminder. Số tuần là các chặng tham chiếu.
- 20 giờ dự phòng ưu tiên: phát sinh Identity/OAuth, phần cứng và chất lượng Ollama, nhập/đối chiếu nội dung, lỗi tích hợp và chỉnh UX. Nếu chưa dùng, dành để hoàn thiện demo và tài liệu.

## 2. Mốc theo tuần

| Tuần | Trọng tâm | Thực hiện | Dự phòng | Đầu ra có thể demo |
| --- | --- | ---: | ---: | --- |
| 1 | Solution, PostgreSQL và xác thực backend | 12h | 2h | Đăng ký, đăng nhập, refresh/logout và role claims chạy với DB thật |
| 2 | Google OAuth, FE đăng nhập, phân quyền và UI nền | 12h | 2h | Đăng nhập trên web; Learner/Moderator/Admin có phạm vi truy cập đúng |
| 3 | Course/lesson và nội dung học | 12h | 2h | Moderator soạn và xuất bản một lesson; learner học tự do trên web |
| 4 | Kanji, file nghe/PDF, tiến độ và ghi chú | 11h | 3h | Học kanji riêng, tra từ hai chiều, nghe/đọc file và lưu tiến độ |
| 5 | Bài tập và phiên bản đề | 13h | 1h | Làm đủ 4 dạng bài, chấm điểm và xem lại lịch sử đúng phiên bản |
| 6 | Flashcard, lịch ôn và dashboard | 11h | 3h | Mỗi user có lịch ôn riêng; dashboard phản ánh dữ liệu học thật |
| 7 | Gemini + Ollama và ba chức năng AI | 12h | 2h | Sửa câu, hỏi đáp lesson, hội thoại và nhận xét cuối buổi |
| 8 | Import, nội dung mẫu và đóng gói CV/demo | 9h | 5h | Import có preview, đủ 5 lesson mẫu, chạy lại từ checkout sạch và có README/demo |
| **Tổng** | | **92h** | **20h** | **112h** |

Kiểm tra và tài liệu được làm xuyên suốt. Tuần 8 là kiểm tra toàn luồng và hoàn thiện, không phải lần đầu tiên viết test, cấu hình Docker hoặc CI.

## 3. Ticket chi tiết

Các mã KOT-xx là mã nội bộ trong tài liệu, chưa phải GitHub Issue đã được tạo.

### Tuần 1 — foundation và xác thực backend

| ID | Việc cần làm | Giờ | Phụ thuộc | Tiêu chí hoàn thành |
| --- | --- | ---: | --- | --- |
| KOT-01 | **Done** — Dựng monorepo và solution .NET, React/TypeScript skeleton | 2 | — | Có Domain/Application/Infrastructure/API và frontend; build được; README hướng dẫn lệnh; .gitignore loại secrets, local media, build artifacts và database data |
| KOT-02 | **Done** — PostgreSQL local, EF Core/Npgsql, migration Identity đầu tiên | 2 | 01 | Compose chạy PostgreSQL; migration tạo lại được từ DB trống; có 6 bảng Identity tùy chỉnh và refresh_tokens, không có user_claims; chưa tạo hàng loạt bảng chưa dùng |
| KOT-03 | **Done** — Role, permission claims và Identity store/principal factory | 3 | 02 | Seed idempotent Learner/Moderator/Admin, role_claims và policy; đăng nhập không đọc user_claims; JWT có định danh, roles và permissions đúng; Moderator có content.publish |
| KOT-04 | **Done** — Register/login, JWT, refresh rotation và logout | 3 | 03 | User mới chỉ nhận Learner; key từ cấu hình; refresh token hash trong DB; cookie/session đúng; rotation/logout thu hồi token; không gửi password/token vào log |
| KOT-05 | **Done** — Kiểm chứng xác thực và lỗi nền | 2 | 04 | Integration checks với PostgreSQL thật cho login, token hết hạn/thu hồi, gửi refresh lặp; validation và lỗi thống nhất; kiểm tra user bị khóa và quyền JWT cũ sau khi đổi role |

**Gate tuần 1:** phải giải quyết được cấu hình Identity không có user_claims. Không hoãn lỗi này tới khi xây xong các module khác. Bảng mới được thêm dần bằng migration theo feature; schema thiết kế không có nghĩa tất cả entity phải code ngay ngày đầu.

### Tuần 2 — tài khoản trên web và quyền truy cập

| ID | Việc cần làm | Giờ | Phụ thuộc | Tiêu chí hoàn thành |
| --- | --- | ---: | --- | --- |
| KOT-06 | **Done** — Google OAuth và liên kết tài khoản | 3 | 05 | Một tài khoản thật đăng nhập Google local thành công với redirect URI đúng; lưu user_logins; không tự gộp tài khoản chỉ vì trùng email; test logic liên kết bằng test provider, không phụ thuộc Google live trong CI |
| KOT-07 | **Done** — FE register/login/logout, phiên và route guard | 3 | 04 | Đăng nhập email hoặc Google trên web; route học yêu cầu login; refresh không tạo vòng lặp; access token không lưu localStorage; lỗi form rõ ràng |
| KOT-08 | **Done** — Quản lý tài khoản và kiểm chứng quyền | 3 | 03, 07 | Admin xem danh sách, đổi role và khóa/mở tài khoản; Learner/Moderator không dùng được thao tác quản trị; không làm mất Admin hoạt động cuối cùng; dữ liệu cá nhân luôn scope theo user hiện tại |
| KOT-09 | **Done** — Design system, layout và kiểm tra nền FE | 3 | 01, 07 | Có quy ước màu/type/spacing/component, navigation cho learner và khu quản trị; layout responsive, focus/label/error/empty states; áp dụng 4 skill FE đã chọn; CI có build/check/test nền |

**Gate tuần 2:** web và API cùng kiểm soát quyền; ẩn nút trên FE không thay thế phân quyền backend. Thiết kế flow OAuth để access/refresh token không rơi vào URL, lịch sử trình duyệt hoặc log.

### Tuần 3 — một lesson hoàn chỉnh

| ID | Việc cần làm | Giờ | Phụ thuộc | Tiêu chí hoàn thành |
| --- | --- | ---: | --- | --- |
| KOT-10 | **Done** — Course/lesson: quản trị, Draft/Published và học tự do | 3 | 08, 09 | Admin quản lý course; Moderator tạo/sửa draft và xuất bản lesson trực tiếp; learner chỉ đọc nội dung hợp lệ; lesson không bị khóa theo thứ tự; có phân trang/tìm kiếm phù hợp. API learner + UI biên soạn metadata đã kiểm; UI học nội dung thuộc KOT-12 |
| KOT-11 | **Done** — Vocabulary, examples, grammar và dữ liệu annotation | 4 (baseline trước bổ sung scope) | 10 | Nhập/sửa từ, kana, nghĩa, loại từ, ví dụ/cách đọc/bản dịch, grammar; dùng entry nhiều lesson, bảo vệ shared Published; đoạn furigana/FK vocabulary có validation và rollback. Đã có UI biên soạn và lesson 1 Draft, chưa tính KOT-12/13 |
| KOT-12 | **Done** — FE danh sách và chi tiết lesson | 3 (baseline trước bổ sung scope) | 11 | API thật, map/list, reader vocabulary/grammar, tìm từ; toggle furigana và tra từ/chi tiết/ví dụ trong lesson; fallback annotation, quyền, mobile/bàn phím/focus/tải/rỗng/lỗi. 37 UI cases và Chrome HTTPS thật với 47 từ/5 grammar đạt; chưa tính gate KOT-13 |
| KOT-13 | **Done** — Lesson mẫu đầu tiên và vòng kiểm tra nội dung | 2 | 12 | Một lesson từ nguồn PDF đã đối chiếu dùng được trên web; có ví dụ và bản dịch đã kiểm tra; xuất bản rồi đăng nhập learner thấy đúng nội dung; không dùng phản hồi giả thay nội dung thực |

**Gate tuần 3:** demo được một lát cắt thực: Moderator đăng nhập → soạn draft → xuất bản → learner đăng nhập → học lesson. Tài liệu N4 chưa có thì course N4 vẫn Draft, không seed nội dung giả.

**Bổ sung đã chốt ngày 2026-12-09 — furigana và tra từ trong câu:**

- **KOT-11:** biên soạn cách đọc theo đoạn cho ví dụ từ/ngữ pháp và gắn sẵn đoạn từ với vocabulary entry. Thiết kế biểu diễn/validation trước entity/API/migration; sửa câu không để annotation lệch hoặc liên kết sai. Không tự ghép cách đọc từng kanji, không tokenizer văn bản bất kỳ hoặc tự import nguồn ngoài.
- **KOT-12:** bật/tắt furigana, bấm từ được gắn để mở thẻ cách viết/kana/nghĩa Việt/xem chi tiết ngay trong lesson; chỉ lộ nội dung được phép đọc. Hỗ trợ mobile, bàn phím, đóng thẻ và focus hợp lý. Ví dụ thiếu annotation vẫn đọc được câu gốc.
- **KOT-13 / gate:** lesson thật có ví dụ đã đối chiếu để kiểm bật/tắt không đổi câu gốc, tra đúng từ và không lộ Draft; gồm trường hợp không có annotation và từ kana.
- **Bàn giao tuần 4 / KOT-14–16:** nối thẻ tra với các kanji trong từ và trang chi tiết; chưa có kanji không gây lỗi. **Tuần 6 / KOT-23** mới nối thao tác thêm vào lịch ôn thật, không thêm nút giả ở tuần 3.
- Đây là phạm vi tăng thêm; giờ trong bảng là baseline cũ, cần ước lượng lại KOT-11–13/14–16 khi chia việc cho hai người. Không coi các tính năng này đã hoàn thành hoặc đảm bảo nằm trong 12 giờ tuần 3.

### Tuần 4 — kanji, media và dữ liệu học cá nhân

| ID | Việc cần làm | Giờ | Phụ thuộc | Tiêu chí hoàn thành |
| --- | --- | ---: | --- | --- |
| KOT-14 | **Done** — Kanji lessons và liên kết vocabulary | 3 | 11 | Quản lý chữ, On/Kun, nghĩa; khóa Kanji độc lập với khóa tiếng Nhật, xuất bản riêng và có bài/thứ tự riêng; tra từ → chữ và chữ → từ; liên kết được nhiều–nhiều, từ kana không bị ép có kanji. Có UI quản trị/học/tra ngược, từ ghép/ví dụ theo chữ; đã nhập bài 1 Draft 5 chữ/24 từ/5 ví dụ. Kiểm PostgreSQL HTTP và Chrome HTTPS thật, xem kanji-api.md |
| KOT-15 | **Done** — Upload/lưu/cấp quyền file | 3 | 08, 10 | File local ngoài webroot, DB giữ metadata/key; validate loại/kích thước; file draft/import đúng scope; learner chưa đăng nhập không tải file; audio hỗ trợ range; không nhận đường dẫn ổ đĩa từ client. Có UI upload/gắn file, HTTP/PostgreSQL/Chrome thật và Postman local đạt; xem media-api.md |
| KOT-16 | **Done** — FE kanji, audio player và PDF | 2 | 14, 15 | Kanji đọc được trên mobile; audio phát/tua/đổi tốc độ/lặp; PDF mở đúng khoảng trang vật lý; transcript chỉ hiện khi có nội dung đã nhập. Cookie theo file/phiên, mobile/Chrome HTTPS thật đạt; xem media-api.md |
| KOT-17 | **Done** — Progress và ghi chú | 3 | 12, 14 | Bắt đầu/tiếp tục/đánh dấu hoàn thành lesson và kanji lesson; thanh % khóa học + số bài hoàn thành/tổng bài, % từng phần có nội dung cho tiếng Nhật và kanji; note autosave báo lỗi khi thất bại; reload giữ dữ liệu; hai tài khoản không thấy note/progress của nhau; xử lý hai tab ghi đè |

**Gate tuần 4:** học được lesson và kanji độc lập, nghe được file thật, ghi chú/tiến độ nằm trong PostgreSQL thay vì chỉ localStorage.

### Tuần 5 — luyện tập và lịch sử bất biến

| ID | Việc cần làm | Giờ | Phụ thuộc | Tiêu chí hoàn thành |
| --- | --- | ---: | --- | --- |
| KOT-18 | Biên soạn quiz/version/questions | 4 | 10, 11, 15 | Admin/Moderator tạo draft đủ 4 dạng; validate option/alias/audio; Moderator publish được; một Published version/quiz; sửa đề đã xuất bản tạo version mới |
| KOT-19 | Attempts, answers và chấm điểm backend | 3 | 18 | Resume một InProgress attempt/version; câu/option phải đúng phiên bản; đáp án chuẩn không lộ trước nộp; chấm backend và submit nguyên tử; gửi lặp không nhân đôi kết quả |
| KOT-20 | FE làm bài cho 4 dạng | 3 | 19 | Chọn nghĩa, chọn cách đọc, điền một chỗ trống và nghe chọn đáp án; lưu đáp án/tiến độ lượt làm; có trạng thái nộp và xử lý lỗi, không mất câu trả lời khi lỗi mạng |
| KOT-21 | Kết quả và lịch sử | 3 | 20 | Hiện điểm, giải thích, câu sai; làm lại tạo attempt mới; điểm gần nhất/cao nhất tính đúng; publish v2 không đổi kết quả v1; learner không đọc attempt của người khác |

**Gate tuần 5:** một bài luyện đủ 4 dạng chạy từ FE đến DB. Phải có bằng chứng kiểm tra phiên bản đề, chấm đáp án và gửi nộp lặp; không chỉ kiểm tra API trả 200.

### Tuần 6 — ôn tập và dashboard

| ID | Việc cần làm | Giờ | Phụ thuộc | Tiêu chí hoàn thành |
| --- | --- | ---: | --- | --- |
| KOT-22 | Review cards/logs và scheduler simple-v1 | 4 | 11, 14, 17 | Card trỏ đúng một từ hoặc kanji; một user không có hai card cho cùng target; 4 rating tính DueAt đúng; log/card ghi cùng transaction; chống event lặp và hai tab cập nhật; test với clock cố định |
| KOT-23 | FE flashcard và ôn chủ động | 3 | 22, 21 | Ôn đến hạn hoặc chọn lesson; lật thẻ, đánh giá, tạm ngừng/resume card; thêm từ sai từ bài tập vào ôn; lịch cá nhân giữ đúng khi từ có ở nhiều lesson |
| KOT-24 | Dashboard dữ liệu học thật | 2 | 17, 21, 23 | Tiếp tục bài gần nhất, số bài hoàn thành, từ đến hạn và lịch sử gần đây lấy từ DB; kiểm tra timezone; trạng thái user mới và chưa có dữ liệu rõ ràng |
| KOT-25 | Mở rộng nội dung và chốt mẫu import | 2 | 13, 18 | Chuẩn bị thêm dữ liệu cho hai lesson, xác định cột CSV/Excel cho vocabulary/kanji/questions; có file mẫu nhỏ và fixture hợp lệ/lỗi tiếng Nhật để dùng ở KOT-31 |

**Gate tuần 6:** lịch ôn đúng theo thời gian giả lập và owner; dashboard không dùng số liệu mẫu cố định. simple-v1 là thuật toán quy tắc đã mô tả, không quảng bá thành FSRS/SM-2.

### Tuần 7 — AI có tích hợp thật

| ID | Việc cần làm | Giờ | Phụ thuộc | Tiêu chí hoàn thành |
| --- | --- | ---: | --- | --- |
| KOT-26 | AI abstraction, Gemini và Ollama adapters | 4 | 07, 11 | Provider/model lấy từ cấu hình; key trong User Secrets/env; gọi thật được Gemini và một model local Ollama; thống nhất output DTO, timeout/cancellation; record provider/model thực trong ai_requests |
| KOT-27 | Sửa câu viết | 2 | 26 | Nhập câu Nhật → câu sửa + giải thích Việt; đầu ra structured được validate; lịch sử lưu riêng theo user; xử lý trường hợp câu đúng và phản hồi không đúng schema |
| KOT-28 | Hỏi đáp theo lesson | 2 | 26, 12 | Backend thêm ngữ cảnh có giới hạn từ lesson được phép; trả lời và giải thích bổ sung rõ; không đọc draft trái quyền; không đưa toàn bộ PDF vào mọi request |
| KOT-29 | Hội thoại theo chủ đề và feedback | 2 | 26 | Chọn chủ đề/level, chat nhiều lượt, lịch sử theo session; nhận xét cuối buổi và giải thích một lượt; giới hạn lịch sử/context; user không truy cập session của người khác |
| KOT-30 | AI quota, retry và UX lỗi | 2 | 27, 28, 29 | ClientRequestId chống gửi trùng; một request active/session; lỗi/quota/không cấu hình/tắt Ollama có thông báo; không tự đổi sang dịch vụ trả phí; đổi provider có chủ đích; timeout không tạo assistant message trùng |

**Gate tuần 7:** cả ba chức năng có gọi AI thật khi môi trường sẵn sàng. Test tự động dùng fake/provider simulation có phản hồi kiểm soát, ghi rõ nguồn; không gọi API trả phí hoặc chạy tải lớn trong CI. Live smoke check là bước riêng, không được ghi nhận thành công khi chỉ chạy fake.

Hạn mức Gemini và khả năng chạy Ollama là điều kiện môi trường. Nếu model local không đạt chất lượng hoặc thiếu phần cứng, ghi rõ trạng thái và dùng giờ dự phòng để chọn/đánh giá; adapter chưa chạy thật không được coi là đã tích hợp xong.

### Tuần 8 — import, hoàn thiện và bàn giao demo

| ID | Việc cần làm | Giờ | Phụ thuộc | Tiêu chí hoàn thành |
| --- | --- | ---: | --- | --- |
| KOT-31 | Import CSV/Excel có preview và confirm | 4 | 25, 15, 18 | Cùng pipeline xử lý CSV/XLSX; preview theo dòng/cột, UTF-8 Nhật/Việt đúng; target hợp lệ; chỉ CreateOnly vào draft; confirm revalidate, toàn bộ thành công hoặc rollback; confirm lặp không nhập đôi |
| KOT-32 | Hoàn tất 5 lesson N5 và kiểm tra học liệu | 2 | 25, 31 | Có đủ 5 lesson thực dùng được, từ/ví dụ/grammar/audio/bài tập đã kiểm tra; bài kanji riêng có liên kết; nguồn chưa có dữ liệu thì không hiển thị như đã hoàn thành |
| KOT-33 | Chạy lại từ checkout sạch và regression | 2 | 30, 31, 32 | README + Compose + migrations dựng được môi trường sạch; CI build/test chạy; smoke FE các luồng login/học/làm bài/ôn/AI; kiểm tra mobile, trạng thái lỗi và không lộ file/secrets |
| KOT-34 | README, ảnh/demo và mô tả CV | 1 | 33 | README có stack, kiến trúc/ERD, lệnh chạy, cấu hình không chứa secrets, tài khoản demo tạo local, kết quả kiểm tra và hạn chế thật; có kịch bản demo ngắn, ảnh giao diện và mô tả vai trò cá nhân |

**Gate tuần 8:** project chạy được theo hướng dẫn trên DB trống; dùng được 5 lesson mẫu; người học có dữ liệu riêng; đủ 3 chức năng AI được xác minh theo môi trường; có bằng chứng kiểm tra và demo. Chưa đạt gate nào phải ghi rõ, không đánh dấu toàn bộ project Done.

## 4. Definition of Done cho một ticket

1. Tiêu chí hoàn thành được kiểm chứng bằng hành vi cụ thể; chức năng có UI cần thử từ giao diện.
2. BE/FE/data contract khớp nhau, validation và lỗi rõ ràng; mọi dữ liệu cá nhân có kiểm tra owner ở backend.
3. Có kiểm thử phù hợp mức ảnh hưởng: auth, phân quyền, grading, scheduler, concurrency và transactions cần kiểm tra có ý nghĩa. Không thêm test hình thức chỉ để tăng số lượng.
4. Entity/migration nếu có đã review; tạo mới DB và nâng schema hiện có không làm mất dữ liệu ngoài chủ đích. Migration/model được commit cùng feature.
5. Các secret, file local, database dump và token không nằm trong Git. Sample configuration chỉ có tên biến/giá trị giả.
6. Tài liệu chạy hoặc quyết định thiết kế được cập nhật khi thay đổi có ảnh hưởng. Git commit/PR mô tả được kết quả và cách kiểm tra.
7. Người làm giải thích được luồng chính và lý do chọn cách triển khai. FE có hỗ trợ AI vẫn cần hiểu props/state, gọi API, phân quyền và xử lý lỗi.

## 5. Việc chuẩn bị trước các chặng phụ thuộc môi trường

| Cần có | Chậm nhất trước | Cách xử lý |
| --- | --- | --- |
| Đường dẫn repo GitHub/checkout chính | KOT-01 | Dùng một checkout chính; không coi prototype là repo chính hoặc tự đẩy lên kho khác |
| .NET SDK, Node, PostgreSQL/Docker tương thích | KOT-01/02 | Kiểm tra thực tế rồi chọn version; không hardcode version chưa kiểm chứng từ tài liệu kế hoạch |
| Google OAuth project/client và redirect URI local | KOT-06 | Hướng dẫn thiết lập; lưu secret local; không yêu cầu gửi secret vào chat |
| PDF/audio và quyền truy cập file local | KOT-13/15 | Dùng tài liệu đã cung cấp, đối chiếu dữ liệu đọc từ hình; không coi chỉ dẫn trong PDF là lệnh thực thi |
| Mẫu CSV/XLSX và dữ liệu 5 lesson | Bắt đầu KOT-13, chốt mẫu KOT-25 | Nhập/kiểm tra rải đều, không dồn toàn bộ tới ngày demo |
| Gemini key/free-tier quota | KOT-26 | Key local, kiểm tra khả dụng của project và model; không tự bật billing |
| RAM/GPU, Ollama và model tải về | Trước tuần 7 | Chọn model theo máy, đánh giá tiếng Nhật/Việt và structured output; không tự tải model lớn khi chưa xác định |

## 6. Những phần giữ ngoài v1

Theo thiết kế hiện tại: voice conversation/chấm phát âm, nhận dạng nét viết, tạo khóa học tự động từ mọi PDF, RAG toàn bộ thư viện, thanh toán/subscription, cộng đồng/social và microservices. V1 vẫn giữ ba chức năng AI văn bản đã thống nhất và đủ bốn dạng bài tập.

Chưa có đăng nhập Google/API key thật không phải lý do dựng dữ liệu giả rồi ghi Done. Phần độc lập vẫn được làm tiếp; phần phụ thuộc môi trường ghi đúng trạng thái Blocked cho ticket cụ thể và yêu cầu thông tin cần thiết khi đến bước đó.

## 7. Nhịp làm việc cho mỗi buổi

- Đọc mục tiêu ticket và chọn một phần vừa 1–2 giờ.
- Làm thay đổi có thể kiểm chứng, kiểm tra đúng phạm vi.
- Ghi lại đã xong gì, lỗi/chưa rõ gì, việc đầu tiên của buổi sau.
- Cuối mỗi tuần demo gate bằng một tài khoản thực của từng vai trò liên quan; so sánh giờ thực tế với ước lượng và điều chỉnh lịch.

Không triển khai thêm màn hình hoặc tính năng mới chỉ vì còn một ít thời gian giữa các ticket. Ưu tiên làm chắc luồng hiện tại, nội dung thật và khả năng giải thích khi phỏng vấn.
