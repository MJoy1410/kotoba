# Kotoba — design system nền KOT-09

Hướng đã duyệt: **Playful Japanese**, coral/teal/navy, nền sáng và Shiba cam/kem khăn teal. Login/register giữ mẫu **Góc bàn học** cùng gió nhẹ và lời chào tiếng Nhật; không đổi thành theme mới khi chuẩn hóa component.

## Nguồn trong code

| Thành phần | File frontend/src |
| --- | --- |
| Tokens màu/type/spacing/radius/motion | shared/styles/tokens.css |
| Native controls, nút, field, feedback | shared/styles/components.css |
| Logo Shiba và accessible home link | shared/ui/Brand.tsx |
| Nút semantic với variant, busy/disabled | shared/ui/Button.tsx |
| Feedback, LoadingState, EmptyState | shared/ui/Feedback.tsx |
| Header/nav responsive + vùng admin | shared/layout/MemberNavigation.tsx, member-shell.css |
| Focus main khi đổi route trong SPA | shared/layout/RouteFocus.tsx |
| Cảnh login riêng | features/auth/StudyScene.tsx, study-scene.css |

Đã dùng shared UI ở auth, trang tài khoản và quản trị. Xóa CSS cũ của word-card scene, chuyển button/form/feedback về shared stylesheet. Không tạo thư viện component tổng quát cho các bài học chưa triển khai; form vẫn dùng label/input/fieldset HTML thật theo nghiệp vụ.

KOT-10 thêm `features/curriculum/`: trang biên soạn Course/Lesson metadata dùng shared Button/Feedback/EmptyState/LoadingState, native dialog và form có label/inline validation. Trạng thái có nhãn chữ, modal trả focus khi đóng, stale/mất phản hồi bắt buộc reload; tiêu đề dài wrap trên mobile. Giữ palette/font hiện có, màn quản trị giảm trang trí. 5 UI cases mới kiểm axe ở 375/1440px và quyền/form/focus/stale; Chrome HTTPS thật kiểm luồng xuất bản và ảnh desktop/mobile. Chưa triển khai màn học/furigana/bản đồ KOT-12.

KOT-11 thêm thư viện vocabulary và trang nội dung lesson, dùng cùng tokens/native dialog/Button. Ví dụ nhập câu Nhật/cách đọc/bản dịch, đoạn chữ/furigana và select entry; preview ruby chỉ cho người soạn. Có tìm từ trong thư viện để gắn đoạn, đổi thứ tự/category lesson links và form grammar plain text. Câu lệch đoạn báo lỗi trước request; lỗi quyền/stale/network không tự retry mutation, buộc reload khi chưa rõ kết quả. Textarea/select theo font/control size hiện có; đọc Nhật dùng font Japanese, không render HTML từ dữ liệu. Đây chưa phải tương tác đọc/tra nhanh của Learner ở KOT-12.

## Tokens

| Nhóm | Quy ước |
| --- | --- |
| Nền | paper #fffaf4, surface #fff, surface-warm #fffcf6, tint #edf7f4 |
| Chữ | ink #20334d, muted #536576 |
| Thao tác | coral #c64d3d; teal #155e59 |
| Trang trí | coral-bright #ff7960, teal-bright #13b5aa, yellow #ffc44c |
| Error/warning | error #a43028 + error-surface; warning #715030 + warning-surface |
| Font | Nunito Variable tự host; Nhật ngữ Yu Gothic UI/Meiryo/system fallback |
| Type | xs 12px, sm 14px, base 16px, lg 18px; heading fluid clamp theo màn hình |
| Spacing | 4, 8, 12, 16, 24, 32, 48, 64px; dùng --space-1 đến --space-8 |
| Radius | 8px nhỏ, 12px control, 20px panel, 32px scene |
| Target | controls 48px; thao tác gọn ít nhất 44px |
| Motion | phản hồi control 150ms; gió 6.8s với transform/opacity |

Bright colors dùng cho minh họa; chữ/nút dùng tone đậm để dễ đọc. SVG minh họa có palette riêng trong cảnh, không ép màu da/lông/cây thành semantic error/warning. Heading, thông tin lỗi và dữ liệu dài phải wrap; field không dùng placeholder thay label.

## Cách dùng

```tsx
import { Button } from './shared/ui/Button'
import { Input, PasswordInput } from './shared/ui/Input'
import { Feedback, LoadingState, EmptyState } from './shared/ui/Feedback'

<Button variant="primary" type="submit" busy={saving}>
  {saving ? 'Đang lưu…' : 'Lưu thay đổi'}
</Button>
<Input id="email" name="email" label="Email" type="email" icon="email"
  autoComplete="username" required error={errors.email} />
<PasswordInput id="password" name="password" label="Mật khẩu"
  autoComplete="current-password" required error={errors.password}
  hint="Dùng mật khẩu bạn đã tạo với Kotoba." />
<Feedback kind="error">Chưa lưu được. Hãy kiểm tra rồi thử lại.</Feedback>
<LoadingState>Đang tải tài khoản…</LoadingState>
<EmptyState title="Chưa có kết quả" action={<Button onClick={reload}>Tải lại</Button>}>
  Thử tìm bằng tên hoặc email khác.
</EmptyState>
```

Button mặc định type=button/variant=quiet, busy vô hiệu thao tác và có aria-busy; variant custom cho nút Google. Link điều hướng vẫn dùng Link/NavLink hoặc anchor, không dùng Button giả link. Feedback info là role=status, error là role=alert; error summary có thể nhận ref và focusable. Không lặp cùng một câu ở cả live-region cha và con.

Input dùng chung label, icon email/user/lock, hint và error; tự nối aria-describedby theo id-help/id-error, giữ native name/ref/validation/autocomplete và FormData. PasswordInput quản lý hiện/ẩn riêng, nút mắt có aria-pressed/aria-controls và mặc định type=button. Các input không dùng state cho từng ký tự. Button busy có vòng chờ trang trí aria-hidden; chữ vẫn mô tả thao tác, tôn trọng reduced motion. Form đăng nhập/đăng ký dùng các component này; nút và field bị khóa khi đang gửi để tránh gửi lặp.

Motion theo Sakura UI 0.2.0: input spring khi focus, bụi mực khi gõ, rung/ドキッ khi mới có lỗi; Button `effects` bật squash/burst/ドン hoặc カチッ (Google và submit). Nút mắt không bật burst. FxProvider tại main quản lý canvas trang trí; reduced motion tắt cả canvas và spring, kể cả khi đổi cài đặt lúc đang mở trang. Dùng Motion 15.0.1 và source MIT trong `src/shared/ui/sakura`, không thêm Tailwind hoặc thay theme. Chi tiết nguồn và các điều chỉnh ở README cùng thư mục.

Bụi mực theo vị trí ký tự đang sửa, không neo vào cuối ô: đo font/padding, trừ scrollLeft và tính scale khi focus; mỗi input event có hạt, không throttle 70ms. Native email không có selectionStart nên suy ra vùng thay đổi từ giá trị trước/sau; text/password dùng caret native. Mật khẩu đang ẩn được đo bằng dấu che, particle engine chỉ nhận tọa độ.

## Layout và navigation

- Learner/Moderator: Góc học tập và Tài khoản; KOT-12 dẫn tới course → map/list lesson → reader. Admin/Moderator có Biên soạn nội dung theo permission từ KOT-10/11.
- Admin/users.manage: thêm Quản lý tài khoản; vùng Admin có nav phụ riêng. FE visibility không thay policy backend.
- Từ 800px trở xuống: menu disclosure trong luồng trang, aria-expanded/aria-controls, Enter/Space mở, Escape đóng và trả focus về nút. Đăng xuất nằm trong menu mobile, tránh header tràn ở 320px. Đổi route remount nav về trạng thái đóng.
- Admin sidebar thu thành vùng link ngang/wrap từ 1000px trở xuống. Bảng được cuộn ngang trong region focus được, có tên và hướng dẫn; toàn trang không tràn ngang.
- Skip link tới main; đổi route trong SPA chuyển focus đến main. Không dùng sticky overlay che field/focus.
- Dialog quản trị dùng HTML dialog, focus vòng Tab/Shift+Tab qua controls, Escape đóng khi không busy và trả focus về nút mở. Nền giữ inert theo native dialog.

## Trạng thái và accessibility

Form giữ input khi lỗi, label/description/error ID rõ ràng, password toggle có tên và aria-pressed. Loading có text, empty giải thích việc thực tế chưa có dữ liệu, lỗi có hành động thử lại/reload phù hợp; không thêm số liệu giả. Disabled button dùng cursor không khả dụng, busy dùng cursor chờ.

`prefers-reduced-motion` dừng animation/transition; nút gió vẫn thuộc cảnh login. Tôn trọng zoom, font mặc định 16px, focus outline visible. Cảnh và icon trang trí aria-hidden hoặc alt rỗng; wordmark có tên link. Không có âm thanh autoplay.

Bộ `tests/foundation` chạy với dữ liệu/API **mô phỏng**, không kết nối database. Axe quét WCAG 2 A/AA, 2.1 AA và 2.2 AA trên các trạng thái đã kiểm; không coi đó là chứng nhận đầy đủ WCAG. Có kiểm bàn phím/focus/overflow/modal thực tế ngoài axe. Bốn luồng Chrome HTTPS với backend/PostgreSQL thật vẫn do xUnit chạy riêng. Xem [CI và lệnh kiểm tra](../ci.md).

Đã áp dụng frontend-design, ui-ux-pro-max, web-design-guidelines và vercel-react-best-practices: giữ theme được duyệt, tra hướng dẫn focus không bị che, semantic HTML, reduced motion, cleanup listener/timer, shared styles/brand, không chia JWT vào UI và không thêm fetch waterfall để dựng layout.


## Reader và bản đồ lesson — KOT-12

Route learner lazy-loaded trong `src/features/lessons`, giữ theme/Shiba hiện có. Bản đồ HTML links trên SVG/CSS trạm nổi có lựa chọn danh sách, lấy đúng lesson Published và mở tự do. Không suy tiến độ từ thứ tự bài; KOT-17 nối dữ liệu cá nhân thật.

Reader có tab Từ vựng/Ngữ pháp, tìm từ, ruby Nhật bật/tắt và bản dịch Việt. Từ gắn trong câu dùng button tối thiểu 44px, focus-visible; native dialog fetch lại quyền, có Đóng/Escape/trap Tab/trả focus và chi tiết/ví dụ tại chỗ. Annotation sai/thiếu giữ câu gốc; lỗi lookup không dùng dữ liệu cached thay phản hồi mới. Tab hỗ trợ mũi tên/Home/End; URL giữ tab/query/furigana.

Đã kiểm 320/375/768/1440px, axe, overflow và keyboard trong 37 UI cases mô phỏng. Chrome HTTPS/API/PostgreSQL thật kiểm lesson 1 trong test DB; không publish dev. Xem [KOT-12](../lesson-learning-ui.md).


## Góc học tập Playful — sửa theo phản hồi ngày 2026-12-10

Learner/account dùng MemberNavigation thành side rail trên 800px, mobile giữ menu disclosure. Admin tiếp tục layout thao tác hiện có. Navigation active dùng aria-current, link thật cho Góc học tập/Bài học/Tài khoản và vùng biên soạn theo permission; mục tương lai là text disabled có Sắp có. Sidebar cuộn độc lập nếu chiều cao thấp, không che vùng main/focus.

StudyScene (SVG) + Shiba WebP tạo cảnh phía phải hero; source text/control là HTML. Preview chọn bài Published đầu tiên của course đầu tiên, không coi đó là bài đang học hoặc gợi ý cá nhân. Dùng hook đọc hiện có, bỏ phản hồi cũ khi context đổi; unavailable/error không hiển thị snapshot cũ. Hai request phụ thuộc metadata → content chỉ để preview homepage, không thêm API/schema hoặc cache riêng.

Motion CSS chỉ transform/opacity, finite và theo thao tác; setting data-motion theo người dùng và useReducedMotion. Có kiểm thực tế animation khi bật, không animation khi tắt/reduce, menu Escape trả focus, hero không cuộn/cắt sau focus. Theme sửa không đồng nghĩa các tính năng tương lai đã hoàn thành. Xem [hướng đã chọn và điều chỉnh](theme.md).


Theo phản hồi wide-screen: learner shell width 100%, không max-width/auto margin hai bên. AccountDropdown dùng native details/summary + link/button, có đóng ngoài/Escape/focus-out, không giả role menu/select cho điều hướng. Avatar/tên + chevron ở toolbar trên cùng; sidebar không lặp account/logout/profile. MotionToggle lấy context MemberLayout qua LearningBoundary/Outlet, chỉ icon 44px trong hero với aria-label/title/pressed, không còn nút text ở toolbar. Kiểm 1920px và mobile, kích thước shell bám viewport, dropdown keyboard/outside/logout, motion/fallback còn nguyên.


## Admin/Moderator workspace — 2026-12-10

Theo yêu cầu sửa UI/UX khu quản trị, mọi route member nay dùng cùng shell full-width/sidebar/dropdown tài khoản. Route `/admin/*` dùng biến thể editorial, nền sage/paper nhẹ và trạng thái/toolbar đậm rõ; không còn hai cụm navigation chồng nhau hoặc Moderator bị thiếu sidebar. Điều hướng Quản lý tài khoản chỉ có khi Admin/users.manage; mục Khóa học/bài học và Thư viện từ theo content.draft.write. Vai trò ở toolbar phản ánh quyền hiện có, không phải bộ chọn nâng quyền.

Curriculum/library có breadcrumb riêng, heading + CTA tạo, search/reload trong cùng toolbar, total từ API, thẻ nội dung và badge Draft/Published có chữ. Không thêm thống kê tổng Published giả, filter không có backend hoặc workflow duyệt Moderator mới. Library dạng hai cột khi rộng/một cột khi hẹp. Lesson editor có trạng thái và số từ/grammar thực, link nhảy giữa hai mục; các nút sửa vẫn theo editable/blocked như trước.

Form metadata/từ/grammar/annotation có bề mặt phân đoạn rõ, ruby preview, title và footer Đóng/Lưu sticky trong dialog để form dài dùng được trên mobile; scroll-padding giữ focus ngoài vùng bị che. Giữ native dialog, Escape/focus restore và logic busy/stale/uncertain không retry mutation. Không thay request/response, validation, quyền API hoặc schema. Người dùng tiếp tục sửa dữ liệu thật qua API hiện có.

Các component: MemberLayout, MemberNavigation, editorial-shell.css; pages CurriculumAdminPage/VocabularyAdminPage/LessonContentAdminPage và dialogs ContentEditor/MutationDialog. Hướng FE theo bốn skill đã chốt; đã review bằng ảnh desktop/mobile, axe và checks bàn phím ngoài axe. Chi tiết checks cuối buổi ghi tại progress.md.
