# KOT-15 — file local và quyền truy cập

## Mở rộng KOT-16 — playback và PDF

Follow-up Admin 2026-12-11: POST `/api/admin/media/{id}/access` cấp cookie 5 phút
chỉ cho `/api/admin/media/{id}/content`, cần bearer media.upload + HTTPS/Origin,
giữ scope uploader/Admin kể cả file Draft/unlinked. Payload có cờ editorial,
cookie riêng; không dùng chéo grant Learner/Admin. GET/HEAD editorial content vẫn
kiểm session/role/scope mỗi request. UI Admin có **Nghe thử / Xem PDF** ở danh sách
đã gắn và thư viện, dùng chung player/viewer qua editorial access. GET admin/media
nhận filter tùy chọn `kind=Pdf|Audio|ImportFile`, lọc trước count/paging; màn Kanji
chỉ liệt kê PDF, không trộn audio của bài tiếng Nhật.

- POST `/api/media/{id}/access`: bearer learning.use, HTTPS/exact Origin. Chỉ cấp
  sau khi kiểm file có bài/khóa Published và phiên còn sống; 200 `{expiresAt}`.
  Set-Cookie Secure/HttpOnly/SameSite=Strict, Path chỉ `/api/media/{id}/content`,
  thời hạn 5 phút; payload Data Protection gồm asset/user/stamp/session/expiry,
  không JWT trong URL/localStorage. Frontend gia hạn mỗi phút khi viewer đang mở.
  Cần frontend/API cùng site (local khác port vẫn cùng site); không hứa cross-site
  iframe/third-party cookie deployment. Khi thêm domain deploy phải đối chiếu cấu hình.
- GET/HEAD `/api/media/{id}/content` tiếp tục nhận bearer, thêm scheme MediaAccess
  chỉ trên route này. Cookie không dùng được cho metadata/admin/API khác; luôn kiểm
  lại DB live session/role + asset/Published trước 200/206/416. Unpublish/logout/khóa
  tài khoản chặn request mới dù cookie chưa hết hạn. Không thu hồi bytes đã nhận.
- Native audio dùng credentials + cookie, không blob tải toàn bộ; play/pause/tua,
  tốc độ 0.75/1/1.25/1.5/2 và lặp, không autoplay. Chuyển track/thoát bài/logout dừng audio.
- PDF.js lazy load khi mở tài liệu, render một trang theo lượt, bật Range và tắt
  stream/prefetch toàn bộ. Giới hạn điều hướng theo physical pageStart/pageEnd;
  kiểm numPages thực, báo sai khoảng trang thay vì lặng lẽ đổi. Không tự nhập transcript.

Contract 2026-12-10, Controllers → Application → Infrastructure. Không upload học liệu
nguồn tự động, không xuất bản bài/khóa. Player/PDF viewer thuộc KOT-16.

- POST `/api/admin/media`: multipart `file`, `kind=Pdf|Audio|ImportFile`; cần
  `media.upload`, session sống, HTTPS/exact Origin. 201 metadata, không trả storage key.
  PDF tối đa 50 MiB, audio MP3/WAV/M4A tối đa 50 MiB, CSV UTF-8 import tối đa 2 MiB.
  Kiểm extension và nội dung/header; MIME do server chọn. Import chỉ lưu nguồn riêng,
  chưa parse/import (KOT-31). Bytes bất biến; thay file tạo asset mới.
- GET `/api/admin/media?page=1&pageSize=20`: Admin xem tất cả, Moderator chỉ file mình
  tải lên; metadata/content GET `/api/admin/media/{id}` và `/{id}/content` cùng scope.
- GET/PUT `/api/admin/{lessons|kanji-lessons}/{id}/media`: đọc/thay các PDF và track
  bằng `{version,documents:[{assetId,title,pageStart?,pageEnd?,sortOrder}],audio:[{assetId,title,transcriptJa?,translationVi?,sortOrder}]}`.
  Kanji chỉ nhận PDF, audio thuộc lesson tiếng Nhật theo schema đã chốt. PUT cần
  media.upload + content.draft.write; Moderator sửa Draft, Admin sửa Published.
  File mới gắn phải thuộc uploader hoặc Admin; file đã gắn có thể giữ nguyên.
  Mọi thay đổi nguyên tử, đổi Lesson.Version; stale trả 409. PDF dùng trang vật lý
  1-based, cặp start/end cùng null hoặc cùng có và end≥start. Chưa suy ra page count
  hoặc duration từ header; không khai báo metadata đoán. Viewer KOT-16 đối chiếu số trang.
- GET `/api/{lessons|kanji-lessons}/{id}/media`: metadata chỉ khi bài và khóa Published,
  chưa archive; cần learning.use. Trả documents/audio/version, không có storage key.
- GET `/api/media/{id}/content`: bearer hoặc cookie scoped KOT-16 + learning.use, asset phải đang gắn
  ít nhất một bài Published trong khóa Published. Unlinked/Draft/ImportFile/ẩn trả 404.
  Kiểm lại quyền mỗi request, kể cả Range; không cấp URL public/ticket chứa token.
  FileStreamResult hỗ trợ Range/206/416, no-store, nosniff; PDF/CSV attachment.
  KOT-16 cấp cookie theo file cho native reader; API clients vẫn dùng bearer, không đặt JWT vào query string.

Các phản hồi lỗi: 400 invalid_request/validation_failed, 401 auth, 403 quyền/origin,
404 curriculum.not_found, 409 curriculum.changed/media_target, 413 media.too_large,
415 media.unsupported_file. Header/body lỗi không lộ key/path/credentials.
Giới hạn mỗi bài: 20 PDF, 50 tracks; order 0..1000000 không trùng mỗi loại, title≤200,
transcript/bản dịch≤20000. Chưa hỗ trợ xóa/ghi đè asset, không có đường dẫn client.

File nằm dưới Storage:RootPath (mặc định `storage/media` ngoài webroot). Server sinh
key UUID; stream upload có giới hạn, hash SHA-256. Lỗi metadata/validation hoặc session
bị thu hồi dọn file vừa tạo; crash process có thể để file mồ côi, không tự xóa học liệu.
DB giữ FK metadata. Dữ liệu import riêng chỉ uploader/Admin đọc, không gắn bài học.

Màn quản trị: `/admin/lessons/:lessonId/media` và
`/admin/kanji-lessons/:lessonId/media`, mở từ **PDF và audio** / **PDF của bài** ở màn
biên soạn. Upload multipart dùng bearer trong memory, trình duyệt tự đặt boundary;
không tự retry mutation nếu mất kết nối. File tải lên được giữ ở thư viện, người
biên soạn chọn **Gắn và sắp học liệu** để đặt tên, khoảng trang PDF, thứ tự và
transcript/bản dịch tùy chọn. Bỏ liên kết giữ nguyên bytes/asset để không phá các bài khác.

Kiểm lại:

```powershell
dotnet test backend/tests/Kotoba.IntegrationTests -c Release --filter 'FullyQualifiedName~CurriculumTests.Media'
dotnet test backend/tests/Kotoba.IntegrationTests -c Release --filter 'FullyQualifiedName~RealMediaUi'
npm run test:ui --prefix frontend -- media.spec.ts
postman collection lint postman/collections/media
postman collection run postman/collections/media --no-report-events
```

Postman chỉ kiểm anonymous/no-store/không cấp cookie (8 requests/18 assertions); lifecycle/quyền,
format, cleanup và Range do HTTP/PostgreSQL tests kiểm. Chrome thật dùng database
kiểm thử và fixture tự dọn, không upload học liệu nguồn của người dùng. MIME/header
validation không phải antivirus hoặc parser PDF đầy đủ; PDF tải dạng attachment,
không render HTML hoặc nội dung import tại server. MP3 yêu cầu frame có đủ độ dài;
M4A kiểm cấu trúc box có audio handler, không nhận video. PageCount/DurationSeconds
chưa tính, giữ null; kiểm số trang thực và player nằm ở KOT-16. Chưa có import XLSX.

KOT-16 đã hoàn tất player/reader (phần đầu tài liệu). PDF.js pin6.5.438 theo
[API chính thức](https://mozilla.github.io/pdf.js/api/draft/module-pdfjsLib.html),
worker chỉ tải khi mở PDF. `npm ci` chạy postinstall chép cmaps/standard_fonts/wasm
và LICENSE từ package vào `public/pdfjs/` (ignored); build đóng gói vào dist. Nếu
thư mục sinh bị xóa, chạy `npm run postinstall --prefix frontend`. Đây chỉ là tài
nguyên thư viện, không đưa học liệu riêng vào public. PDF xem từng trang với canvas
và phần văn bản có thể mở; không thực thi JavaScript/annotation action từ tài liệu.
