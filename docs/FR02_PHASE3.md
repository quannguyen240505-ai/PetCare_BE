# FR02 Phase 3 — Giấy tờ và tiêm phòng

## Contract

Mọi route bên dưới có tiền tố `/api/pets/{petId}` và chỉ cho phép Customer sở hữu hồ sơ đang hoạt động. Truy cập chéo chủ hoặc hồ sơ đã xóa trả 404. STAFF và các role nội bộ nhận 403. Các route JSON trả `ApiResponse<T>`.

| Method | Route | Dữ liệu |
| --- | --- | --- |
| GET | `/documents` | Danh sách metadata, cập nhật mới nhất theo ngày tải lên |
| POST | `/documents` | Multipart `file`, `title`, `kind`, tùy chọn `vaccinationId`. Trả 201 |
| PUT | `/documents/{id}` | JSON `title`, `kind`, tùy chọn `vaccinationId` |
| GET | `/documents/{id}/content` | Tệp dưới dạng attachment, no-store, nosniff |
| PUT | `/documents/{id}/content` | Multipart `file` thay nội dung, giữ metadata nghiệp vụ |
| DELETE | `/documents/{id}` | Xóa metadata và nội dung cùng giao dịch |
| GET | `/vaccinations` | Lịch sử tiêm theo ngày tiêm giảm dần |
| POST | `/vaccinations` | JSON `vaccineName`, `administeredOn`, tùy chọn `nextDueOn`, `provider`, `notes`. Trả 201 |
| PUT, DELETE | `/vaccinations/{id}` | PUT dùng cùng schema POST. DELETE hủy liên kết với giấy chứng nhận, giữ tài liệu |

Mỗi PUT và DELETE gửi `X-Record-Version` bằng `version` nhận từ API. Thiếu phiên bản trả 400 `PET_RECORD_VERSION_REQUIRED`. Bản cũ hoặc ghi đồng thời trả 409 `PET_RECORD_CHANGED`. Tải lại trước khi thử lại. Ngày là `yyyy-MM-dd`, ngày tiêm tính theo giờ Việt Nam và ngày nhắc lại phải sau ngày tiêm. Vaccine là thông tin khách cung cấp, không tự động xác nhận điều kiện tiếp nhận.

`kind` nhận `VaccinationCertificate`, `HealthRecord` hoặc `Other`. Chỉ chứng nhận tiêm phòng được liên kết với một lần tiêm thuộc cùng thú cưng. Mỗi thú cưng tối đa 12 tài liệu và 100 lần tiêm. Giới hạn từng tệp là 5 MiB và tối đa hai lượt truyền đồng thời mỗi tiến trình.

## Lưu trữ và vòng đời

Migration `AddPetDocumentsAndVaccinations` thêm `PetDocuments`, `PetDocumentContents` và `PetVaccinations`. Các bảng hiện tại và trường `VaccinationNotes`, `DocumentUrl`, `PhotoStorageId` tiếp tục hoạt động. GUID của tài liệu là tên định danh lưu trữ do server sinh. Nội dung ở cột `varbinary(max)` riêng, ngoài webroot và chỉ tải qua API xác thực. SQL lưu bytes cùng transaction với metadata để tránh tệp mồ côi khi lỗi hoặc restart. Xóa tài liệu xóa nội dung. Xóa mềm thú cưng giữ tài liệu và tiêm phòng cho mục đích lưu trữ, đồng thời chặn toàn bộ route đọc và ghi. Cần thống nhất thời hạn lưu và thủ tục xóa vĩnh viễn trước production.

Backend xác minh định dạng và cấu trúc cơ bản của PDF. Ảnh được giải mã có giới hạn pixel, chỉ một khung hình, rồi mã hóa lại thành WebP. Tên file bị giới hạn, loại bỏ trường hợp traversal, ký tự điều khiển và định dạng Unicode ẩn bằng cách từ chối upload. PDF chỉ được tải như tệp đính kèm. Chưa có quét mã độc hoặc xác minh nội dung y tế của tài liệu. Android dùng bộ chọn tệp hệ thống để xuất bản sao cho người dùng, không truyền JWT cho provider. Bản sao người dùng đã xuất được quản lý bởi provider đã chọn.

SQL Express QA dùng các file dữ liệu có sẵn trên ổ C. Runtime QA, file tạm, APK và minh chứng nằm trên ổ F. Xem dung lượng SQL và chính sách sao lưu trước khi mở rộng quy mô.

## Phase 4

Phase 4 bị chặn vì `dev` và schema QA chưa có quan hệ đơn dịch vụ/phân công nhân viên. Tích hợp khi có khóa từ phân công sang đơn hoặc hạng mục, khóa thú cưng, STAFF được giao, trạng thái hiệu lực/thu hồi và danh mục trường hoặc tài liệu được quyền đọc. Khi đó thực hiện truy vấn quyền ngay trong từng lệnh đọc, kiểm tra soft delete, từ chối theo mặc định và kiểm thử thu hồi giữa hai request. Nhánh giữ chỗ bắt đầu từ Phase 2, cần đổi base sang Phase 3 đã được review trước khi thêm code.
