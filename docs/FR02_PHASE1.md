# FR02 Phase 1 — hồ sơ thú cưng

## API

Tất cả endpoint dùng Bearer token và `ApiResponse<T>`. Chỉ role `Customer` được gọi.
Backend lấy `OwnerUserId` từ claim đã xác thực, không nhận owner từ body.

| Method | Path | Kết quả |
| --- | --- | --- |
| GET | `/api/pets` | Danh sách thú cưng đang hoạt động của khách hiện tại |
| GET | `/api/pets/{id}` | Chi tiết thuộc khách hiện tại |
| POST | `/api/pets` | Tạo, trả 201 và chi tiết |
| PUT | `/api/pets/{id}` | Thay thế toàn bộ các trường có thể sửa |
| DELETE | `/api/pets/{id}` | Xóa mềm, trả `data: null` |

Hồ sơ không tồn tại, đã xóa hoặc thuộc khách khác đều trả 404 `PET_NOT_FOUND`.
Hai yêu cầu ghi đồng thời lên cùng hồ sơ có thể trả 409 `PET_CHANGED` cho yêu cầu thua xung đột. Tải lại hồ sơ trước khi thử lại.
Request không hợp lệ trả 400 `VALIDATION_ERROR` hoặc `INVALID_PET`. Tài khoản nội bộ
nhận 403. Các quy tắc phiên (khóa, email chưa xác minh, bắt buộc đổi mật khẩu)
vẫn do identity foundation thực thi.

## Dữ liệu và lựa chọn Phase 1

Migration `AddPetsFr02` chỉ thêm bảng `Pets`, khóa ngoại `Users`, index theo owner,
trạng thái xóa và tên. Không áp dụng migration vào database dùng chung trong nhánh này.
Xóa mềm giữ hồ sơ cho các quan hệ với đơn dịch vụ được bổ sung sau này.

Hồ sơ nhận `Dog`, `Cat`, `Rabbit`, `Hamster`, `Bird`, `Turtle`, `Fish`, `GuineaPig`,
`Ferret` hoặc `Other`. Chỉ `Other` nhận và bắt buộc có `customSpecies` (tối đa 80 ký tự).
SRS giới hạn dịch vụ chăm sóc/lưu trú ở chó và mèo. Việc tạo hồ sơ loài khác không cấp quyền đặt dịch vụ.
Migration `ExpandPetSpeciesAndWeight` giữ nguyên mã loài cũ và tăng độ chính xác cân nặng.

API nhận ngày sinh dạng `yyyy-MM-dd` hoặc tuổi ước lượng (0–360 tháng). Khi chưa rõ
độ tuổi, gửi cả hai trường là `null`. Flutter hiển thị ngày theo `dd/MM/yyyy`.
Cân nặng 0,001–250 kg, tối đa ba số lẻ. Tên không được toàn khoảng
trắng. Ảnh và giấy tờ hiện là đường dẫn HTTPS tùy chọn; không có upload, lưu tệp
hoặc proxy tải riêng tư ở Phase 1. Thông tin tiêm phòng hiện là ghi chú trên hồ sơ,
không phải chứng nhận đủ điều kiện tiếp nhận. Không bắt buộc vaccine khi tạo hồ sơ.

**Cần review trước khi mở rộng:** thiết kế `PetVaccinations` và `Attachments`
theo tài liệu định hướng; dịch vụ upload/tải tệp có kiểm tra quyền; quyền STAFF
xem hồ sơ khi được giao đơn. Hiện chưa có schema Booking/Assignment để kiểm chứng
điều kiện được giao, nên STAFF/MANAGER không có endpoint đọc hồ sơ khách.

Flutter chỉ hiển thị lối vào trên Home của Customer. `SessionAccess` xử lý 401,
giữ lỗi của từng request và ngăn kết quả từ phiên cũ. Form dùng cùng contract
`PetWriteRequest`, hiển thị tải/rỗng/lỗi và xác nhận xóa.
