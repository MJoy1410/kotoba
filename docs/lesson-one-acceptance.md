# KOT-13 — lesson mẫu và gate tuần 3

Ngày kiểm: 2026-12-10. Branch `codex/kot-13-lesson-one` nối từ KOT-12 `c637ce1`; chưa merge main. KOT-13 hoàn thành phạm vi vocabulary/grammar của tuần 3, không phải toàn bộ các bài tập/nghe/đọc hiểu trong sách.

## Đối chiếu nội dung

Đã render và xem trang vật lý 13–20 của PDF `resource/JLPT-N5/reading/N5 Đa Giác Quan.pdf`. Đối chiếu 47 entry (34 STT nhóm trong sách, nhóm quốc gia tách riêng), kana/nghĩa, 5 mẫu ngữ pháp, phần giải thích tóm tắt và 6 câu Nhật/bản dịch được chọn. Trang 13–14 là bảng từ; trang 15–20 là ngữ pháp. PDF có khoảng cách trình bày được bỏ khi chuẩn hóa câu vào Markdown; không sửa câu khi bật/tắt furigana.

| Ví dụ | Trang PDF | Kiểm hiển thị |
| --- | ---: | --- |
| 私は会社員です。 | 15 | 私/会社員 có reading và link |
| 佐藤さんは医者です。 | 15 | Không annotation, giữ nguyên câu/cách đọc tổng |
| あの人はベトナムの歌手です。 | 17 | Link ベトナム chỉ kana, không ruby |
| 私は教師じゃありません。会社員です。 | 18 | Câu phủ định + thông tin đúng |
| あの人はだれですか。 | 19 | Link từ để hỏi, không tự đổi nghĩa câu |
| 新一くんは学生です。ランさんも学生です。 | 20 | Reading 新一, hai lần 学生, も |

Giữ lưu ý nguồn về hạn chế dùng あなた và gọi tên kèm ～さん. Bổ sung ghi chú giải thích だれ là từ hỏi danh tính; không tự sửa nguyên văn bảng nguồn “Ai đó?”. Loại từ/cách đọc cả câu/annotation/giải thích tóm tắt là phần biên tập, không phải nguyên văn mọi dòng trong PDF. Không đổi 47 nghĩa nguồn hoặc tự thêm 47 ví dụ không có trong sách.

`lesson-01.review.json` ghi phạm vi, trang, SHA Markdown, mapping ví dụ và ghi chú. Converter kiểm SHA trước tạo lại `lesson-01.curriculum-draft.json`, giữ trạng thái template Draft cho lần nhập mới. Bản ghi dev được xuất bản riêng qua API/UI. Trạng thái audio_verified/human_verified của transcript được giữ nguyên; chưa nghe đối chiếu hoặc có người khác thẩm định. Không nhập đáp án nghe/hội thoại vào learner API ở ticket này.

## Gate thật đã chạy

- Đăng nhập Admin/Moderator bằng credentials local có sẵn; preflight kiểm đúng lesson, 47 từ/5 grammar và field/examples trước ghi. Snapshot curriculum trước thay đổi ở output local. Không dùng token giả hoặc sửa status trực tiếp trong SQL.
- Khi Draft, làm sạch marker `[source:...]` và thông tin biên soạn nội bộ khỏi usageNote/explanation; thêm ví dụ fallback từ nguồn vào 医者 và grammar khẳng định. Moderator lưu lại 5 grammar khi Draft.
- Learner riêng đăng ký/đăng nhập thật, GET lesson Draft trả 404. Admin xuất bản parent course; **Moderator xuất bản lesson trực tiếp qua UI**, không Admin duyệt lesson.
- Learner đi từ Góc học tập → Tiếng Nhật N5 → lesson 1; 47 từ/5 grammar, 6 ví dụ grammar. Bật/tắt ruby giữ nguyên toàn bộ sáu câu; fallback không annotation vẫn có câu gốc và không link giả; ベトナム mở đúng cách viết/nghĩa Việt. Không còn marker nội bộ trong payload.
- Chrome kiểm desktop 1440/mobile 375, không tràn ngang; đã xem ảnh. Course và lesson dev hiện Published, lesson ID `ce80744e-d9a3-4088-8251-8c0b2a2de83b`.

Lệnh kiểm local có chủ đích, cần API HTTPS 7041 và Vite HTTPS 5173:

```powershell
$env:NODE_EXTRA_CA_CERTS = (Resolve-Path frontend/.certs/localhost.pem).Path
node frontend/tests/lesson-one-dev-gate.mjs
node frontend/tests/lesson-one-dev-gate.mjs --apply
```

Mặc định chỉ preflight; `--apply` cập nhật/xuất bản đúng lesson local khi Draft, không tự retry mutation. Khi đã Published, chỉ kiểm lại, không ghi đè nội dung live. Dừng nếu field/examples bị sửa ngoài bản nguồn; kiểm trạng thái trước chạy lại sau lỗi. Đây là maintenance một lesson, không import tổng quát/KOT-31. Đọc credential từ output local, giữ trong memory; logout mọi phiên kiểm tra. Account learner kiểm chứng riêng còn ở dev, credential ở `output/local-lesson-one-learner-credentials.txt` (gitignored); không đổi quyền account người dùng.

Lần chạy đầu đã publish nhưng selector kiểm thử course trùng tên giữa heading link/CTA; sửa exact selector rồi chạy lại kiểm Published thành công, không phát lại mutation. Một lần hồi quy test DB bị Vite dev giữ project lock; dừng Vite dev rồi chạy lại đạt. Sửa lưu ảnh từ URL Windows bằng fileURLToPath; đã chuyển ảnh về output workspace. Đây là lỗi harness đã xử lý, không đổi production UI/API.

## Bằng chứng và giới hạn

- Gate dev Chrome/API/PostgreSQL thật đạt; JSON kết quả `output/kot13-review/acceptance.json`; ảnh `moderator-published.png`, `learner-1440.png`, `learner-375.png`. Output/snapshot/credentials không commit.
- Test tự động đã lưu `RealLearnerUiReadsPublishedSourceWithFuriganaAndLookup`: chạy lại **1/1 passed**, nay dùng Moderator publish và thêm fallback thật 佐藤さんは医者です。 Dữ liệu test cách ly khỏi dev và tự dọn. Lệnh: `dotnet test backend/tests/Kotoba.IntegrationTests/Kotoba.IntegrationTests.csproj -c Release --no-build --no-restore --filter FullyQualifiedName~RealLearnerUiReadsPublishedSourceWithFuriganaAndLookup`.
- FE lint deny-warnings và Node syntax check đạt. Không đổi production code/API/schema, không migration. Baseline KOT-12 vẫn là 32 unit/190 integration/37 UI cases; không ghi là đã chạy lại toàn bộ ở KOT-13. Không suy kết quả GitHub CI từ kiểm local.
- Tuần 3 đạt gate local. Tuần 4 bắt đầu KOT-14 khi người dùng yêu cầu: thiết kế kanji riêng/liên kết từ; đọc listening-source-review.md trước schema media/practice. Tiến độ cá nhân KOT-17, playback KOT-15/16, ôn KOT-23, AI và import vẫn chưa triển khai.

Khi giải thích phỏng vấn: dữ liệu biên soạn/annotation khác dữ liệu hiển thị; frontend chỉ render đoạn đã gắn, backend giữ visibility và version, xuất bản chuyển trạng thái sau validation. Kiểm Draft bằng learner trước xuất bản giúp chứng minh policy; test với API thật và dữ liệu nguồn bổ sung cho UI mocks.
