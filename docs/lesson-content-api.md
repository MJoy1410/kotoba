# KOT-11 — vocabulary, grammar và annotation

Thiết kế chốt trước entity/API/migration, ngày 2026-12-09. Giữ Controllers → Application validation → transactional EF store. Nguồn thực: `resource/knowledge/JLPT-N5/lessons/lesson-01.md`; transcript chính là `.context.*`, giữ provenance và cờ audio_verified=false. Ticket này không thêm player, quiz, RAG hoặc giả định transcript đã nghe kiểm chứng.

## Biểu diễn ví dụ

UI biên soạn bài (follow-up 2026-12-10): Từ vựng/Ngữ pháp là hai khung chuyển tại
chỗ, URL `?section=grammar|vocabulary`, cùng contract đọc hiện có. Từ vựng dùng lưới
3/2/1 cột tùy màn hình và bộ lọc local trên toàn bộ membership của bài. Bộ lọc đọc
nhãn `partOfSpeech` đã biên soạn: Danh từ, Động từ nhóm/loại 1/2/3 (hoặc I/II/III),
Tính từ đuôi い/i hoặc な/na; chưa rõ nhóm/đuôi hiện riêng, các nhãn khác giữ Loại khác.
Không suy luận từ cách viết. Form gợi ý nhãn bằng datalist, không sửa dữ liệu cũ hoặc
thay contract/schema. Gate local chỉ đọc: `node frontend/tests/lesson-layout-dev-gate.mjs`.

Ví dụ `{sentenceJa,reading,translationVi,sortOrder,segments}`. `segments` là danh sách theo thứ tự `{text,reading?,vocabularyId?}`. Mảng rỗng nghĩa là chưa annotation: KOT-12 hiển thị nguyên câu/cách đọc tổng. Nếu có đoạn, nối text phải **bằng chính xác** sentenceJa (không normalize NFKC, trim hoặc sửa dấu câu của câu Nhật). Không offset UTF-16 nên không lệch vì surrogate pair, dấu kết hợp hoặc thay đổi câu. Sửa câu gửi lại toàn bộ ví dụ + đoạn; server từ chối nếu không khớp. Reading đoạn là cách đọc do người biên soạn xác nhận, không ghép âm kanji.

Lưu `example_annotations` có đúng một FK owner vocabulary_example/grammar_example (CHECK XOR), sort_order unique theo owner và FK vocabulary_id tùy chọn tới thư viện từ. Một đoạn có cả reading và vocabularyId được dùng cho furigana/tra nhanh; một từ kana có thể chỉ có vocabularyId. Không nhận HTML/ruby từ client. Văn bản hiển thị bằng React text; explanation lưu plain text ở KOT-11, không render HTML/Markdown chưa sanitize.

V1 chỉ gắn từ khi text của đoạn bằng chính xác surface của entry. Dạng biến đổi/alias chưa tự suy ra. Đổi surface của entry đang được annotation tham chiếu bị từ chối nếu làm sai text; phải sửa/bỏ annotation ở nội dung được phép sửa trước. Đây là kiểm nhất quán cấu trúc; nghĩa/cách đọc vẫn cần review biên tập.

Giới hạn: câu/reading/bản dịch ≤2000, mỗi ví dụ ≤200 đoạn; text đoạn không rỗng và tổng phải khớp câu. Mỗi entry/grammar tối đa 20 ví dụ, sortOrder không trùng 0–1000000. Surface 1–120, kana reading 1–200, meaningVi 1–4000, partOfSpeech 1–40, usageNote ≤4000; level N5/N4. Không ép unique(surface,reading): cho phép đồng âm/khác nghĩa. Grammar title ≤200, pattern ≤2000, explanationVi ≤12000.

## Routes

Mọi route cần bearer hợp lệ, no-store; writes dùng HTTPS + exact Origin. GET thư viện có query/page/pageSize theo KOT-10, tìm surface/reading/meaning, tổng count và trang cùng snapshot.

| Route | Quyền / ý nghĩa |
| --- | --- |
| GET /api/admin/vocabulary | content.draft.write; thư viện, có search/paging |
| GET /api/admin/vocabulary/{id} | content.draft.write; entry đầy đủ và version |
| POST /api/admin/vocabulary | content.draft.write; tạo entry + ví dụ/đoạn nguyên tử, 201 |
| PUT /api/admin/vocabulary/{id} | content.draft.write; version entry; Moderator không sửa entry đang được dùng trong bất kỳ lesson Published chưa archive, kể cả course bị ẩn |
| GET /api/admin/lessons/{id}/content | content.draft.write; lesson + vocabulary links + grammar để soạn |
| PUT /api/admin/lessons/{id}/vocabulary | content.draft.write; `{version,items:[{vocabularyId,sortOrder,category?}]}`; thay danh sách liên kết, không sao chép entry |
| POST /api/admin/lessons/{id}/grammar | content.draft.write; `{version,title,pattern,explanationVi,sortOrder,examples}`; version là Lesson.Version |
| PUT /api/admin/grammar/{id} | cùng payload, kiểm Lesson.Version; sửa grammar và con đổi version lesson |
| POST /api/admin/grammar/{id}/remove | `{version}` lesson; xóa nội dung grammar của lesson được phép sửa |
| GET /api/lessons/{id}/content | learning.use; chỉ lesson/course Published, chưa archive; entry không archive |
| GET /api/vocabulary/{id} | learning.use; chỉ entry có liên kết tới lesson/course Published, chưa archive |

Không thêm quyền mới. Admin sửa nội dung live cần content.shared.write đối với shared entry; Moderator chỉ sửa entry chưa dùng live và lesson Draft. Kiểm **mọi liên kết**, không chỉ bài đang mở. Chưa thêm archive entry trong KOT-11 để tránh archive làm hỏng các lesson/annotation đã dùng.

Mở rộng KOT-14: visibility của entry và bảo vệ shared entry xét cả membership trong bài kanji. Learner chỉ đọc từ khi có bài thường hoặc bài kanji Published trong khóa Published; quan hệ `vocabulary_kanji` đơn thuần không công bố từ. Moderator không sửa từ đã dùng trong bất kỳ loại bài Published, kể cả khóa đang ẩn. Xem [kanji-api.md](kanji-api.md).

## Transaction, quyền và đồng bộ

- Dùng cùng khóa curriculum của KOT-10 + kiểm lại actor/stamp/family/permissions sau khóa; serialize đổi liên kết/publish/shared update để tránh bypass quyền qua race.
- Entry có Version riêng; ví dụ được thay toàn bộ cùng transaction, ID ví dụ/annotation được server sinh lại khi thay. Các ID này chưa là public historical identity; không dùng chúng làm khóa quiz/attempt. Grammar/links dùng version của lesson, phản hồi trả snapshot lesson/content mới để FE cập nhật.
- Draft cho phép annotation target chưa liên kết cùng lesson trong quá trình biên soạn. Publish kiểm target tồn tại, không archive, và thuộc vocabulary của chính lesson; không lộ từ Draft qua annotation. Sửa lesson Published/link/shared entry bởi Admin phải tiếp tục giữ invariant này cho mọi lesson Published bị ảnh hưởng. Không cho unlink từ đang được annotation sử dụng trong bài Published.
- GET learner phòng thủ: chỉ trả vocabularyId của đoạn nếu target thật sự đọc được; không trả lookup payload/từ Draft. Text/reading của đoạn vẫn giữ nguyên. Query entry detail lọc lại visibility mỗi lần.
- Version sai → 409 curriculum.changed; thiếu/invalid fields → 400 validation_failed; target sai → 409 curriculum.annotation_target/annotation_links_required; quyền sai → 403 curriculum.forbidden; nội dung ẩn/không có → 404 curriculum.not_found. Không retry mutation tự động.
- Publish kiểm dữ liệu đã có (examples/annotation/link/level/grammar). Không tự đặt thêm số lượng tối thiểu cho mọi lesson; KOT-13 mới xác nhận lesson mẫu đầy đủ. Chỉ có metadata không được tính gate tuần 3.

## Nguồn lesson 1 và ranh giới

Dùng 47 dòng từ vựng và 5 mẫu ngữ pháp từ Markdown làm dữ liệu biên soạn/kiểm thử thực. Đọc nghĩa/reading/ngữ pháp theo nguồn, các phần bổ sung loại từ/cách đọc câu/annotation phải ghi rõ là biên soạn. Có thể chuẩn bị bản Draft để review; không tự publish hoặc tính KOT-13 Done. Transcript được giữ nguyên ở resource để nối media/KOT-15–16 và AI/KOT-27 sau; chưa đưa đáp án nghe vào learner content API.

## Dữ liệu Draft đã chuẩn bị

`node scripts/prepare-lesson-one.mjs` tạo `resource/knowledge/JLPT-N5/lessons/lesson-01.curriculum-draft.json`: 47 dòng được đọc từ bảng Markdown, 5 mẫu grammar, 5 ví dụ được chọn và đối chiếu nguyên văn Nhật/bản dịch với Markdown. Chỉ ví dụ có từ tương ứng được gắn vào entry; các từ còn lại giữ examples=[] để review, không tự bịa 47 ví dụ. Loại từ, toàn bộ cách đọc câu, tóm tắt giải thích và annotation là phần biên soạn, đã ghi trong source note. Giữ SHA nguồn và 3 canonical transcript references; không nhập ASR gốc hoặc đáp án nghe vào API nội dung.

`scripts/apply-lesson-one-draft.mjs` là maintenance local CreateOnly qua API có quyền, không phải tính năng import CSV/Excel/KOT-31. Đọc `{email,password}` từ stdin, chỉ gọi https://localhost:7041, giữ bearer/refresh cookie trong memory và logout sau chạy. Không truyền credential trong argument hoặc commit. Tạo/nhận diện entry bằng marker nguồn trong usageNote, giữ nội dung đã có khi chạy lại; nếu lỗi giữa chừng phải review Draft trước rerun, không tự retry mutation.

Đã chạy hai lần trên dev: cùng lesson `ce80744e-d9a3-4088-8251-8c0b2a2de83b`, vẫn 47 từ/5 grammar, status Draft. Course `jlpt-n5` cũng chưa tự publish. URL biên soạn: `/admin/lessons/ce80744e-d9a3-4088-8251-8c0b2a2de83b/content`. Chưa coi dữ liệu này là nội dung đã duyệt/gate KOT-13.

## Review và kiểm chứng

Đăng nhập Admin/Moderator → Biên soạn nội dung → Thư viện từ vựng. Tại từng lesson chọn **Nội dung bài** để chọn/sắp xếp/category từ, thêm/sửa/bỏ grammar và biên soạn ví dụ/đoạn/target. Giao diện có preview ruby cho người soạn; bật/tắt và thẻ tra của Learner sẽ làm KOT-12. KOT-11 giữ `/learn` như trước.

Kiểm tra: `dotnet test backend/Kotoba.slnx -c Release --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false`; FE build/lint/test:ui như README. Postman collection `postman/collections/lesson-content` có 3 boundary requests/6 assertions, chạy local với `--no-report-events --ssl-extra-ca-certs frontend/.certs/localhost.pem`; không init/publish workspace. CORS đã bổ sung PUT và có kiểm preflight từ exact allowed Origin. Kết quả hồi quy tổng cuối buổi ghi tại progress.md.

Kết quả cuối KOT-11: **32 unit + 189 integration passed**, gồm 6 Chrome HTTPS, sau migration từ DB trống trên container tạm đã dọn. **25 UI foundation tests với API mô phỏng đạt**, FE build/lint sạch; sau chỉnh CSS form đã chạy lại 5 cases KOT-11 đạt. Mới có 6 unit + 14 HTTP + 1 Chrome + 5 UI cases; bao gồm Unicode/câu lệch đoạn, target sai, rollback unlink/unique order, shared Published qua lesson Draft, snapshot/version, preflight PUT và fallback target Draft. Postman local 6 assertions passed. Đây là bằng chứng local; không gọi là GitHub Actions đã đạt.
