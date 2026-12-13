# KOT-14 — Kanji và liên kết từ vựng

Contract: Controllers → Application validation → CurriculumStore/KotobaDbContext.
Quyết định mới 2026-12-10: khóa tiếng Nhật và khóa kanji là các course độc lập.
`Course.kind = Japanese | Kanji`; mỗi khóa có slug, title, trạng thái, thứ tự và lifecycle
riêng. Lesson thường chỉ thuộc Japanese, KanjiLesson chỉ thuộc Kanji. Quan hệ từ–kanji
vẫn là thư viện dùng chung, không buộc hai khóa cùng parent hoặc cùng trạng thái.

CourseInput thêm `kind`: create bỏ trống mặc định Japanese để tương thích callers cũ;
update bỏ trống giữ loại cũ. Giá trị lạ → 400; đổi loại khóa đã tạo →
409 `curriculum.course_kind_locked`. Tạo bài sai loại → 409
`curriculum.course_kind_mismatch`; GET danh sách bài dưới khóa sai loại → 404.
GET `/api/courses` và `/api/admin/courses` nhận filter `kind=Japanese|Kanji`, lọc trước
count/paging; bỏ filter trả cả hai loại. CourseView luôn trả `kind`.

Migration chuyển khóa cũ thành Japanese, tạo khóa Kanji độc lập cho từng khóa cũ và
chuyển FK của các KanjiLesson sang đó; giữ id bài, items và vocabulary_kanji. Nếu có
bài kanji cũ thì giữ lifecycle parent để không tự ẩn nội dung đang học; khóa mới chưa
có bài bắt đầu Draft. Các khóa tạo sau migration chỉ tạo đúng một loại được chọn.

| HTTP | Route (prefix `/api`) | Kết quả |
| --- | --- | --- |
| GET | `admin/kanji?page=1&pageSize=20&query=` | CurriculumPage<KanjiView> |
| POST / PUT | `admin/kanji` / `admin/kanji/{id}` | Tạo 201 / sửa 200 KanjiView |
| POST | `admin/kanji/{id}/archive` | Archive chữ chưa dùng trong nội dung Published |
| GET | `admin/courses/{id}/kanji-lessons` | Bài kanji, bao gồm Draft |
| POST | `admin/courses/{id}/kanji-lessons` | Tạo Draft 201 |
| PUT | `admin/kanji-lessons/{id}` | Sửa metadata, 200 |
| GET | `admin/kanji-lessons/{id}` | KanjiLessonContentView (lesson + items + groups) |
| PUT | `admin/kanji-lessons/{id}/items` | Thay toàn bộ danh sách chữ có thứ tự |
| POST | `admin/kanji-lessons/{id}/{publish,unpublish,archive}` | Đổi trạng thái, 200 |
| GET / PUT | `admin/vocabulary/{id}/kanji` | Đọc/thay toàn bộ liên kết; PUT dùng version từ |
| GET | `courses/{id}/kanji-lessons` | Chỉ bài Published trong course Published |
| GET | `kanji-lessons/{id}` | Chi tiết bài Published và chữ theo thứ tự |
| GET | `kanji/{id}` | Chi tiết chữ đã nằm trong bài kanji Published |
| GET | `kanji/{id}/vocabulary?page=1&pageSize=20&query=` | Từ liên quan có bài thường hoặc bài kanji Published trong khóa Published |
| GET | `vocabulary/{id}/kanji` | Chữ liên quan được phép học; mảng rỗng hợp lệ |

KanjiInput: character (một Unicode scalar Hán tự CJK), hanViet (1–100), meaningVi
(1–4000), onReadings/kunReadings (mảng bắt buộc, có thể rỗng, ≤20 âm/mảng,
≤100 ký tự/âm, không trùng), strokeCount (null hoặc 1–64), mnemonic (≤4000),
jlptLevel (N5/N4), version (bắt buộc khi sửa).
Character được trim và NFC; không tự ghép âm thành cách đọc từ.

KanjiLessonInput: slug/title/description/sortOrder/version theo course/lesson hiện có.
ItemsInput: version bài + items [{kanjiId,sortOrder}], ≤200 chữ, id và thứ tự không trùng.
VocabularyKanjiInput: version từ + kanjiIds (≤120, không trùng). Mỗi chữ phải tồn tại,
chưa archive và xuất hiện đúng trong surface. Từ kana có danh sách rỗng; không tự gắn chữ.
Kanji dùng được ở bài cùng level; không ép level từ trùng level từng chữ.

Mọi GET yêu cầu learning.use hoặc content.draft.write ở editorial; response no-store.
Mutations yêu cầu session sống + HTTPS/exact Origin. Moderator soạn Draft và publish
trực tiếp, Admin sửa Published/unpublish/archive. Chữ hoặc liên kết từ dùng chung đã
Published (kể cả course đang ẩn) cần Admin + content.shared.write để sửa.
Không sửa chữ thành ký tự không còn khớp các từ liên kết; không sửa surface từ làm mất
chữ đã liên kết. Không archive chữ khi còn bài kanji hoặc từ Published sử dụng.

Mọi mutation dùng transaction và cùng advisory lock với curriculum, version chống ghi
đè. Stale 409 curriculum.changed; không tìm thấy/ẩn 404 curriculum.not_found;
không đủ quyền 403 curriculum.forbidden; validation 400 validation_failed;
trùng chữ 409 curriculum.character_in_use, trùng slug 409 curriculum.slug_in_use;
liên kết không hợp lệ 409 curriculum.kanji_target; rỗng khi publish 409 curriculum.kanji_items_required.
Không xóa file hoặc thêm progress/media trong KOT-14.

## Giao diện và cách kiểm chứng

### Nội dung từ ghép/ví dụ — mở rộng KOT-14

`PUT /api/admin/kanji-lessons/{id}/content` nhận
`{version,groups:[{kanjiId,vocabulary:[{vocabularyId,sortOrder,category?}],examples:[{sentenceJa,reading,translationVi,sortOrder}]}]}`.
Thay toàn bộ nội dung bài trong một transaction; đọc lại qua GET kanji-lessons hiện có,
thêm `groups:[{kanjiId,vocabulary:[{entry,sortOrder,category}],examples:[...]}]`.
Mỗi group phải là chữ đã chọn trong bài, không trùng; tối đa 30 từ/20 ví dụ mỗi chữ,
tổng 500 liên kết/200 ví dụ mỗi bài. Thứ tự không trùng trong từng nhóm, 0–1000000.
Câu/cách đọc/bản dịch bắt buộc, ≤2000 ký tự; giữ nguyên câu Nhật, không tự ghép âm.
Ví dụ kanji có cách đọc cả câu, chưa có annotation theo đoạn; đây là câu ví dụ của bài,
không tự gắn vào ví dụ từ dùng chung hoặc chuyển thành grammar.

`kanji_lesson_vocabulary` là liên kết thật tới entry dùng chung, nhóm theo chữ; từ phải
có liên kết vocabulary_kanji đúng chữ và cùng level khóa. `kanji_lesson_examples` sở hữu
câu ví dụ theo group bài/chữ. FK composite tới kanji_lesson_items ngăn nhóm lạc bài.
Sắp lại chữ giữ nội dung; bỏ chữ khỏi bài xóa đúng nội dung group đó trong transaction.

Visibility từ dùng hợp của lesson thường Published và kanji lesson Published trong
course Published, chưa archive; chỉ gắn vocabulary_kanji không tự công bố entry. Moderator
không sửa entry/quan hệ chữ của từ đã dùng trong bất kỳ bài Published (kể cả khóa ẩn).
Admin sửa live vẫn phải giữ FK, level và annotation của các lesson đang dùng. Nội dung
bài Draft sửa bằng Moderator; Published sửa bằng Admin. Version là version của bài,
chung với metadata và sắp chữ; stale trả 409 curriculum.changed, không auto retry.

- `/admin/kanji`: thư viện chữ, tạo/sửa, tìm kiếm/phân trang, archive có xác nhận.
- `/admin/courses`: course loại Kanji có liên kết **Bài kanji** tới
  `/admin/courses/:courseId/kanji-lessons`; tạo bài, mở **Nội dung bài**, chọn chữ và sắp thứ tự bằng Lên/Xuống,
  xuất bản trực tiếp bằng Moderator. Admin gỡ xuất bản/archive/sửa Published.
- `/admin/kanji-lessons/:lessonId/content`: chọn chữ để biên soạn từ ghép/ví dụ,
  dùng liên kết **Nội dung bài** ở danh sách bài. Danh sách dùng **Chỉnh sửa** cho metadata,
  thao tác **Chọn và sắp chữ** nằm trong trang nội dung. Khung tiêu đề có **Mở thư viện từ vựng**
  và **PDF của bài**, nút tải lại ở bên dưới, đồng bộ bố cục bài tiếng Nhật.
  Bài mẫu 1 đã nhập 5 chữ,
  24 mục từ và 5 ví dụ, khóa và bài vẫn Draft để review.
- Trang biên soạn và bài học chia từ thành hai khung On/Kun theo category đã biên soạn;
  giữ ghi chú nguồn, từ chưa phân nhóm hiện riêng. Desktop hai cột, mobile xếp dọc.
  Năm chữ bài 1 có hình gợi nhớ trích PDF 1–2, source/citation trong asset README;
  đây là minh họa cố định, chưa phải tính năng upload/phân quyền học liệu.
- `/admin/vocabulary`: **Liên kết kanji** mở bộ chọn, chỉ thêm chữ có trong surface;
  đọc version mới nhất và gửi toàn bộ danh sách đã kiểm tra.
- `/learn/kanji`: chọn course → bài độc lập → chữ → từ; từ mở thẻ tra hiện có, phần
  **Xem chi tiết → Kanji trong từ** dẫn ngược tới chữ. Bài chưa xuất bản không hiển thị.
- Form dùng dialog/focus/keyboard/error/loading/empty hiện có; response thất bại không
  rõ kết quả hoặc stale bắt buộc tải lại trước khi lưu tiếp. Không có nút ôn giả.
- Giao diện kanji cơ bản đủ kiểm chứng liên kết trong KOT-14. KOT-16 vẫn còn phần
  nghe/PDF, tích hợp học liệu và review tổng thể giao diện học; KOT-17 giữ progress/notes.

Luồng để giải thích khi phỏng vấn: request đi qua JWT/policy → Controller → Application
normalize/validate → Store kiểm session/quyền/trạng thái trong transaction → ghi các FK
và đổi Version. Nhiều–nhiều cho phép một từ có nhiều chữ và một chữ có nhiều từ.
Learner query lọc Published ở cả course và bài; quan hệ không suy ra âm đọc cả từ.

Kiểm thử có thể chạy lại:

```powershell
dotnet test backend/tests/Kotoba.IntegrationTests -c Release --filter 'FullyQualifiedName~Kanji'
npm run test:ui --prefix frontend -- kanji.spec.ts kanji-content.spec.ts
dotnet test backend/tests/Kotoba.IntegrationTests -c Release --filter 'FullyQualifiedName~RealKanjiUi'
postman collection lint postman/collections/kanji
postman collection run postman/collections/kanji --no-report-events
```

HTTP/Chrome dùng `kotoba_rebuild_check`, fixture tự tạo/dọn dữ liệu, không dùng học liệu
dev. Chrome dùng cert HTTPS local và Vite 5174 với `--bypass-lock` vì dev có thể chạy
5173 đồng thời; API test dùng cổng Kestrel riêng. UI Playwright foundation dùng API mô
phỏng; không coi kết quả đó là kiểm chứng API thật. Postman ở đây chỉ kiểm ranh giới
anonymous/no-store; lifecycle/quyền/concurrency được kiểm bằng HTTP integration/Chrome.
