# Kotoba — API dùng Controllers

Ngày 2026-12-09, người dùng yêu cầu chuyển từ Minimal API sang **ASP.NET Core Controllers**. Đây là refactor lớp HTTP, không đổi REST contract, nghiệp vụ, schema, dữ liệu hoặc frontend.

## Luồng hiện tại

```text
React → HTTP routing/auth middleware → Controller → Application use case/interface
                                                   → Infrastructure → PostgreSQL
```

`Program.cs` đăng ký `AddKotobaControllers()` rồi `MapControllers()`. Không còn MapGet/MapPost/MapGroup hoặc IEndpointFilter trong source API. Root `/` cũng qua Controller, giữ text response hiện có.

| Controller | Route và trách nhiệm |
| --- | --- |
| AuthController | /api/auth/register, login, refresh, logout, me; map result thành status/JSON/cookie |
| GoogleAuthController | /api/auth/google/start, link/start, callback; challenge/complete/redirect Google |
| AdminUsersController | /api/admin/users và /{id}/roles, /{id}/status; quyền Admin và policy tương ứng |
| RootController | GET /; kiểm tra API đang phục vụ như trước |

`/signin-google` vẫn do authentication middleware xử lý protocol, PKCE/correlation/state; không đổi Google redirect URI. Không tạo endpoint Controller khác để tự xử lý code/state thay middleware.

Controller kế thừa ControllerBase, dùng [ApiController], [Route], [HttpGet]/[HttpPost], [Authorize]/[AllowAnonymous], constructor injection và IActionResult. Controller map HTTP; password hashing, Google identity/link, transactions, rotation/replay, account updates và bảo vệ Admin cuối vẫn nằm ở implementation hiện có.

## Validation và lỗi

MVC có automatic model-state 400. Kotoba cấu hình phản hồi binding bằng `invalid_request` + traceId, không trả lỗi formatter hoặc input. Body JSON sai kiểu/malformed/rỗng/null vẫn 400; media type không hỗ trợ vẫn 415; giới hạn Kestrel vẫn 413.

**Validation nghiệp vụ nằm trong Application**, như trước: normalize email/displayName rồi DataAnnotations, không trim password. `ControllerConfiguration` bỏ semantic model-validator providers của MVC và implicit Required để tránh validation hai lần/trước normalize. Model binding vẫn chạy và [ApiController] vẫn chặn lỗi binding tự động. Khi thêm use case mới, phải gọi validator ở Application; không giả định chỉ đặt DataAnnotations trên DTO là đủ trong cấu hình project này.

`ApiProblemResults` dùng MVC ProblemDetailsFactory, giữ code/traceId và errors của validation. Semantic validation vẫn `validation_failed`, lỗi credential vẫn `auth.invalid_credentials`, stale/account conflict vẫn mã cũ. Client-error mapping mặc định được tắt để không thay đổi các body/status trước đó; empty 415 đi qua middleware ProblemDetails hiện có. Exception handler vẫn không log input/exception message/password/token.

## Phân quyền và phiên

- SessionRequestFilter chuyển sang **IAsyncActionFilter** và được áp bằng ServiceFilter cho đúng POST mutations. HTTPS và exact Origin không thay đổi. Authorization middleware chạy trước action binding/filter; binding lỗi bị chặn trước filter như trước.
- AdminUsersController có [Authorize(Roles="Admin")] ở lớp, policy users.manage/roles.manage ở từng action. Không đặt [AllowAnonymous] trên cả AuthController rồi mong [Authorize] trên Me ghi đè; mỗi action khai báo đúng quyền của mình.
- RefreshCookie là helper chung cho AuthController/GoogleAuthController: cùng tên __Host-kotoba-refresh, HttpOnly/Secure/Strict/Path=/ và không Domain. Không serialize raw refresh vào JSON.
- GET /me vẫn lấy sub từ JWT đã kiểm, bỏ qua userId client. JWT chỉ ở memory FE; role/stamp/family enforcement vẫn qua validator/backend.

## Kiểm chứng

Bộ HTTP hiện có được chạy qua Controller, không gọi action trực tiếp để giả lập đã kiểm pipeline. Thêm ControllerBindingTests cho JSON root/property sai kiểu không leak formatter/input và cho padded email/displayName được normalize trước semantic validation. Full Release đạt **26 unit + 152 integration passed**, 0 failed/0 skipped, gồm 4 Chrome HTTPS cookie/Google provider giả/auth đa tab/admin. Collection Postman local chạy lại đạt 3 requests/6 assertions, không report events. Root text và API/UI HTTPS đều kiểm 200. Không yêu cầu đổi frontend endpoint hoặc Google client configuration.

Nguồn đối chiếu: [Microsoft — API error handling](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling-api?view=aspnetcore-10.0).
