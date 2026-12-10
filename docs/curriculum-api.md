# KOT-10 — Course/Lesson

Cập nhật 2026-12-10 / KOT-14: CourseInput và CourseView thêm `kind` (`Japanese`/`Kanji`).
Create bỏ trống mặc định Japanese; update bỏ trống giữ loại đã có. Loại khóa cố định
sau khi tạo (đổi loại trả 409 curriculum.course_kind_locked). GET learner/admin courses
có filter `kind`, áp trước count/paging; không filter trả cả hai. Khóa Japanese chỉ
chứa lesson thường; khóa Kanji chỉ chứa bài kanji (thêm sai loại trả 409
curriculum.course_kind_mismatch). Mỗi khóa xuất bản/ẩn/archive độc lập. Xem
[contract và migration tách khóa](kanji-api.md).

Contract local ngày 2026-12-09. HTTP Controllers → Application validation/use case → Infrastructure/EF/PostgreSQL. Không tạo dữ liệu mẫu hoặc nhập PDF trong ticket này.

## Contract

Mọi route yêu cầu bearer hợp lệ; responses no-store. Query `page=1&pageSize=20&query=`; page 1–100000, size 1–100, query tối đa 100 ký tự. Sắp xếp sortOrder rồi id; tìm title/slug không phân biệt hoa thường. Page `{items,page,pageSize,total}`.

| Route | Quyền / kết quả |
| --- | --- |
| GET /api/courses | learning.use; chỉ course Published, chưa archive |
| GET /api/courses/{courseId}/lessons | learning.use; course khả dụng, chỉ lesson Published, chưa archive |
| GET /api/lessons/{id} | learning.use; kiểm cả course và lesson; không yêu cầu hoàn thành bài trước |
| GET /api/admin/courses | content.draft.write; xem course để biên soạn, gồm archive |
| GET /api/admin/courses/{id} | content.draft.write; metadata course để mở trang biên soạn bằng URL trực tiếp |
| GET /api/admin/courses/{courseId}/lessons | content.draft.write; xem lesson gồm draft/archive |
| POST /api/admin/courses | Admin + content.draft.write; tạo Draft, 201 |
| PUT /api/admin/courses/{id} | Admin + content.draft.write; sửa metadata, 200 |
| POST /api/admin/courses/{id}/{action} | Admin + permission tương ứng; publish/unpublish/archive |
| POST /api/admin/courses/{courseId}/lessons | content.draft.write; tạo Draft, 201 |
| PUT /api/admin/lessons/{id} | content.draft.write; Moderator chỉ sửa Draft; Admin sửa cả Published |
| POST /api/admin/lessons/{id}/{action} | publish: content.publish; unpublish/archive: Admin + permission tương ứng |

Course input: `{slug,title,description?,jlptLevel,sortOrder,version?}`. Lesson input: `{slug,title,summary?,sortOrder,version?}`. Status action body `{version}`. Version UUID bắt buộc khi update/action; tạo mới không nhận status/creator từ client. Slug normalize trim/lowercase, regex `[a-z0-9]+(-[a-z0-9]+)*`, tối đa 100; title trim 1–200, description ≤4000, summary ≤2000, level N5/N4, sortOrder 0–1000000. Không chuyển lesson sang course khác qua update.

Course DTO: id/slug/title/description/jlptLevel/status/sortOrder/publishedAt/archivedAt/createdAt/updatedAt/version. Lesson DTO: id/courseId/slug/title/summary/status/sortOrder/publishedAt/archivedAt/createdAt/updatedAt/version. Không trả CreatedBy hoặc dữ liệu Identity.

400 validation_failed (errors theo field), 401 auth.invalid_session, 403 curriculum.forbidden, 404 curriculum.not_found (gồm nội dung learner không được xem), 409 curriculum.changed/slug_in_use/course_unavailable/archived. Mutation kiểm HTTPS + exact Origin. Không hard delete, không restore archive trong KOT-10.

## Invariants và ranh giới

- Archive độc lập với Draft/Published; archive course ẩn toàn bộ bài nhưng không xóa hoặc đổi status từng lesson. Unpublish course cũng ẩn toàn bộ bài; publish lại chỉ hiện những lesson còn Published, chưa archive.
- Publish lesson phải có course Published, chưa archive. Course Draft vẫn cho phép soạn lesson. Archive course chặn thêm/sửa/publish con. Status actions lặp đúng version hiện tại trả bản hiện có; stale version luôn 409.
- Moderator không sửa lesson Published; Admin cập nhật trực tiếp metadata theo thiết kế v1. Không có quy trình duyệt bổ sung.
- Unique course.slug, unique(courseId, lesson.slug); thứ tự có thể trùng, id ổn định phân xử. FK Restrict, status/level/order CHECK, Version UUID concurrency token.
- Mutation transaction khóa curriculum chung trước user actor; đọc lại active/stamp/family/quyền sau khóa. Cùng khóa curriculum serialize publish parent/child, tránh xuất bản đua với archive/unpublish. Quy mô local v1 phù hợp; không giả định đây là thiết kế cho tải lớn.
- KOT-10 xuất bản cấu trúc/metadata; KOT-11 bổ sung kiểm tra nội dung vocabulary/grammar/annotation khi xuất bản. KOT-13 mới xác nhận lesson thật đầy đủ. Không đánh dấu gate tuần 3 chỉ vì metadata xuất bản được.
- UI ticket này phục vụ biên soạn metadata và quản trị trạng thái; giao diện học nội dung, furigana, tra từ, bản đồ lesson thuộc KOT-12, chưa được tính hoàn thành.

## Kiểm chứng

Collection local ở postman/collections/curriculum; không init/publish workspace hoặc gửi report events. Integration tests sử dụng kotoba_rebuild_check, không ghi dữ liệu test vào database dev. Kết quả tổng cuối buổi ghi trong progress.md.

Hồi quy cuối KOT-10: **26 unit + 174 integration passed**, 0 failed/0 skipped, gồm 5 Chrome HTTPS cases. Chạy trên container PostgreSQL tạm migrate từ trống (InitialIdentity → AddCurriculum), sau đó container đã tự dừng/xóa. **20 UI foundation tests** với API mô phỏng đạt; FE build/lint sạch. Đây là bằng chứng local, chưa phải GitHub Actions run.

- 21 HTTP cases mới: quyền 401/403, DTO không lộ Identity, normalize/binding/validation, unique theo course, pagination/search, publish cần course khả dụng, học bài thứ 25 khi chưa học bài 1, archive/unpublish, stale version và concurrent parent/child.
- Chrome HTTPS thật: Admin tạo/publish course qua UI, Moderator tạo/publish lesson qua UI; Learner bị chặn Draft/biên soạn, đọc được lesson Published qua API và bị chặn lại khi parent unpublish. Learner UI đọc nội dung thuộc KOT-12; không dùng việc GET metadata đạt 200 để nhận hoàn thành gate tuần 3.
- 5 UI cases mới với API mô phỏng: form/status confirmation, mobile/desktop + axe, quyền UI, stale write buộc reload và không tự retry. 15 cases foundation cũ vẫn được giữ.
- Postman lint 3 requests không warning/error; chạy 3 requests/6 assertions đạt trên API HTTPS thật. Đây chỉ kiểm boundary anonymous, không thay thế các HTTP/Chrome cases có quyền.
- Migration đã áp dụng trên dev/test và has-pending-model-changes báo không có thay đổi model chưa migrate. EF vẫn có warning IdentityUserClaim mapped-then-ignored vốn có; không sửa Identity trong ticket này.

## Chạy và review local

Từ root, chạy API và mở terminal riêng cho frontend:

```powershell
dotnet run --project backend/src/Kotoba.Api --launch-profile https
# Terminal khác:
cd frontend
npm run dev
```

Đăng nhập Admin/Moderator rồi chọn **Biên soạn nội dung** hoặc mở `/admin/courses`. Admin tạo course → xuất bản course → Moderator mở **Biên soạn bài** → tạo lesson Draft → xuất bản lesson. Không seed nội dung demo hoặc tiết lộ mật khẩu. `/learn` còn màn nền cũ đến KOT-12.

```powershell
dotnet test backend/Kotoba.slnx -c Release --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false
postman collection lint postman/collections/curriculum
postman collection run postman/collections/curriculum --no-report-events --ssl-extra-ca-certs frontend/.certs/localhost.pem
```

Frontend: `npm run lint`, `npm run build`, `npm run test:ui` (API mô phỏng). Sau UI tests, `npm run build` khôi phục bundle mặc định. Full backend suite cần PostgreSQL test đã migrate, Chrome, Node và certificate local theo hướng dẫn có sẵn.

## Giải thích flow khi phỏng vấn

Controller kiểm HTTP/auth và map result; Application normalize/validate; Infrastructure mở transaction, lấy khóa và kiểm lại quyền actor, rồi cập nhật dữ liệu. Ví dụ hai người mở cùng version: người lưu trước sinh version mới; người lưu sau gửi version cũ nhận 409 và phải tải lại, tránh ghi đè im lặng. Khóa curriculum chung giữ việc xuất bản lesson nhất quán khi Admin đồng thời gỡ/archive course. Truy vấn Learner luôn kiểm cả parent và child, nên đoán UUID hoặc thêm userId vào query không mở được Draft.
