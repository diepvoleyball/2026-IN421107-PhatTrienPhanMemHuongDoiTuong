# Ch05 — Authentication và Security: JWT + QR Check-in (EduHub)

Bài tập Ch05, đánh giá theo HĐ1.3 (Bài tập chương). CLO liên quan: CLO2, CLO4, CLO5, CLO7.

- Sinh viên: <Họ và tên> — MSSV: 0024418477
- Nhánh làm bài: `ch05/0024418477`

## Nội dung đã làm

| Nhiệm vụ | Nội dung | Nơi thực hiện |
|---|---|---|
| 1. Argon2id | Băm mật khẩu bằng Argon2id (64 MB, 4 vòng lặp, 2 luồng, salt 16 byte), so sánh bằng `FixedTimeEquals`; thay hasher mặc định của Identity | `Argon2PasswordHasher.cs`, `Program.cs` |
| 2. JWT access + refresh | Access token (JWT, 1 giờ), refresh token (7 ngày, chỉ lưu bản băm SHA-256, xoay vòng), đăng xuất, phát hiện dùng lại token đã thu hồi | `JwtTokenService.cs`, `LoginCommand.cs`, `RefreshCommand.cs`, `AuthController.cs`, `Program.cs` |
| 3. Identity, role, claim, Policy | ASP.NET Core Identity, vai trò Admin/Member, claim `permission = qr.issue`, policy `AdminOnly` và `CanIssueQr` | `Repositories.cs`, `Policies.cs`, `ClubsController.cs`, `EventsController.cs`, `Program.cs` |
| 4. QR check-in | QR có chữ ký HMAC-SHA256, sống 15 phút; check-in kiểm tra chữ ký, hạn, sự kiện, đăng ký, trùng lặp | `QrTokenService.cs`, `CheckInService.cs` |
| 5. CORS, HTTPS, secret | CORS giới hạn origin, HSTS và chuyển hướng HTTPS ngoài Development, secret đọc từ user-secrets | `Program.cs`, `appsettings.json` |
| 6. Test | 9 test: đăng nhập, refresh token, Argon2id, QR (xUnit + Moq + đồng hồ giả) | `EduHub.Tests/` |

## Cấu trúc dự án

```
EduHub.Domain          Entity (Club, Event, Registration, CheckIn, RefreshToken), Roles, AppClaims
EduHub.Application     LoginCommandHandler, RefreshCommandHandler, CheckInService, các interface (cổng vào)
EduHub.Infrastructure  Argon2PasswordHasher, JwtTokenService, QrTokenService, Identity (AppUser, AppRole), repository, DbSeeder
EduHub.API             Controller, Policies, cấu hình JwtBearer/CORS/Rate limiting, Swagger
EduHub.Tests           xUnit + Moq, ManualClock (đồng hồ giả), InMemoryRefreshTokenStore
```

## Cách chạy

```bash
docker compose up -d postgres            # PostgreSQL 16, DB "eduhub", mật khẩu mặc định "secret"
dotnet build
dotnet user-secrets set "JwtSettings:Secret" "chuoi-ngau-nhien-it-nhat-32-ky-tu-abcdef" --project EduHub.API
dotnet test
dotnet run --project EduHub.API          # xem URL in ra console, mở /swagger
```

- Có thể thay user-secrets bằng biến môi trường `JwtSettings__Secret` (xem `.env.example`).
- **Không commit secret thật.** Nếu `JwtSettings:Secret` thiếu hoặc ngắn hơn 32 byte thì API từ chối khởi động.
- Lần chạy đầu, API tự tạo bảng (`EnsureCreated`) và seed dữ liệu mẫu.
- Nếu chạy cùng lúc với bài chương khác dùng PostgreSQL, hãy tắt container cũ (`docker compose down`) vì trùng cổng 5432 và tên database `eduhub`.
- Dừng API (`Ctrl + C`) trước khi chạy `dotnet build` hoặc `dotnet test`, nếu không file `.dll` bị khóa.

## Tài khoản demo

| Email | Mật khẩu | Vai trò |
|---|---|---|
| `admin@eduhub.local` | `Admin@123` | Admin |
| `member@eduhub.local` | `Member@123` | Member |
| `organizer@eduhub.local` | `Organizer@123` | Member có claim `permission = qr.issue` |

Trên Swagger: gọi `POST /api/auth/login`, copy `accessToken`, bấm nút **Authorize** rồi dán token (không cần gõ chữ `Bearer`).

## Endpoint

| Method | URL | Quyền |
|---|---|---|
| POST | `/api/auth/register` | Công khai. Identity kiểm tra mật khẩu (yếu hoặc trùng email: 400) |
| POST | `/api/auth/login` | Công khai. Trả `{accessToken, refreshToken, expiresIn, tokenType}` |
| POST | `/api/auth/refresh` | Cần refresh token. Trả cặp token mới, token cũ bị thu hồi |
| POST | `/api/auth/logout` | Thu hồi refresh token (204) |
| GET | `/api/auth/me` | Đăng nhập. Trả các claim trong access token |
| GET | `/api/clubs`, `/api/events` | Đăng nhập (thiếu token: 401) |
| POST, DELETE | `/api/clubs`, DELETE `/api/events/{id}` | Policy `AdminOnly` (Member: 403) |
| POST | `/api/events/{id}/register` | Đăng nhập |
| POST | `/api/events/{id}/generate-qr` | Policy `CanIssueQr` (Admin hoặc claim `qr.issue`). Trả `{qrPayload, expiresAt}` |
| POST | `/api/events/{id}/checkin` | Đăng nhập. Body `{"qrPayload":"..."}` |

Mã trả về của check-in: 200 thành công, 400 QR sai hoặc hết hạn hoặc của sự kiện khác, 403 chưa đăng ký, 404 không có sự kiện, 409 đã check-in.

## Cách kiểm tra nhanh trên Swagger

| Thao tác | Kết quả mong đợi |
|---|---|
| `GET /api/clubs` khi chưa Authorize | 401 |
| Đăng nhập sai mật khẩu | 401 |
| Member `DELETE /api/clubs/{id}` | 403 |
| Member `POST /api/events/{id}/generate-qr` | 403 |
| Organizer `generate-qr` | 200, có `qrPayload` và `expiresAt` |
| Member `checkin` khi chưa đăng ký | 403 |
| Member `register` rồi `checkin` với QR hợp lệ | 200 |
| `checkin` lần 2 | 409 |
| `checkin` với `{"qrPayload":"abc.def"}` | 400 |
| `refresh` rồi dùng lại refresh token cũ | 401 |
| `register` với mật khẩu `123` | 400 |

## Quyết định thiết kế và bảo mật

- **Argon2id:** thuật toán băm mật khẩu được OWASP khuyến nghị. Nó tốn bộ nhớ (64 MB) nên kẻ tấn công khó dò mật khẩu hàng loạt. Mỗi mật khẩu có salt ngẫu nhiên riêng, nên cùng một mật khẩu băm ra hai chuỗi khác nhau. Việc so sánh dùng `CryptographicOperations.FixedTimeEquals` để chống timing attack.
- **Thông báo đăng nhập thống nhất:** email không tồn tại và sai mật khẩu đều trả cùng một lỗi, nên kẻ tấn công không dò được email nào có trong hệ thống.
- **Refresh token:** là chuỗi ngẫu nhiên 32 byte, DB chỉ lưu bản băm SHA-256, nên lộ DB cũng không dùng được token. Mỗi lần làm mới, token cũ bị thu hồi (xoay vòng). Nếu một token đã bị thu hồi mà vẫn được đem ra dùng lại thì coi là nghi bị đánh cắp và thu hồi toàn bộ phiên của người đó, buộc đăng nhập lại.
- **JwtBearer:** đặt `MapInboundClaims = false`, `NameClaimType = "sub"`, `RoleClaimType = "role"` để giữ tên claim ngắn và kiểm tra vai trò đọc đúng claim `role`. Kiểm tra đủ Issuer, Audience, thời hạn và chữ ký, `ClockSkew = 0` nên hết hạn là 401 ngay.
- **Authorization Policy:** `AdminOnly` chỉ cho role Admin. `CanIssueQr` dùng `RequireAssertion`: Admin hoặc người có claim `permission = qr.issue` (ví dụ ban tổ chức). Nhờ vậy có thể cấp quyền tạo QR mà không phải cho làm Admin.
- **QR check-in:** payload là `base64url(json{eventId, issuedAt}) + "." + base64url(HMAC-SHA256)`, sống 15 phút. Khi kiểm tra, **chữ ký được xác minh trước** rồi mới đọc nội dung, sau đó mới xét hạn và so khớp `eventId`. Payload rác bị bắt lỗi và trả `Invalid`, không làm sập API. QR không lưu trong DB mà là token có chữ ký. Việc chống check-in trùng được kiểm tra ở tầng nghiệp vụ.
- **`TimeProvider`:** mọi chỗ cần thời gian (token, QR) đều nhận `TimeProvider`, nên test dùng được đồng hồ giả (`ManualClock`) để kiểm tra việc hết hạn mà không phải chờ.
- **CORS, HTTPS, rate limiting:** CORS chỉ cho origin trong `Cors:AllowedOrigins`, method GET/POST/DELETE, header Authorization và Content-Type (không dùng `AllowAnyOrigin`). Ngoài môi trường Development bật HSTS và chuyển hướng HTTPS. Rate limiting giới hạn 10 lần/phút/IP cho nhóm `auth` (đăng nhập, refresh, đăng ký) và 20 lần/phút cho check-in.
- **Secret:** `JwtSettings:Secret` để trống trong `appsettings.json`, giá trị thật lấy từ user-secrets hoặc biến môi trường. QR ký bằng `QrSettings:Secret` nếu có, nếu không thì dùng `JwtSettings:Secret`.
- **Refresh token trong body JSON:** vì token được trả trong body chứ không phải cookie nên không cần chống CSRF. Nếu chuyển sang cookie HttpOnly thì phải thêm `SameSite` và cơ chế chống CSRF.

## Test

```bash
dotnet test
```

| Nhóm | Test |
|---|---|
| Đăng nhập (`LoginCommandTests`) | Đăng nhập đúng trả token; sai mật khẩu ném `UnauthorizedAccessException` và không phát refresh token; Argon2id đúng/sai mật khẩu và salt ngẫu nhiên |
| Refresh token (`RefreshTokenTests`) | Đổi token hợp lệ và thu hồi token cũ; dùng lại token cũ thì thu hồi cả phiên; token hết hạn bị từ chối |
| QR (`QrTokenServiceTests`) | QR mới hợp lệ và trả đúng `eventId`; sau 15 phút thì hết hạn; ghép nội dung với chữ ký của QR khác thì không hợp lệ |

## Quy ước nộp bài

Nhánh `ch05/0024418477`, commit theo Conventional Commits viết bằng tiếng Anh, mở Pull Request về `main` và tag giảng viên.