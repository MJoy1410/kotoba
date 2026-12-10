# Kotoba — Yêu cầu sản phẩm v1

Cập nhật: **2026-12-09**. Trạng thái: baseline yêu cầu để cộng tác phát triển; không phải danh sách chức năng đã hoàn thành.

Tài liệu tổng hợp các quyết định đã thống nhất. Các mục ghi “cần chốt” chưa được coi là quyết định triển khai. Khi thay đổi phạm vi, cập nhật tài liệu này cùng tài liệu thiết kế liên quan. Tiến độ và bằng chứng kiểm chứng được theo dõi riêng tại [docs/progress.md](docs/progress.md).

## 1. Mục tiêu và phạm vi

- Xây dựng web học tiếng Nhật phục vụ tự học và nhiều người đăng ký sử dụng.
- Là project Fullstack cho CV Fresher .NET, có frontend, backend, database, xác thực, phân quyền, kiểm thử và tài liệu demo.
- Phát triển local trước, ưu tiên miễn phí; chưa yêu cầu triển khai production trong v1.
- Học liệu ban đầu sử dụng PDF và audio đã cung cấp. Có tài liệu N5/N4; không đồng nghĩa toàn bộ đã nhập vào ứng dụng.
- Thương hiệu và kiến trúc cho phép mở rộng trình độ; landing page không giới hạn sản phẩm trong thông điệp “N5–N4”.
- Mục tiêu dữ liệu demo: **5 lesson N5 hoàn chỉnh**, có từ vựng, ví dụ, ngữ pháp, audio, bài tập và bài kanji liên kết.
- Kế hoạch gốc gồm 8 chặng/tuần, 34 ticket, ước lượng 92 giờ thực hiện + 20 giờ dự phòng, ban đầu dựa trên một người làm 1–2 giờ/ngày.
- **Bối cảnh mới: hai người cùng cộng tác.** Chưa phân công nhiệm vụ hoặc chốt lại tổng năng lực/thời hạn; kế hoạch 8 tuần vẫn là mốc tham chiếu, không tự rút ngắn vì thêm thành viên.

## 2. Công nghệ và kiến trúc

| Thành phần | Yêu cầu |
| --- | --- |
| Frontend | React + TypeScript, Vite |
| Backend | ASP.NET Core Web API, HTTP layer dùng Controllers |
| Database | PostgreSQL, EF Core Code First, Npgsql |
| Identity | ASP.NET Core Identity tùy chỉnh |
| Phiên đăng nhập | JWT access token và refresh token |
| Đăng nhập ngoài | Google OAuth |
| AI | Backend gọi Gemini API hoặc Ollama local qua adapter riêng |
| File học liệu | Local ngoài webroot; database lưu metadata/storage key |
| Repository | Một repo chứa frontend, backend, tests, tài liệu và cấu hình chạy |
| Bàn giao | README, migrations, cấu hình mẫu, CI và kịch bản demo |

Backend gồm Domain, Application, Infrastructure và Api. Controllers xử lý HTTP, gọi use case ở Application; không đưa HttpContext/IActionResult vào Application. Một backend và một PostgreSQL database là đủ cho v1.

Frontend không truy cập trực tiếp database, filesystem hoặc giữ API key AI. Không bắt buộc microservices, Redis, message broker, vector database, MediatR hay generic repository.

Phiên bản SDK/runtime và lệnh chạy thực tế theo [README.md](README.md), `global.json` và lockfile, không cố định lại trong requirement.

## 3. Vai trò và quyền

| Thao tác | Khách | Learner | Moderator | Admin |
| --- | --- | --- | --- | --- |
| Xem landing, đăng ký/đăng nhập | Có | Có | Có | Có |
| Học nội dung Published, làm bài, ôn và AI | Không | Có | Có | Có |
| Ghi chú, tiến độ, lịch sử, hội thoại | Không | Của mình | Của mình | Của mình |
| Xem/biên soạn Draft, upload, import | Không | Không | Có | Có |
| Xuất bản lesson, bài kanji, phiên bản quiz | Không | Không | **Trực tiếp** | Có |
| Xuất bản course | Không | Không | Không | Có |
| Sửa từ/kanji dùng chung đã liên kết nội dung Published | Không | Không | Không | Có |
| Gỡ xuất bản, archive nội dung | Không | Không | Không | Có |
| Quản lý tài khoản, khóa/mở, cấp/thu hồi role | Không | Không | Không | Có |
| Cấu hình AI/hệ thống | Không | Không | Không | Qua cấu hình backend v1 |

- Đăng ký mới luôn nhận Learner; client không được tự chọn role.
- Có Learner, Moderator, Admin; role không mặc định kế thừa nhau.
- **Bỏ `user_claims`, giữ `role_claims`.** Quyền đi qua users → user_roles → roles → role_claims; không có ghi đè quyền trực tiếp cho từng user.
- Giữ user_logins và user_tokens của Identity; có refresh_tokens riêng, lưu hash.
- Moderator xuất bản bài trực tiếp, **không cần Admin duyệt**; vẫn phải qua validation và điều kiện course.
- Moderator chỉ sửa entry từ/kanji chưa liên kết bất kỳ bài Published nào. Quyền sửa Draft không được dùng để thay nội dung dùng chung đang live.
- Quyền biên soạn không cấp quyền xem dữ liệu học cá nhân của người khác.
- Bảo vệ Admin hoạt động cuối cùng khỏi bị khóa hoặc mất quyền quản trị.

## 4. Yêu cầu chức năng

### FR-AUTH — Tài khoản và xác thực

- Đăng ký với tên hiển thị, email và mật khẩu; đăng nhập email/mật khẩu hoặc Google.
- Liên kết Google với tài khoản hiện có sau khi xác thực chủ tài khoản; không tự gộp vì email trùng.
- Đăng xuất, làm mới phiên, xem thông tin tài khoản; chặn route học khi chưa đăng nhập.
- Access token giữ trong memory; refresh token trong HttpOnly/Secure cookie, database chỉ lưu hash và metadata.
- Rotation refresh token, phát hiện replay và thu hồi token family; phối hợp refresh giữa các tab.
- Khóa tài khoản/thay quyền phải làm mất hiệu lực phiên và JWT cũ theo cơ chế backend.
- Có loading, validation, lỗi kết nối và thông báo hết phiên; không retry refresh không kiểm soát.

### FR-COURSE — Course, lesson và lộ trình

- Tổ chức course → lesson; course/lesson có Draft, Published và trạng thái archive.
- Learner chỉ thấy nội dung Published hợp lệ trong course Published, chưa archive.
- **Học tự do:** chọn bất kỳ lesson khả dụng, không khóa theo tiến độ bài trước; v1 không cần enrollment riêng cho từng course.
- Danh sách/lộ trình bài học, chi tiết lesson, tiếp tục bài gần nhất và trạng thái tiến độ.
- Lesson liên kết từ vựng, ngữ pháp, PDF, audio, nhóm bài tập, ghi chú và hỏi đáp AI theo bài.
- Lộ trình có view bản đồ **3D/isometric**, đường uốn lượn và các trạm lesson nổi; phân biệt hoàn thành/đang học/chưa học.
- Shiba đồng hành tại bài đang học; bản đồ cuộn để xem các bài tiếp theo, có lựa chọn xem danh sách.
- Bản đồ có phản hồi tương tác nhẹ, nhãn/nút dễ đọc và vẫn chọn bài tự do. Ảnh đã duyệt là concept định hướng; responsive/motion chi tiết cần chốt khi triển khai.

### FR-VOCAB — Từ vựng

- Mỗi entry có cách viết Nhật, kana, nghĩa Việt, loại từ; câu ví dụ có tiếng Nhật, cách đọc và bản dịch.
- Xem từ theo lesson, tìm từ trong lesson, xem chi tiết/ví dụ, thêm vào ôn tập.
- Một từ dùng chung được cho nhiều lesson; không nhân bản entry chỉ vì xuất hiện ở nhiều bài.
- Liên kết tới kanji trong từ; từ kana không bị bắt buộc có kanji.

### FR-GRAMMAR — Ngữ pháp

- Học theo lesson; có mẫu cấu trúc, ý nghĩa, cách dùng và ví dụ/bản dịch.
- Admin/Moderator biên soạn bằng form theo quyền.
- Hỏi AI để giải thích thêm dựa trên ngữ cảnh lesson.

### FR-READING-UI — Furigana và tra từ trong câu (đã chốt)

- **Tuần 3 / KOT-11:** ví dụ từ vựng/ngữ pháp hỗ trợ dữ liệu cách đọc theo từng đoạn chữ để hiển thị furigana đúng vị trí; không suy ra cách đọc bằng cách ghép từng kanji. Nội dung được biên soạn và kiểm tra trước khi xuất bản.
- **Tuần 3 / KOT-12:** người học bật/tắt furigana trong ví dụ; tắt vẫn giữ nguyên câu gốc và các thao tác tra từ. Ví dụ không có annotation hợp lệ vẫn hiển thị câu gốc, không tự tạo cách đọc thiếu tin cậy.
- **Tuần 3 / KOT-11–12:** người biên soạn gắn sẵn đoạn từ trong câu với vocabulary entry; learner bấm đoạn được gắn để mở thẻ tra nhanh có cách viết, kana, nghĩa Việt và liên kết xem chi tiết. Không điều hướng khỏi lesson khi chỉ tra nhanh.
- **Tuần 4 / KOT-14–16:** nối thẻ tra với kanji có trong từ và trang chi tiết kanji, theo quan hệ đã lưu; từ kana hoặc từ chưa có liên kết kanji vẫn dùng thẻ bình thường.
- Chỉ trả entry/nội dung learner được phép đọc; kiểm tra annotation, liên kết và đồng bộ khi sửa câu để không trỏ sai vị trí hoặc sai từ. Hình thức lưu cụ thể cần thiết kế ở KOT-11 trước entity/API/migration.
- Furigana và thẻ tra dùng được trên mobile/bàn phím; có nhãn trạng thái, đóng thẻ bằng Escape và trả focus hợp lý; không phụ thuộc hover.
- **Chưa mở rộng phạm vi:** không tokenizer cho văn bản bất kỳ, không tự ẩn theo mức biết kanji, không tự nhập dữ liệu OpenJLPT. Nút thêm vào ôn chỉ nối chức năng thật ở **tuần 6 / KOT-23**, không làm nút giả hoặc kéo scheduler vào tuần 3.

### FR-KANJI — Kanji

- Khóa kanji độc lập với khóa tiếng Nhật (quyết định 2026-12-10): mỗi khóa có tên, slug, thứ tự và trạng thái xuất bản riêng. Khóa tiếng Nhật chứa lesson từ vựng/ngữ pháp; khóa kanji chứa bài kanji. Liên kết từ–kanji vẫn dùng chung qua thư viện, không phụ thuộc cùng course.
- Mỗi chữ có cách đọc On/Kun, nghĩa và thông tin học liên quan.
- Liên kết hai chiều: từ → chữ kanji và chữ → các từ chứa chữ đó.
- Theo dõi tiến độ bài kanji, thêm chữ vào flashcard.

### FR-MEDIA — PDF, audio và nghe hiểu

- PDF là nguồn tham khảo/đối chiếu, liên kết tới course/lesson và khoảng trang vật lý phù hợp; không tự biến toàn bộ PDF thành khóa học.
- **Nghe hiểu nằm trong từng lesson**, có track và bài tập tương ứng theo tài liệu; không bắt buộc một module nghe tách rời.
- Audio player phát/dừng, tua, đổi tốc độ, lặp; backend hỗ trợ range request.
- Transcript là tùy chọn, chỉ hiện khi đã được nhập và kiểm tra.
- Một nhóm câu có thể dùng chung audio/hình; hỗ trợ nhiều câu con, chọn chữ/hình, đúng/sai và điền một hoặc nhiều chỗ trống theo tài liệu.
- Luồng nghe: **nghe lại thoải mái → trả lời cả nhóm → nộp → xem đáp án, điểm và giải thích**. Không kiểm ngay từng câu trong nhóm.
- Lưu file ngoài webroot, đọc qua cơ chế xác thực/phân quyền; learner chỉ truy cập file gắn nội dung Published hợp lệ.
- Backend sinh storage key, kiểm loại/kích thước file; không nhận đường dẫn ổ đĩa tùy ý từ client.
- Cấu trúc entity/API cho nhóm câu, hình ảnh và nhiều chỗ trống **cần hoàn thiện trước migration bài tập**. Xem [báo cáo học liệu nghe](docs/listening-source-review.md).

### FR-PRACTICE — Bài tập, chấm điểm và lịch sử

- Bốn dạng chính: **chọn nghĩa, chọn cách đọc, điền từ, nghe chọn đáp án**. Phần nghe phải biểu diễn thêm đúng/sai, chọn hình và nhiều chỗ trống thực tế trong nguồn.
- Admin/Moderator soạn draft, kiểm nội dung rồi xuất bản quiz version; sửa đề Published tạo version mới.
- Lượt làm gắn một quiz version cụ thể, có thể lưu câu trả lời và tiếp tục lượt đang làm.
- Không trả cờ đúng, đáp án điền từ hoặc giải thích trước khi nộp.
- Backend kiểm câu/option thuộc đúng version và chấm điểm; submit nguyên tử, gửi lặp không tạo thêm kết quả.
- Lỗi mạng/nộp lỗi không làm mất câu trả lời đã lưu; UI có trạng thái gửi và thử lại phù hợp.
- Làm lại tạo attempt mới; kết quả có điểm, câu sai, đáp án, giải thích và lịch sử.
- Có điểm gần nhất/cao nhất; so sánh bằng phần trăm, hiển thị version/số câu khi cần.
- Xuất bản v2 không đổi kết quả v1; user không đọc attempt người khác.
- Người học có thể thêm từ gắn với câu sai vào ôn tập; không bắt buộc tự tạo thẻ cho mọi câu sai.

### FR-REVIEW — Flashcard và lịch ôn

- Flashcard cho từ vựng và kanji; lật thẻ và đánh giá mức độ nhớ bằng bốn mức.
- Ôn đến hạn hoặc ôn chủ động theo lesson/bài kanji; tạm ngừng và tiếp tục thẻ.
- Mỗi user tối đa một thẻ cho cùng một từ hoặc chữ; một thẻ trỏ đúng một loại đối tượng.
- Tạo thẻ khi chủ động thêm/đánh dấu đã học; mở trang không tự tạo hàng loạt thẻ.
- Lịch và nhật ký ôn lưu database; tính thời điểm UTC, hiển thị ngày theo timezone user.
- Ghi log/cập nhật thẻ cùng transaction; chống gửi lặp và ghi đè từ hai tab.
- V1 dùng thuật toán khoảng cách quy tắc `simple-v1`, không tuyên bố là FSRS/SM-2.

### FR-LEARNING — Tiến độ, ghi chú và dashboard

- Bắt đầu, tiếp tục, đánh dấu hoàn thành lesson và bài kanji; reload/đăng nhập lại giữ dữ liệu.
- Ghi chú cá nhân theo lesson, autosave có thông báo khi lưu lỗi; xử lý cập nhật đồng thời.
- Dashboard từ dữ liệu thật: bài gần nhất, số bài hoàn thành, thẻ đến hạn và hoạt động gần đây.
- Có trạng thái user mới/chưa có dữ liệu; thống kê ngày theo timezone phù hợp.

### FR-AI — AI Tutor

| Chức năng | Kết quả yêu cầu |
| --- | --- |
| Sửa câu viết | Câu gốc, câu sửa, giải thích tiếng Việt; xử lý cả câu đã đúng |
| Hỏi đáp lesson | Dùng ngữ cảnh bài được phép truy cập, phân biệt nội dung bài và giải thích bổ sung |
| Hội thoại văn bản | Chủ đề/trình độ, nhiều lượt, giải thích/sửa một lượt và feedback cuối buổi |

- Có session/lịch sử riêng theo user cho cả ba chức năng.
- Backend dùng abstraction chung với adapter Gemini API và Ollama local; provider/model qua cấu hình.
- Lựa chọn Gemini được ghi nhận là `gemini-4-hydrogen`; **khả dụng, model ID và free tier phải xác minh khi tích hợp**, không coi cấu hình ghi trong tài liệu là bằng chứng dịch vụ đang sẵn sàng.
- Model Ollama chưa chốt; đánh giá phần cứng, tiếng Nhật/Việt và structured output trước khi chọn.
- Gemini key chỉ ở User Secrets/environment; không đưa vào frontend, Git hoặc database nghiệp vụ.
- Giới hạn lượt/ngữ cảnh/đầu ra, timeout/cancellation, retry có giới hạn, kiểm output có cấu trúc.
- Chống request trùng, một request active/session; lỗi không tạo assistant message giả hoặc trùng.
- Không tự chuyển provider âm thầm hoặc bật dịch vụ trả phí. Nếu chuyển local → cloud làm gửi nội dung lên cloud phải thông báo/xác nhận phù hợp.
- Provider chưa cấu hình/không kết nối/quota hết có thông báo rõ; chức năng học khác vẫn dùng được.
- LessonQA dùng ngữ cảnh có giới hạn từ database, không RAG toàn thư viện PDF trong v1; không đọc Draft trái quyền.
- Nội dung tài liệu và tin nhắn là dữ liệu học, không phải chỉ dẫn thay đổi quyền của ứng dụng.

### FR-CONTENT — Quản trị nội dung và import

- Quản lý course, lesson, từ/ví dụ, ngữ pháp/ví dụ, kanji, media, quiz theo ma trận quyền.
- Luồng: **tạo Draft → biên soạn/đối chiếu → validate → Published**.
- Từ/kanji là thư viện dùng chung; chỉ hiển thị cho learner khi có liên kết tới nội dung Published hợp lệ.
- Archive/gỡ xuất bản phải kiểm tác động tới nội dung đang sử dụng và lịch sử; không xóa dây chuyền kết quả học.
- Nội dung học lesson có thể cập nhật trực tiếp theo quyền trong v1; chưa version toàn bộ giáo trình. Quiz version Published vẫn bất biến.
- Import CSV/XLSX có preview; phạm vi v1 dự kiến vocabulary → lesson, kanji → bài kanji, questions → draft quiz version; grammar qua form.
- Import: upload → parse/validate → preview lỗi dòng/cột → confirm → revalidate → commit toàn bộ hoặc rollback.
- Hỗ trợ tiếng Nhật/Việt, kiểm target/course/quyền; v1 CreateOnly, không ghi đè hàng loạt dữ liệu có sẵn.
- Confirm lặp không nhập đôi; template/cột chi tiết cần chốt trước triển khai.

## 5. Giao diện và motion

- Theme **Playful Japanese**: coral–teal, nền kem/sáng, chữ navy, vàng nhẹ, bo mềm, đủ khoảng trống để học lâu.
- Mascot **Shiba** cam/kem, má tròn, tai ngắn, đuôi cuộn, khăn teal; không đổi thành cáo/mèo. Tên riêng chưa chốt.
- Responsive desktop/mobile, chữ Nhật/Việt rõ; admin cùng hệ màu nhưng giảm trang trí.
- Loading/empty/error/success đầy đủ; focus rõ, bàn phím dùng được, tương phản phù hợp và tôn trọng `prefers-reduced-motion`.
- Landing cuộn dài: hero Shiba → lesson → nghe hiểu → kanji → ôn tập → AI → đăng ký/footer. Bố cục/nền xen kẽ, cuộn tự nhiên; không scroll-jacking. Mẫu hiện tại tạm chọn.
- Login/register dùng **Góc bàn học**: Shiba, sách/trà, cửa sổ, lời chào Nhật theo giờ thiết bị; gió có bật/tắt và motion nhẹ.
- Hướng tương tác đã thống nhất: Shiba chào/cổ vũ, trạm lesson nổi khi tương tác, lật flashcard mượt, hiệu ứng nhỏ khi đúng/hoàn thành. Chi tiết triển khai theo từng màn hình, không để hiệu ứng che nội dung hoặc cản nhập liệu.
- Áp dụng bốn hướng dẫn FE đã chọn theo phạm vi: frontend-design, ui-ux-pro-max, web-design-guidelines, vercel-react-best-practices.

### Các màn hình chính

| Khu vực | Màn hình |
| --- | --- |
| Công khai | Landing, đăng nhập, đăng ký |
| Người học | Dashboard, bản đồ/danh sách lesson, chi tiết lesson, kanji, làm bài/kết quả/lịch sử, flashcard, AI, tài khoản |
| Quản trị | Tài khoản, course/lesson, từ vựng/ngữ pháp, kanji, media, quiz, import |

Nghe hiểu là nội dung trong lesson; bảng màn hình không bắt buộc thêm trang nghe độc lập.

## 6. Yêu cầu phi chức năng

- **Bảo mật:** backend xác thực/phân quyền và kiểm owner, không tin UserId/role từ client; dữ liệu riêng không lộ giữa tài khoản.
- **Secrets:** không commit key, password, token, connection string thật hoặc log nhạy cảm.
- **Toàn vẹn dữ liệu:** FK/unique/validation, transaction cho nghiệp vụ nguyên tử, concurrency và idempotency tại các thao tác có rủi ro gửi lặp.
- **Database:** EF Code First/migrations; không lưu file nhị phân học liệu trực tiếp trong bảng; không cố định số bảng vì schema nghe còn cần bổ sung.
- **Khả dụng:** lỗi AI không làm ngừng học; lỗi mạng có thông báo và giữ dữ liệu đã lưu; có trạng thái tải/rỗng/lỗi.
- **Hiệu năng:** phân trang danh sách quản trị, giới hạn upload/import/context AI; tránh tải toàn bộ PDF/audio/dữ liệu khi không cần. Chưa chốt SLA hoặc số người dùng đồng thời.
- **Kiểm thử:** ưu tiên auth/quyền/owner, grading, version lịch sử, lịch ôn, transaction/concurrency và các luồng FE chính; phân biệt test mô phỏng với provider thật.
- **Tái lập:** checkout sạch dựng được môi trường, migrate DB trống và chạy theo README; CI build/test; kiểm mobile và khả năng truy cập.

## 7. Kế hoạch và tiêu chí nghiệm thu

| Chặng | Trọng tâm |
| --- | --- |
| 1 | Foundation, PostgreSQL, Identity, JWT/refresh |
| 2 | Google, UI auth, quản trị tài khoản, design system/layout |
| 3 | Course, lesson, từ vựng/ngữ pháp, lesson thực đầu tiên |
| 4 | Kanji, PDF/audio, tiến độ/ghi chú |
| 5 | Bài tập, phiên bản đề, chấm điểm/lịch sử |
| 6 | Flashcard/lịch ôn, dashboard, chuẩn bị import |
| 7 | Ba chức năng AI, quota/lỗi |
| 8 | Import, 5 lesson demo, regression, README và demo CV |

Chi tiết 34 ticket và gate tại [backlog](docs/backlog.md). Bối cảnh hai người cần phân công lại trước khi triển khai song song; không suy ra ticket đã xong từ việc tạo chat/branch.

V1 được nghiệm thu khi:

1. Dựng/chạy được từ checkout sạch và DB trống theo README, không phụ thuộc secrets đã commit.
2. Đăng ký/đăng nhập email và Google; phiên, phân quyền và quản trị tài khoản hoạt động đúng.
3. Moderator soạn/xuất bản trực tiếp; Learner chỉ thấy nội dung hợp lệ.
4. Có 5 lesson thật dùng được, đủ từ/ví dụ/ngữ pháp/audio/bài tập và bài kanji liên kết; nguồn đã đối chiếu.
5. Làm/nộp/xem kết quả bài tập; đề mới không đổi kết quả cũ; nghe theo nhóm đúng luồng đã chốt.
6. Tiến độ, ghi chú, lịch ôn và lịch sử lưu DB, tách biệt giữa tài khoản.
7. Cả ba chức năng AI được kiểm chứng với provider thật theo môi trường; trạng thái chưa chạy thật phải ghi rõ, không dùng fake để tuyên bố hoàn thành.
8. FE responsive, dùng được bằng bàn phím, motion có giảm chuyển động; không còn lỗi trọng yếu trong các luồng chính.
9. Có kiểm thử phù hợp, CI, ERD/kiến trúc, README, ảnh/kịch bản demo và mô tả vai trò từng thành viên đúng đóng góp.

## 8. Ngoài phạm vi v1

- Voice conversation, chấm phát âm, nhận dạng nét viết kanji.
- Tự tạo toàn khóa học từ mọi PDF, RAG toàn thư viện/vector search.
- Thanh toán/subscription, cộng đồng/bảng tin/chat giữa người dùng.
- Microservices và hạ tầng phân tán.
- Nhập hoàn chỉnh toàn bộ tài liệu N5/N4 hoặc cam kết có mọi trình độ ngay bản đầu.
- Version toàn bộ giáo trình, giao diện quản trị permission động và triển khai production có SLA.

## 9. Các quyết định còn mở

| Mục | Cần chốt trước |
| --- | --- |
| Phân công hai thành viên, phạm vi mỗi người, lịch còn lại và cách review | Bắt đầu làm song song |
| Nhóm câu nghe, ảnh, đúng/sai, nhiều chỗ trống và ranh giới submit nhóm/quiz | Entity/API/migration bài tập |
| Biểu diễn annotation furigana/đoạn từ, validation và cách sửa câu an toàn | KOT-11, trước entity/API/migration nội dung |
| Model Gemini khả dụng, provider mặc định, quota và chuyển provider | Tích hợp AI |
| Phần cứng và model Ollama | Tải/chạy model local |
| Cột/template import, quy tắc nhận diện trùng | Import |
| Danh sách/nội dung 5 lesson demo | Nhập học liệu và nghiệm thu |
| Responsive/motion chi tiết của bản đồ 3D, landing cuối cùng | Triển khai từng view |
| Tên riêng Shiba | Tùy chọn, không chặn phát triển |

## 10. Nguồn tham chiếu và phối hợp

- Requirement này mô tả **sản phẩm cần có**; [progress](docs/progress.md) ghi **đã làm và đã kiểm chứng**.
- [Architecture](docs/architecture.md), [database design](docs/database-design.md), [DBML](docs/kotoba.dbml) mô tả cách thực hiện; phần học/nghe còn là thiết kế, không coi toàn bộ là migration đã chạy.
- [Theme](docs/design/theme.md), [design system](docs/design/design-system.md), [nguồn nghe](docs/listening-source-review.md) cung cấp ràng buộc chuyên biệt.
- [README](README.md) là hướng dẫn setup/chạy; [backlog](docs/backlog.md) là ticket/gate; [session guide](docs/session-guide.md) hỗ trợ bàn giao giữa các chat.
- Tài liệu cũ có thể còn ghi “một người”; bối cảnh cộng tác hiện tại là **hai người**, chưa tự thay đổi phạm vi hoặc lịch. Phân công cụ thể sẽ cập nhật sau khi thống nhất.
- Khi làm song song cần thống nhất contract API, người phụ trách migration/shared components và tránh cùng sửa một checkout. Đây là lưu ý phối hợp, chưa mặc định áp đặt một Git workflow chưa được hai thành viên chọn.
- Yêu cầu mới được thống nhất thay thế quyết định cũ; cập nhật requirement, thiết kế và ticket bị ảnh hưởng cùng thay đổi, không chỉ giữ trong lịch sử chat.
