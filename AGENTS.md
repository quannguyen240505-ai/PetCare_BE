# PetCare Backend

- Đọc README và SRS trước khi thêm nghiệp vụ. Đối chiếu role với SRS, giữ Admin, Manager, Staff và Customer. Backend chịu trách nhiệm kiểm tra quyền và ownership.
- Giữ Modular Monolith theo Controller → Service → Repository → PetCareDbContext. Dùng DTO và `ApiResponse<T>`, dùng `AppException` cho lỗi nghiệp vụ 4xx và handler tập trung cho ngoại lệ.
- Dùng EF Fluent API, GUID và UTC. Giữ thao tác tài khoản đặc quyền và audit trong cùng lượt lưu. Dùng `TokenVersion` để vô hiệu hóa phiên khi đổi mật khẩu hoặc trạng thái tài khoản.
- Dùng ASP.NET Core Identity `IPasswordHasher<User>`. Audit chỉ lưu dữ liệu cần truy vết, tránh mật khẩu, hash, mã xác minh, token và secrets. Cấu hình email và connection qua User Secrets hoặc môi trường.
- Chỉ trưởng nhóm quản lý migration. Trao đổi trước khi tạo migration, chạy cập nhật DB hoặc seed.
- Dùng khóa hàng tài khoản qua repository khi cấp hoặc dùng mã email. Giữ phản hồi Forgot Password đồng nhất và xác minh Google ID token bằng SDK, với audience từ cấu hình.
- OTP đi qua AccountService và AccountToken. Dùng `AccountOtp:HmacKey` riêng trong User Secrets hoặc biến môi trường, đối chiếu HMAC hằng thời gian, giữ giới hạn theo tài khoản và mục đích trong transaction. Cấu hình timeout qua `AccountEmail:TimeoutSeconds`.
- Giữ phản hồi 202 của Forgot Password trung tính khi đã tiếp nhận. Log SMTP chỉ ghi loại lỗi và status phù hợp. Kiểm tra chính sách chuyển đổi token và giới hạn OTP trong README khi đổi contract.
- Viết tests cho quyền, đầu vào, hành vi phiên và audit. Test host dùng cấu hình độc lập và không gọi SQL Server hay SMTP thật.
- Phát triển từ `dev` trên `feature/*` và chạy `dotnet build PetCare.sln`, `dotnet test PetCare.sln`. Chỉ commit, push và mở PR khi người dùng yêu cầu.
