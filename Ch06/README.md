# Ch06 — Testing, Docker và CI/CD: EduHub Production-Ready

[![CI Ch06](https://github.com/diepvoleyball/2026-IN421107-PhatTrienPhanMemHuongDoiTuong/actions/workflows/ch06-ci.yml/badge.svg)](https://github.com/diepvoleyball/2026-IN421107-PhatTrienPhanMemHuongDoiTuong/actions/workflows/ch06-ci.yml)

Bài tập Ch06, đánh giá theo HĐ1.3 (Bài tập chương). Mã nguồn EduHub kế thừa Ch05 (JWT, Argon2id, Identity, QR check-in) và các handler Club, Event, Registration. Ở chương này bổ sung kiểm thử, đóng gói bằng Docker và tự động hóa bằng GitHub Actions.

- Sinh viên: <Họ và tên> — MSSV: 0024418477
- Nhánh làm bài: `ch06/0024418477`

## Nội dung đã làm

| Nhiệm vụ | Nội dung | Nơi thực hiện |
|---|---|---|
| 1. Unit test | Test handler tạo CLB, tạo sự kiện, đăng ký sự kiện và entity `CheckIn` bằng xUnit + Moq + FluentAssertions; coverage từ 50% | `EduHub.Tests/Clubs`, `Events`, `Registrations` |
| 2. Integration test | Gọi API thật trong bộ nhớ bằng `WebApplicationFactory`: GET `/api/clubs` (200), POST `/api/clubs` (201), GET `/api/clubs/{id}` không tồn tại (404), cùng các ca 401 và 403 | `EduHub.Tests/Integration/ClubsApiTests.cs` |
| 3. Dockerfile | Multi-stage: SDK Alpine để build, ASP.NET Alpine để chạy | `EduHub.API/Dockerfile` |
| 4. Docker Compose | API + PostgreSQL, cấu hình đọc từ `.env`, healthcheck cho cả hai, API chờ PostgreSQL `healthy` | `docker-compose.yml` |
| 5. GitHub Actions | Job `build-test` (build, test, coverage), job `push-image` lên ghcr.io (chỉ khi push vào `main`), huy hiệu CI | `.github/workflows/ch06-ci.yml` (ở gốc repo) |

## Cấu trúc dự án

```
EduHub.Domain          Entity (Club, Event, Registration, CheckIn, RefreshToken), interface repository
EduHub.Application     Handler Club/Event/Registration, Auth và CheckIn (kế thừa Ch05)
EduHub.Infrastructure  EF Core (PostgreSQL hoặc InMemory), Identity, repository, JWT, Argon2id, QR
EduHub.API             Controller, /healthz, Swagger, Dockerfile
EduHub.Tests           Unit test (Moq) và integration test (WebApplicationFactory)
```

## Chạy test và đo coverage

```bash
dotnet test EduHub.sln --collect:"XPlat Code Coverage" --results-directory ./coverage

# Báo cáo HTML (cần cài reportgenerator một lần)
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:"./coverage/**/coverage.cobertura.xml" -targetdir:"./coverage/html" -reporttypes:Html
```

Mở `coverage/html/index.html` để xem chi tiết. Độ phủ dòng code đo được: **<điền số % của bạn>** (yêu cầu từ 50%).

- Quy ước đặt tên test: `[Method]_[Scenario]_[Expected]`.
- Unit test dùng Moq để giả repository, nên không cần cơ sở dữ liệu.
- Integration test không cần PostgreSQL: nếu không đặt connection string thì API tự dùng EF Core in-memory. Khóa JWT được truyền cho test bằng `UseSetting`. `ApiFactory` đăng nhập một lần cho cả lớp test vì `/api/auth/login` bị rate limit 10 lần/phút.

## Chạy bằng Docker

```bash
cp .env.example .env        # PowerShell: Copy-Item .env.example .env
# Sửa JwtSettings__Secret thành chuỗi ngẫu nhiên >= 32 ký tự (và đổi DB_PASSWORD nếu muốn)
docker compose up -d --build
docker compose ps           # api và postgres phải ở trạng thái healthy
curl http://localhost:8080/healthz      # PowerShell: curl.exe ...
```

- Swagger: http://localhost:8080/swagger
- Tắt hệ thống: `docker compose down` (thêm `-v` nếu muốn xóa cả dữ liệu).
- Build riêng image API: `docker build -f EduHub.API/Dockerfile -t eduhub-api .`
- File `.env` **không được commit** (đã nằm trong `.gitignore` và `.dockerignore`). Chỉ commit `.env.example`.

Tài khoản mẫu (do `DbSeeder` tạo khi khởi động):

| Email | Mật khẩu | Vai trò |
|---|---|---|
| `admin@eduhub.local` | `Admin@123` | Admin |
| `member@eduhub.local` | `Member@123` | Member |
| `organizer@eduhub.local` | `Organizer@123` | Member có claim `qr.issue` |

## Endpoint chính

| Method | Đường dẫn | Quyền |
|---|---|---|
| GET | `/healthz` | Công khai (200) |
| POST | `/api/auth/register`, `/login`, `/refresh`, `/logout` | Xem README Ch05 |
| GET | `/api/clubs`, `/api/clubs/{id}`, `/api/events` | Đăng nhập (thiếu token: 401; không có id: 404) |
| POST, DELETE | `/api/clubs`, DELETE `/api/events/{id}` | Chỉ Admin (Member: 403; tên CLB rỗng: 400) |
| POST | `/api/events/{id}/register` | Đăng nhập (409 nếu trùng hoặc hết chỗ) |
| POST | `/api/events/{id}/generate-qr`, `/checkin` | Xem README Ch05 |

## CI/CD với GitHub Actions

Workflow nằm ở `.github/workflows/ch06-ci.yml` **ở gốc repo** (GitHub chỉ đọc workflow ở thư mục này). Vì repo chứa nhiều thư mục chương nên workflow dùng `working-directory: Ch06` và chỉ chạy khi có thay đổi trong `Ch06/**`.

| Job | Khi nào chạy | Việc làm |
|---|---|---|
| `build-test` | Mỗi lần push vào `main` và mỗi Pull Request về `main` | restore, build Release, test kèm coverage, upload báo cáo coverage |
| `push-image` | Chỉ khi push vào `main` và `build-test` đã đạt | Đăng nhập ghcr.io bằng `GITHUB_TOKEN`, build và đẩy image `ghcr.io/<owner>/eduhub-api` với hai tag `latest` và mã commit |

Trên Pull Request chỉ thấy job `build-test`. Job `push-image` chạy sau khi Pull Request được merge vào `main`.

## Quyết định thiết kế

- **Multi-stage build:** giai đoạn build dùng SDK (nặng, có đủ công cụ biên dịch), giai đoạn chạy chỉ dùng runtime ASP.NET Alpine nên image nhỏ hơn nhiều, ít bề mặt tấn công hơn và không chứa mã nguồn hay SDK.
- **Cache lớp restore:** các file `.csproj` được chép và `dotnet restore` trước khi chép mã nguồn. Nhờ đó khi chỉ sửa code, Docker dùng lại lớp restore đã cache và build nhanh hơn nhiều.
- **Cấu hình từ `.env`:** mật khẩu cơ sở dữ liệu và khóa JWT không được ghi thẳng vào `docker-compose.yml` hay mã nguồn. Compose đọc chúng từ `.env` (nằm ngoài Git) nên không lộ bí mật khi đẩy code lên GitHub.
- **Healthcheck và `depends_on`:** PostgreSQL có `pg_isready`, API có healthcheck gọi `/healthz`. API chỉ khởi động khi PostgreSQL đã `healthy` (`condition: service_healthy`), tránh lỗi kết nối khi cơ sở dữ liệu chưa sẵn sàng.
- **Hai loại test:** unit test kiểm tra từng handler độc lập (giả repository bằng Moq) nên nhanh và chỉ ra chính xác lỗi ở đâu. Integration test kiểm tra cả chuỗi xác thực, phân quyền, controller và cơ sở dữ liệu in-memory, nên bắt được lỗi ghép nối mà unit test bỏ sót.
- **`push-image` chỉ chạy trên `main`:** image chỉ được đẩy khi test đã đạt (`needs: build-test`) và khi mã đã được merge vào nhánh chính. Nhờ vậy nhánh đang phát triển hay Pull Request chưa duyệt không làm "bẩn" registry.

## Quy trình nộp bài

Làm trên nhánh `ch06/0024418477`, commit theo Conventional Commits, mở Pull Request về `main` với mô tả đủ what, why, how to test.