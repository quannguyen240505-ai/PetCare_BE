# PetCare Backend

Backend REST API cho **PetCare** — ứng dụng di động hỗ trợ quản lý dịch vụ chăm sóc và lưu trú thú cưng.

Dự án được thực hiện bởi nhóm sinh viên **CNPM46E — Trường Đại học Quy Nhơn**.

## 1. Công nghệ sử dụng

| Thành phần | Công nghệ |
|---|---|
| Backend | ASP.NET Core Web API (.NET 10) |
| Ngôn ngữ | C# 14 |
| ORM | Entity Framework Core 10 |
| Database | SQL Server Express |
| Authentication | JWT Bearer |
| Password Hashing | ASP.NET Core Identity PasswordHasher |
| API Documentation | OpenAPI + Swagger UI |
| Testing | xUnit v3, WebApplicationFactory |
| Mobile Client | Flutter |
| AI | Python Worker (triển khai riêng theo module AI) |
| Version Control | Git, GitHub |

## 2. Kiến trúc Backend

Backend sử dụng kiến trúc **Modular Monolith**, tổ chức các thành phần theo chức năng và trách nhiệm.

Luồng xử lý nghiệp vụ cơ bản:

```text
Mobile Application (Flutter)
          |
          v
      REST API
          |
          v
      Controller
          |
          v
       Service
          |
          v
      Repository
          |
          v
    PetCareDbContext
          |
          v
     SQL Server
```

Trách nhiệm:

- **Controller:** Nhận HTTP request, gọi Service và trả response.
- **Service:** Xử lý nghiệp vụ, validation nghiệp vụ và kiểm tra quyền truy cập dữ liệu.
- **Repository:** Truy vấn và thao tác dữ liệu thông qua EF Core.
- **DbContext:** Quản lý Entity, quan hệ và kết nối Database.
- **DTO:** Định nghĩa dữ liệu đầu vào và đầu ra của API.
- **Entity:** Biểu diễn các thực thể dữ liệu.
- **Configuration:** Cấu hình ánh xạ Entity bằng Fluent API.

Nguyên tắc thiết kế: KISS, DRY, YAGNI và SOLID ở mức phù hợp. Không tạo thêm abstraction hoặc tầng kiến trúc khi chưa có nhu cầu thực tế.

## 3. Cấu trúc dự án

```text
PetCare_BE/
|
|-- src/
|   |-- PetCare.API/
|       |-- Common/
|       |-- Controllers/
|       |-- Data/
|       |   |-- Configurations/
|       |   |-- Seeders/
|       |-- DTOs/
|       |-- Entities/
|       |-- Enums/
|       |-- Exceptions/
|       |-- Extensions/
|       |-- Middlewares/
|       |-- Migrations/
|       |-- Repositories/
|       |   |-- Interfaces/
|       |   |-- Implementations/
|       |-- Services/
|       |   |-- Interfaces/
|       |   |-- Implementations/
|       |-- Settings/
|       |-- Program.cs
|       |-- appsettings.json
|
|-- tests/
|   |-- PetCare.UnitTests/
|   |-- PetCare.IntegrationTests/
|
|-- PetCare.sln
|-- global.json
|-- .gitignore
|-- README.md
```

Các thư mục có thể được bổ sung khi phát triển module nghiệp vụ mới.

## 4. Các thành phần dùng chung

Các thành viên cần sử dụng các thành phần nền tảng đã được triển khai, tránh tự tạo cơ chế xử lý trùng lặp.

### 4.1. ApiResponse — Chuẩn hóa API Response

File: `Common/ApiResponse.cs`

Tất cả API nghiệp vụ phải sử dụng định dạng response thống nhất.

`ApiResponse<T>` có các thuộc tính:

| Thuộc tính | Ý nghĩa |
|---|---|
| `Success` | Request xử lý thành công hay thất bại |
| `Message` | Thông báo kết quả |
| `Data` | Dữ liệu trả về |
| `ErrorCode` | Mã lỗi để client nhận diện |
| `Errors` | Chi tiết lỗi validation theo từng trường |
| `TraceId` | Mã theo dõi request, hỗ trợ tìm lỗi |

**Ví dụ response thành công:**

```json
{
  "success": true,
  "message": "Success",
  "data": {
    "id": "00000000-0000-0000-0000-000000000001",
    "name": "PetCare"
  },
  "errorCode": null,
  "errors": null,
  "traceId": null
}
```

Sử dụng trong Controller:

```csharp
return Ok(ApiResponse<PetResponse>.Ok(
    result,
    "Pet retrieved successfully."
));
```

Khi không cần trả dữ liệu:

```csharp
return Ok(ApiResponse<object?>.Ok(
    null,
    "Operation completed successfully."
));
```

**Ví dụ response lỗi:**

```json
{
  "success": false,
  "message": "Pet not found.",
  "data": null,
  "errorCode": "PET_NOT_FOUND",
  "errors": null,
  "traceId": "request-trace-id"
}
```

Quy ước:

- Không trả Entity trực tiếp cho Mobile.
- Không tự tạo response wrapper riêng cho từng module.
- Không trả chuỗi hoặc object tùy ý thay cho hợp đồng API thống nhất.
- Sử dụng DTO cho dữ liệu trả về.
- Giữ HTTP Status Code phù hợp với kết quả xử lý.

### 4.2. AppException — Xử lý lỗi nghiệp vụ

File: `Exceptions/AppException.cs`

Sử dụng `AppException` cho các lỗi nghiệp vụ có thể dự đoán trước.

Ví dụ:

```csharp
throw new AppException(
    "Pet not found.",
    "PET_NOT_FOUND",
    StatusCodes.Status404NotFound
);
```

`AppException` chứa:

- `Message`: Thông báo lỗi.
- `ErrorCode`: Mã lỗi nghiệp vụ.
- `StatusCode`: HTTP status từ 400 đến 499.

Các module nên đặt mã lỗi rõ nghĩa, ví dụ:

- `PET_NOT_FOUND`
- `BOOKING_NOT_FOUND`
- `INVALID_BOOKING_STATUS`

Các mã trên chỉ là ví dụ quy ước, không có nghĩa endpoint tương ứng đã được triển khai.

Không sử dụng `AppException` để che giấu lỗi hệ thống không dự kiến.

### 4.3. GlobalExceptionMiddleware — Xử lý ngoại lệ tập trung

File: `Middlewares/GlobalExceptionMiddleware.cs`

Middleware được đăng ký trong `Program.cs` để xử lý các exception phát sinh từ HTTP pipeline.

Cách hoạt động:

- Với `AppException`: trả HTTP status, message và error code đã xác định.
- Với exception không dự kiến: trả HTTP 500 và thông báo an toàn.
- Ghi log lỗi hệ thống và `TraceId`.
- Không đưa stack trace hoặc thông tin nội bộ vào response.

**Thành viên không cần viết try-catch ở mọi Controller chỉ để chuyển exception thành HTTP response.**

Chỉ sử dụng try-catch khi cần xử lý một trường hợp cụ thể, ví dụ chuyển lỗi concurrency thành lỗi nghiệp vụ phù hợp.

### 4.4. Model Validation

File: `Extensions/ApiBehaviorExtensions.cs`

Backend đã cấu hình xử lý Model Validation tập trung.

Sử dụng Data Annotations trong Request DTO:

```csharp
public sealed class CreatePetRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; init; } = string.Empty;
}
```

Khi request không hợp lệ, hệ thống tự trả HTTP 400 với:

```json
{
  "success": false,
  "message": "One or more validation errors occurred.",
  "data": null,
  "errorCode": "VALIDATION_ERROR",
  "errors": {
    "name": ["The Name field is required."]
  },
  "traceId": "request-trace-id"
}
```

Quy ước:

- Dùng Data Annotations cho các kiểm tra dữ liệu đầu vào cơ bản.
- Dùng Service để kiểm tra các điều kiện nghiệp vụ.
- Không lặp lại validation đã được nền tảng xử lý.

### 4.5. HTTP Error Responses

File: `Extensions/ApplicationBuilderExtensions.cs`

`UseApiErrorResponses()` xử lý các HTTP error chưa có response body, ví dụ:

| HTTP Status | Error Code |
|---|---|
| 400 | `BAD_REQUEST` |
| 401 | `UNAUTHORIZED` |
| 403 | `FORBIDDEN` |
| 404 | `NOT_FOUND` |
| 405 | `METHOD_NOT_ALLOWED` |
| 409 | `CONFLICT` |
| 415 | `UNSUPPORTED_MEDIA_TYPE` |
| 429 | `TOO_MANY_REQUESTS` |
| 500 | `INTERNAL_SERVER_ERROR` |
| 503 | `SERVICE_UNAVAILABLE` |

Không tự viết thêm middleware xử lý HTTP error cho từng module.

### 4.6. Authentication và Authorization

Identity Foundation đã hỗ trợ:

- Đăng nhập bằng username và password.
- Hash và xác minh mật khẩu bằng `PasswordHasher<User>`.
- JWT Bearer Authentication.
- Role-based Authorization.
- Lấy thông tin người dùng hiện tại.
- Đổi mật khẩu.
- Vô hiệu hóa token cũ bằng `TokenVersion`.
- Kiểm tra trạng thái tài khoản.
- Giới hạn truy cập khi người dùng bắt buộc đổi mật khẩu.

Các role hiện tại:

| Role | Mục đích |
|---|---|
| Admin | Quản trị hệ thống |
| Manager | Quản lý hoạt động |
| Staff | Nhân viên |
| Customer | Khách hàng |

Ví dụ bảo vệ endpoint:

```csharp
[Authorize]
```

Chỉ cho phép Admin:

```csharp
[Authorize(Roles = "Admin")]
```

Chỉ cho phép Staff hoặc Manager theo policy đã đăng ký:

```csharp
[Authorize(Policy = "StaffOrManager")]
```

Lưu ý: Policy `StaffOrManager` hiện chỉ bao gồm hai role Staff và Manager, không mặc định bao gồm Admin.

Khi xử lý dữ liệu của khách hàng, phải kiểm tra quyền sở hữu ở tầng nghiệp vụ khi cần thiết. Không tin tưởng `UserId` do client tự gửi để xác định người dùng đang đăng nhập.

Các endpoint cần đăng nhập phải sử dụng:

```text
Authorization: Bearer <access_token>
```

Không tự triển khai lại hệ thống đăng nhập hoặc JWT trong module nghiệp vụ.

### 4.7. Dependency Injection

Các thành phần sử dụng Dependency Injection của ASP.NET Core.

Các file cấu hình hiện có:

- `ServiceCollectionExtensions.cs`: Infrastructure và Database.
- `IdentityServiceCollectionExtensions.cs`: Identity, JWT, Authentication và Authorization.

Khi thêm Service hoặc Repository mới, phải đăng ký với DI.

Ví dụ:

```csharp
services.AddScoped<IPetRepository, PetRepository>();
services.AddScoped<IPetService, PetService>();
```

Đây là ví dụ đăng ký module mới; các interface/class tương ứng phải được triển khai trước khi sử dụng.

Không tự tạo DbContext hoặc Service bằng `new` trong Controller.

## 5. Quy ước Database

Backend sử dụng **EF Core Code First**.

Các quy tắc:

- Dùng một `PetCareDbContext` chung.
- Entity sử dụng GUID làm khóa chính.
- Mapping bằng `IEntityTypeConfiguration<T>`.
- Thời gian được lưu theo UTC.
- Dữ liệu tiền tệ sử dụng `decimal(18,2)` khi có trường tiền.
- Quan hệ, chỉ mục và delete behavior được cấu hình theo nhu cầu nghiệp vụ.
- Không chỉnh sửa Database Schema trực tiếp bằng SSMS.
- Không scaffold Database First.
- Không tự động chạy migration khi ứng dụng khởi động.

Các file mapping đặt trong:

`Data/Configurations/`

DbContext tự đăng ký Entity configurations trong assembly bằng `ApplyConfigurationsFromAssembly(...)`.

### Quy trình thay đổi Database

1. Tạo hoặc chỉnh sửa Entity.
2. Tạo hoặc chỉnh sửa Fluent API Configuration.
3. Kiểm tra các quan hệ và constraint.
4. Kiểm thử thay đổi.
5. Trao đổi với trưởng nhóm trước khi tạo migration.

**Migration được quản lý tập trung bởi Quân** để tránh xung đột schema khi nhiều thành viên phát triển song song.

Không tự tạo hoặc áp dụng migration vào Database chung khi chưa thống nhất.

## 6. Cài đặt môi trường phát triển

### 6.1. Công cụ cần cài

- Visual Studio hỗ trợ .NET 10 hoặc trình soạn thảo C# phù hợp.
- .NET 10 SDK, tương thích với `global.json`.
- SQL Server Express.
- Git.
- EF Core CLI Tools 10.x.

Repository hiện sử dụng SDK `10.0.401` với `rollForward: latestFeature`.

Kiểm tra:

```powershell
dotnet --version
dotnet ef --version
```

Nếu chưa có EF Core CLI Tools:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.12
```

### 6.2. Clone Repository

```powershell
git clone https://github.com/quannguyen240505-ai/PetCare_BE.git
cd PetCare_BE
git switch dev
dotnet restore PetCare.sln
```

Các thành viên làm việc từ `dev`, không phát triển trực tiếp trên `main`.

### 6.3. Cấu hình User Secrets

Project `PetCare.API` đã có `UserSecretsId`.

Cần thiết lập:

| Key | Mục đích |
|---|---|
| `ConnectionStrings:DefaultConnection` | Kết nối SQL Server |
| `JwtSettings:SecretKey` | Khóa ký JWT |
| `DevelopmentSeed:Password` | Mật khẩu tài khoản thử nghiệm |

Có thể mở **Manage User Secrets** trong Visual Studio hoặc dùng PowerShell.

Ví dụ cấu hình Database local:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost\SQLEXPRESS;Database=PetCareDB;Trusted_Connection=True;TrustServerCertificate=True;" --project .\src\PetCare.API\PetCare.API.csproj
```

JWT SecretKey phải là khóa ngẫu nhiên có ít nhất 32 byte khi mã hóa UTF-8. Mỗi thành viên có thể cấu hình khóa Development riêng.

Mật khẩu Seeder phải có tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt.

**Không commit JWT SecretKey, mật khẩu hoặc thông tin kết nối nhạy cảm lên GitHub.** Mỗi thành viên tự cấu hình User Secrets trên máy của mình.

### 6.4. Khởi tạo Database

Sau khi cấu hình Connection String và bảo đảm SQL Server Express đang hoạt động:

```powershell
dotnet ef database update --project .\src\PetCare.API\PetCare.API.csproj --startup-project .\src\PetCare.API\PetCare.API.csproj -- --environment Development
```

EF Core sẽ áp dụng các migration còn thiếu.

Migration đầu tiên: `InitialIdentity`.

Các bảng Identity hiện có:

- `Users`
- `AccountTokens`
- `AuditLogs`
- `__EFMigrationsHistory`

Không cần tạo các bảng bằng tay.

### 6.5. Chạy Backend

```powershell
dotnet run --project .\src\PetCare.API\PetCare.API.csproj --launch-profile http
```

Địa chỉ Development:

| Chức năng | URL |
|---|---|
| Swagger UI | http://localhost:5091/swagger |
| OpenAPI JSON | http://localhost:5091/openapi/v1.json |
| API Health | http://localhost:5091/api/health |
| Database Health | http://localhost:5091/api/health/database |

Swagger UI chỉ được bật trong môi trường Development.

API sử dụng prefix `/api`, hiện không có route versioning `/api/v1`.

### 6.6. Tạo tài khoản Development

Sau khi Database đã được tạo và `DevelopmentSeed:Password` đã được cấu hình:

```powershell
dotnet run --project .\src\PetCare.API\PetCare.API.csproj --launch-profile http -- --seed-development
```

Seeder tạo bốn tài khoản thử nghiệm:

| Username | Role |
|---|---|
| `admin` | Admin |
| `manager` | Manager |
| `staff` | Staff |
| `customer` | Customer |

Các tài khoản sử dụng mật khẩu test đã cấu hình trong User Secrets.

Seeder chỉ hoạt động trong Development, bỏ qua tài khoản đã tồn tại và không tự động chạy mỗi lần khởi động API.

Không sử dụng các tài khoản Development làm tài khoản production.

## 7. API hiện có

### Health

| Method | Endpoint | Chức năng |
|---|---|---|
| GET | `/api/health` | Kiểm tra API |
| GET | `/api/health/database` | Kiểm tra kết nối Database |

### Identity

| Method | Endpoint | Chức năng |
|---|---|---|
| POST | `/api/auth/login` | Đăng nhập |
| GET | `/api/users/me` | Thông tin người dùng hiện tại |
| POST | `/api/auth/change-password` | Đổi mật khẩu |

Hai endpoint `me` và `change-password` yêu cầu JWT hợp lệ.

Các chức năng như đăng ký, quên mật khẩu, xác minh email và quản lý tài khoản sẽ được bổ sung theo phạm vi SRS và kế hoạch module.

## 8. Quy ước phát triển module

Khi phát triển module mới, thành viên cần:

1. Đọc yêu cầu trong SRS chính thức.
2. Xác định nghiệp vụ và dữ liệu module.
3. Tạo DTO cho request/response.
4. Tạo Entity và Fluent API Configuration nếu cần.
5. Xây dựng Repository và Service.
6. Tạo Controller với route `/api/...`.
7. Đăng ký Dependency Injection.
8. Sử dụng `ApiResponse<T>` và `AppException` đã có.
9. Áp dụng Authentication, Authorization và kiểm tra ownership phù hợp.
10. Viết tests cho các hành vi quan trọng và kiểm tra build.

Quy ước chung:

- Không trả Entity trực tiếp từ Controller.
- Không đặt logic nghiệp vụ phức tạp trong Controller.
- Không truy vấn Database trực tiếp trong Controller của module nghiệp vụ.
- Dùng `async/await` với tác vụ bất đồng bộ.
- Truyền `CancellationToken` khi phù hợp.
- Không tạo middleware hoặc response wrapper trùng lặp.
- Không thay đổi hợp đồng API dùng chung khi chưa thống nhất.
- Không tự ý mở rộng kiến trúc.

## 9. Build và Automated Testing

Tại thư mục gốc repository:

Build Solution:

```powershell
dotnet build PetCare.sln
```

Chạy toàn bộ tests:

```powershell
dotnet test PetCare.sln --no-build
```

Lưu ý: `--no-build` chỉ sử dụng sau khi đã build thành công. Có thể bỏ tham số này để .NET tự build trước khi test.

Kiểm tra NuGet vulnerabilities:

```powershell
dotnet list PetCare.sln package --vulnerable --include-transitive
```

Các project kiểm thử:

- `PetCare.UnitTests`: Kiểm thử từng thành phần độc lập.
- `PetCare.IntegrationTests`: Kiểm thử HTTP pipeline, API, Authentication, Validation và các thành phần tích hợp.

Tại checkpoint hoàn thành Identity Foundation, Solution đã được xác nhận chạy thành công **227/227 automated tests**.

Các module mới cần bổ sung tests phù hợp; tổng số tests sẽ thay đổi trong quá trình phát triển.

## 10. Git Workflow

Repository sử dụng ba loại branch:

| Branch | Mục đích |
|---|---|
| `main` | Phiên bản ổn định |
| `dev` | Tích hợp các module |
| `feature/*` | Phát triển tính năng hoặc module |

Quy trình:

1. Cập nhật branch `dev`.
2. Tạo branch `feature/*` từ `dev`.
3. Phát triển module.
4. Build và chạy tests.
5. Commit với message rõ nghĩa.
6. Push feature branch.
7. Tạo Pull Request vào `dev`.
8. Review, kiểm tra CI và merge khi đạt.
9. Chỉ đưa `dev` vào `main` khi phiên bản tích hợp ổn định.

Ví dụ:

```powershell
git switch dev
git pull --ff-only origin dev
git switch -c feature/pet-management
```

Một số quy ước commit:

```text
feat(pet): add pet management API
fix(auth): correct authentication error
test(booking): add booking validation tests
docs: update backend README
chore: update project configuration
```

Không tự ý force push, xóa lịch sử commit hoặc merge khi chưa giải quyết các lỗi ảnh hưởng đến tích hợp.

## 11. Quy tắc bảo mật

- Không commit API key, JWT secret hoặc mật khẩu.
- Không lưu mật khẩu dưới dạng plaintext trong Database.
- Không đưa thông tin nhạy cảm vào AuditLog.
- Không trả stack trace cho client.
- Không tin tưởng dữ liệu quyền hạn do client tự cung cấp.
- Kiểm tra quyền của người dùng trước khi truy cập hoặc thay đổi dữ liệu thuộc tài khoản khác.
- Chỉ sử dụng Development Seeder trong môi trường Development.
- Không chạy migration hoặc thao tác xóa dữ liệu ngoài phạm vi được giao.

## 12. Tài liệu tham khảo và Repository

**SRS chính thức:** [PetCare SRS](https://docs.google.com/document/d/1-do7z6Rf0x11dXUZls7I_EcLACw-IQon/edit)

**Backend:** https://github.com/quannguyen240505-ai/PetCare_BE

**Mobile:** https://github.com/quannguyen240505-ai/PetCare_Mobile

Khi có khác biệt giữa tài liệu hướng dẫn và yêu cầu nghiệp vụ, lấy SRS chính thức làm căn cứ và trao đổi với trưởng nhóm trước khi thay đổi thiết kế.

---

**Ghi chú:** README mô tả nền tảng Backend hiện có và quy ước phối hợp của nhóm. Các module nghiệp vụ sẽ được bổ sung dần trong quá trình phát triển PetCare.
