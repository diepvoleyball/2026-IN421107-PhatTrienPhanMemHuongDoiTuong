# Ch04 — EF Core, PostgreSQL và Full API: EduHub

Bài tập Ch04, đánh giá theo HĐ1.3 (Bài tập chương).
CLO liên quan: CLO1, CLO2, CLO4 (và CLO5, CLO7 qua quy trình Pull Request và tự nghiên cứu).

- Sinh viên: <Họ và tên> — MSSV: 0024418477
- Nhánh làm bài: `feature/ch04-0024418477`

## Cấu trúc dự án

```
EduHub.Domain          Entity (Member, Club, Event, Registration), interface repository, IUnitOfWork
EduHub.Application     Service/Handler, DTO, phân trang, exception nghiệp vụ, IEventReportQuery
EduHub.Infrastructure  EduHubDbContext (Fluent API, seeding), repository EF Core, EfUnitOfWork,
                       DapperEventReportQuery, Migrations
EduHub.API             Controller, Requests (validation), GlobalExceptionHandler, Serilog
EduHub.Tests           xUnit + Moq
```

## Cách chạy

```bash
docker compose up -d        # PostgreSQL 16 (dùng DB_PORT=5433 nếu cổng 5432 đã bị chiếm)
dotnet build
dotnet test
dotnet run --project EduHub.API --urls http://localhost:5000
```

Swagger: http://localhost:5000/swagger

- Ở môi trường Development, API tự chạy migration `Init` và seed dữ liệu mẫu khi khởi động
  (cấu hình `Database:AutoMigrate`).
- Connection string nằm trong `appsettings.Development.json`, hoặc đặt bằng biến môi trường
  `ConnectionStrings__DefaultConnection`.
- Tạo lại migration (nếu cần):
  `dotnet ef migrations add Init --project EduHub.Infrastructure --startup-project EduHub.API`
  (cài công cụ bằng `dotnet tool install --global dotnet-ef`).
- Lưu ý: hãy dừng API (`Ctrl + C`) trước khi chạy `dotnet build` hoặc `dotnet test`, nếu không
  file `.dll` bị khóa và build sẽ lỗi.

## Các nhiệm vụ đã hoàn thành

| Nhiệm vụ | Nội dung | Nơi thực hiện |
|---|---|---|
| 1. EF Core, PostgreSQL, migration, seeding | Fluent API, `SeedAsync`, `AddDbContext`, tự động migrate, migration `Init` | `EduHubDbContext.cs`, `Program.cs` |
| 2. Repository và Unit of Work | `EfUnitOfWork`, các hàm truy vấn của repository, đăng ký DI | `Repositories/*.cs` |
| 3. CRUD, DTO, validation, phân trang | `SearchAsync` (filter, order, skip/take), `EventService`, `ClubService`, `GetEventsQueryHandler`, validation trong `Requests.cs` | `EduHub.Application`, `Requests.cs` |
| 4. Registration API | Đăng ký, hủy đăng ký, danh sách đăng ký, test Moq | `RegisterForEventCommand.cs`, `RegistrationQueries.cs`, `EfRegistrationRepository.cs`, `EduHub.Tests` |
| 5. Dapper cho báo cáo | Câu SQL (JOIN, LEFT JOIN, GROUP BY, HAVING) và `QueryAsync` | `DapperEventReportQuery.cs` |
| 6. ProblemDetails và Serilog | `GlobalExceptionHandler`, `AddProblemDetails`, cấu hình Serilog, log có cấu trúc | `GlobalExceptionHandler.cs`, `Program.cs`, `appsettings.json` |

## Cách kiểm tra nhanh trên Swagger

| Thao tác | Kết quả mong đợi |
|---|---|
| `GET /api/events/{id}` với id không tồn tại | 404, `application/problem+json`, có `traceId` |
| Đăng ký cùng một thành viên hai lần vào một sự kiện | 409 |
| Đăng ký khi sự kiện đã đạt giới hạn (sự kiện sức chứa 2) | 400 |
| `GET /api/reports/events?minRegistered=0` | 200, có cả sự kiện chưa ai đăng ký (`registered = 0`) |

Mọi lỗi 4xx/5xx đều trả `application/problem+json` (RFC 9457). Lỗi nghiệp vụ được ghi log mức
Warning, lỗi bất ngờ (500) ghi mức Error kèm stack trace và không lộ chi tiết nội bộ ra ngoài
khi không ở môi trường Development.

## Ghi chú thiết kế

### 1. Vì sao dự án có `IEventRepository` nhưng không tạo `IMemberRepository` hay generic `IRepository<T>`?

Mỗi repository tương ứng với một aggregate có truy vấn riêng (tìm kiếm, đếm, kiểm tra tồn
tại, lọc theo câu lạc bộ). Lớp Application chỉ phụ thuộc vào interface nên có thể test bằng
Moq mà không cần EF Core hay cơ sở dữ liệu.

`Member` trong bài này chỉ được đọc để kiểm tra thành viên có tồn tại khi đăng ký, và việc đó
đã nằm trong `IRegistrationRepository`, nên tạo thêm `IMemberRepository` chỉ làm tăng số lượng
file mà không thêm giá trị. Còn `IRepository<T>` tổng quát thực chất chỉ bọc lại `DbSet<T>`
(Add, Remove, Find), không bổ sung logic gì, lại che mất các truy vấn đặc thù của từng
aggregate, nên dự án không dùng.

### 2. `IUnitOfWork` có cần thiết không khi `DbContext` đã là Unit of Work?

- **Lý do giữ:** `IUnitOfWork` giúp lớp Application không phải tham chiếu EF Core và dễ mock
  khi viết test. Repository không tự lưu dữ liệu, handler gọi `SaveChangesAsync` đúng một lần
  ở cuối use case, nên mọi thay đổi của use case đó nằm trong cùng một transaction.
- **Lý do bỏ:** trong dự án này `IUnitOfWork` chỉ là lớp bọc mỏng quanh
  `DbContext.SaveChangesAsync`, không có logic riêng. Vì `DbContext` đã cài sẵn Unit of Work,
  việc thêm một tầng trừu tượng nữa chỉ làm tăng số lớp mà lợi ích không nhiều, đặc biệt ở
  dự án nhỏ.

## Quy trình nộp bài

Làm trên nhánh `feature/ch04-0024418477`, mỗi tính năng một commit theo Conventional Commits
(ví dụ `feat(reports): add Dapper event registration report`), sau đó mở Pull Request về
`main` với mô tả đủ what, why, how to test.