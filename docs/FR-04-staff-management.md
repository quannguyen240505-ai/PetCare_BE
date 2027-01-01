# FR-04 — Quản lý nhân viên và ca làm việc (Staff Management & Scheduling)

**Module:** Staff Management & Scheduling (FR-04 — Phase 1 Backend)  
**Người phụ trách:** Phan Văn Sáng  
**Branch phát triển:** `feature/sang/staff-management` (từ `origin/dev`)  
**Tài liệu đối chiếu:** `PetCare_SRS_Mini_v1.2.docx`, `PetCare_Thiet_ke_va_trien_khai_v1.0.docx`, `README.md`, `AGENTS.md`

---

## 1. Phân tích nghiệp vụ

FR-04 giải quyết hai năng lực cốt lõi cho vận hành cơ sở chăm sóc thú cưng (chó và mèo) theo khung giờ phục vụ `07:00–22:00` (giờ Việt Nam) và chăm sóc lưu trú qua đêm theo ca:

1. **Quản lý chuyên môn nhân viên (`StaffSkills`):**
   - Tái sử dụng tài khoản trong bảng `Users` của Identity module (`Role = Staff`); không tạo bảng tài khoản nhân viên riêng, không thay đổi luồng xác thực/JWT hiện có.
   - Hỗ trợ 7 mã kỹ năng nghiệp vụ chuẩn: `RECEPTION`, `BATHING`, `GROOMING`, `HYGIENE`, `DOG_CARE`, `CAT_CARE`, `CASHIER`.
   - `Manager` gán kỹ năng, xem danh sách kỹ năng (cả đang hiệu lực và lịch sử đã vô hiệu hóa) và vô hiệu hóa kỹ năng của nhân viên `Staff`.
   - `Staff` chỉ được xem kỹ năng của chính mình.
   - Không xóa cứng kỹ năng; vô hiệu hóa mềm (`IsActive = false`) kết hợp ghi `AuditLogs` để bảo toàn lịch sử khi kỹ năng đã được dùng trong phân công dịch vụ ở FR-08.

2. **Quản lý ca làm việc & thời gian nghỉ (`StaffSchedules`):**
   - Hỗ trợ 3 ca mặc định theo giờ Việt Nam (`Asia/Ho_Chi_Minh`, UTC+07:00):
     - `MORNING`: `07:00–15:00`
     - `AFTERNOON`: `14:00–22:00`
     - `NIGHT`: `22:00–07:00` ngày hôm sau (ca qua đêm)
   - Hỗ trợ ca tùy chỉnh (`CUSTOM`) và ngày nghỉ (`DAY_OFF`), đồng thời hỗ trợ khung nghỉ giữa ca (`BreakStartUtc`, `BreakEndUtc`) nằm chặt bên trong ca làm việc.
   - Lưu trữ toàn bộ mốc thời gian dưới dạng `datetime2` UTC, API trả đồng thời UTC và giờ địa phương `Asia/Ho_Chi_Minh` (`+07:00`) cùng cờ `isOvernight`.
   - Kiểm tra chống trùng lịch theo khoảng nửa mở `[StartTimeUtc, EndTimeUtc)` trên cùng nhân viên: ca liên tiếp (ví dụ `07:00–15:00` và `15:00–22:00`, hoặc ca đêm kết thúc `07:00` và ca sáng bắt đầu `07:00`) hợp lệ; mọi trường hợp giao nhau (một phần, bao phủ, trùng hoàn toàn, trùng qua ngày) đều bị từ chối với HTTP `409 Conflict`.
   - Hủy ca thực hiện bằng soft-cancel (`Status = CANCELLED`, lưu người hủy, thời điểm hủy, lý do hủy và `AuditLog`), vừa giải phóng khung giờ cho ca mới vừa bảo toàn lịch sử nghiệp vụ.

---

## 2. Data Model & ERD

```mermaid
erDiagram
    Users ||--o{ StaffSkills : "has skills (StaffUserId)"
    Users ||--o{ StaffSkills : "assigned by (AssignedByUserId)"
    Users ||--o{ StaffSkills : "deactivated by (DeactivatedByUserId)"
    Users ||--o{ StaffSchedules : "has schedules (StaffUserId)"
    Users ||--o{ StaffSchedules : "created by (CreatedByUserId)"
    Users ||--o{ StaffSchedules : "updated by (UpdatedByUserId)"
    Users ||--o{ StaffSchedules : "cancelled by (CancelledByUserId)"
    Users ||--o{ AuditLogs : "actor (ActorUserId)"

    Users {
        uniqueidentifier Id PK
        varchar Username UK
        nvarchar FullName
        varchar Role
        varchar Status
        int TokenVersion
    }

    StaffSkills {
        uniqueidentifier Id PK
        uniqueidentifier StaffUserId FK
        varchar SkillCode
        bit IsActive
        nvarchar Notes
        uniqueidentifier AssignedByUserId FK
        datetime2 AssignedAt
        uniqueidentifier DeactivatedByUserId FK
        datetime2 DeactivatedAt
        datetime2 CreatedAt
        datetime2 UpdatedAt
        rowversion RowVersion
    }

    StaffSchedules {
        uniqueidentifier Id PK
        uniqueidentifier StaffUserId FK
        varchar ShiftType
        varchar Status
        datetime2 StartTimeUtc
        datetime2 EndTimeUtc
        datetime2 BreakStartUtc
        datetime2 BreakEndUtc
        nvarchar Notes
        uniqueidentifier CreatedByUserId FK
        uniqueidentifier UpdatedByUserId FK
        uniqueidentifier CancelledByUserId FK
        datetime2 CancelledAt
        nvarchar CancellationReason
        datetime2 CreatedAt
        datetime2 UpdatedAt
        rowversion RowVersion
    }

    AuditLogs {
        uniqueidentifier Id PK
        uniqueidentifier ActorUserId FK
        varchar Action
        varchar EntityType
        uniqueidentifier EntityId
        nvarchar OldValues
        nvarchar NewValues
        datetime2 CreatedAt
    }
```

### 2.1. Bảng `StaffSkills`

| Cột | Kiểu SQL Server | Null | Mặc định / Ràng buộc |
|---|---|---|---|
| `Id` | `uniqueidentifier` | NO | PK `PK_StaffSkills`, client-generated GUID |
| `StaffUserId` | `uniqueidentifier` | NO | FK `Users(Id)` (`NO ACTION`) |
| `SkillCode` | `varchar(30)` | NO | `CK_StaffSkills_SkillCode` (`Latin1_General_100_BIN2`: `RECEPTION`, `BATHING`, `GROOMING`, `HYGIENE`, `DOG_CARE`, `CAT_CARE`, `CASHIER`) |
| `IsActive` | `bit` | NO | Default `1`, sentinel `true` |
| `Notes` | `nvarchar(500)` | YES | Ghi chú chuyên môn/chứng chỉ |
| `AssignedByUserId` | `uniqueidentifier` | NO | FK `Users(Id)` (`NO ACTION`) |
| `AssignedAt` | `datetime2` | NO | UTC |
| `DeactivatedByUserId` | `uniqueidentifier` | YES | FK `Users(Id)` (`NO ACTION`) |
| `DeactivatedAt` | `datetime2` | YES | UTC |
| `CreatedAt` | `datetime2` | NO | UTC |
| `UpdatedAt` | `datetime2` | NO | UTC |
| `RowVersion` | `rowversion` | NO | Optimistic concurrency token |

**Ràng buộc & Chỉ mục `StaffSkills`:**
- `CK_StaffSkills_SkillCode`: giới hạn đúng 7 mã kỹ năng chữ hoa, không khoảng trắng thừa.
- `CK_StaffSkills_DeactivationState`: bảo đảm `IsActive = 1` thì `DeactivatedAt/DeactivatedByUserId` đều `NULL`; `IsActive = 0` thì cả hai đều `NOT NULL`.
- `UX_StaffSkills_StaffUserId_SkillCode_Active`: **Filtered Unique Index** trên `(StaffUserId, SkillCode) WHERE [IsActive] = 1` — chặn tuyệt đối trùng kỹ năng đang hoạt động ở tầng SQL Server, đồng thời cho phép giữ bản ghi lịch sử đã vô hiệu hóa và gán lại kỹ năng trong tương lai.
- `IX_StaffSkills_SkillCode_IsActive`: tối ưu truy vấn tìm nhân viên theo kỹ năng cho FR-08.
- `IX_StaffSkills_StaffUserId_IsActive`: tối ưu truy vấn kỹ năng của nhân viên.

### 2.2. Bảng `StaffSchedules`

| Cột | Kiểu SQL Server | Null | Mặc định / Ràng buộc |
|---|---|---|---|
| `Id` | `uniqueidentifier` | NO | PK `PK_StaffSchedules`, client-generated GUID |
| `StaffUserId` | `uniqueidentifier` | NO | FK `Users(Id)` (`NO ACTION`) |
| `ShiftType` | `varchar(20)` | NO | `CK_StaffSchedules_ShiftType` (`MORNING`, `AFTERNOON`, `NIGHT`, `CUSTOM`, `DAY_OFF`) |
| `Status` | `varchar(20)` | NO | Default `'SCHEDULED'`, `CK_StaffSchedules_Status` (`SCHEDULED`, `CANCELLED`) |
| `StartTimeUtc` | `datetime2` | NO | UTC |
| `EndTimeUtc` | `datetime2` | NO | UTC; `CK_StaffSchedules_TimeRange`: `[EndTimeUtc] > [StartTimeUtc]` |
| `BreakStartUtc` | `datetime2` | YES | UTC |
| `BreakEndUtc` | `datetime2` | YES | UTC; `CK_StaffSchedules_BreakRange` |
| `Notes` | `nvarchar(500)` | YES | Ghi chú ca làm việc |
| `CreatedByUserId` | `uniqueidentifier` | NO | FK `Users(Id)` (`NO ACTION`) |
| `UpdatedByUserId` | `uniqueidentifier` | YES | FK `Users(Id)` (`NO ACTION`) |
| `CancelledByUserId` | `uniqueidentifier` | YES | FK `Users(Id)` (`NO ACTION`) |
| `CancelledAt` | `datetime2` | YES | UTC |
| `CancellationReason` | `nvarchar(500)` | YES | Lý do hủy ca |
| `CreatedAt` | `datetime2` | NO | UTC |
| `UpdatedAt` | `datetime2` | NO | UTC |
| `RowVersion` | `rowversion` | NO | Optimistic concurrency token |

**Ràng buộc & Chỉ mục `StaffSchedules`:**
- `CK_StaffSchedules_ShiftType`, `CK_StaffSchedules_Status`: đối chiếu collation nhị phân `Latin1_General_100_BIN2` + `DATALENGTH` giống `Users`.
- `CK_StaffSchedules_TimeRange`: `[EndTimeUtc] > [StartTimeUtc]`.
- `CK_StaffSchedules_BreakRange`: cả hai đều `NULL`, hoặc cả hai đều `NOT NULL`, `ShiftType <> 'DAY_OFF'` và `StartTimeUtc < BreakStartUtc < BreakEndUtc < EndTimeUtc`.
- `CK_StaffSchedules_CancellationState`: đồng bộ `Status = 'CANCELLED'` với `CancelledAt`/`CancelledByUserId`.
- `IX_StaffSchedules_StaffUserId_StartTimeUtc_EndTimeUtc_Active`: Filtered index `(StaffUserId, StartTimeUtc, EndTimeUtc) WHERE [Status] = 'SCHEDULED'` — phục vụ kiểm tra overlap và kiểm tra lịch làm việc cho FR-08.
- `IX_StaffSchedules_StaffUserId_Status_StartTimeUtc`: phục vụ lọc lịch theo nhân viên, trạng thái và thời gian.
- `IX_StaffSchedules_StartTimeUtc_EndTimeUtc_Active`: Filtered index `(StartTimeUtc, EndTimeUtc) WHERE [Status] = 'SCHEDULED'` — phục vụ màn hình lịch toàn cơ sở của Manager.

---

## 3. Phân tích Concurrency & Transaction trên SQL Server

Toàn bộ thao tác ghi trên `StaffSkills` và `StaffSchedules` sử dụng cùng cơ chế khóa hàng đã được chuẩn hóa trong `AccountRepository`:

```sql
SELECT * FROM [Users] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = @staffUserId
```

trong một explicit SQL Server transaction (`DbContext.Database.BeginTransactionAsync`), kết hợp với DB constraints và `RowVersion`:

| Tình huống đồng thời | Cơ chế phòng vệ | Kết quả đảm bảo |
|---|---|---|
| Hai `Manager` cùng tạo ca trùng giờ cho cùng `Staff` | Khóa hàng `[Users]` của `StaffUserId` bằng `UPDLOCK, HOLDLOCK` trước khi kiểm tra `HasOverlapAsync` và `INSERT` | Request thứ hai chờ request thứ nhất commit rồi thấy ca vừa chèn và trả `409 STAFF_SCHEDULE_OVERLAP`. Không còn race condition / phantom read. |
| Hai request cùng thêm 1 kỹ năng cho cùng `Staff` | Hai lớp: (1) `UPDLOCK, HOLDLOCK` trên `[Users]` + kiểm tra `ExistsActiveSkillAsync`; (2) Filtered Unique Index `UX_StaffSkills_StaffUserId_SkillCode_Active` (catch `SqlException` 2601/2627) | Luôn chỉ có đúng 1 bản ghi active; request còn lại nhận `409 STAFF_SKILL_ALREADY_EXISTS`. |
| Hai request cập nhật ca dẫn tới trùng lịch hoặc ghi đè lẫn nhau | Đọc `StaffUserId` của ca → khóa hàng `[Users]` bằng `UPDLOCK, HOLDLOCK` → đọc lại ca trong transaction → kiểm tra overlap loại trừ chính `schedule.Id` → lưu kèm `RowVersion` | Không tạo overlap, không lost update (`DbUpdateConcurrencyException` → `409 STAFF_SCHEDULE_CONFLICT`). `StaffUserId` bất biến khi `PUT` để tránh deadlock đa khóa. |
| Thay đổi trạng thái tài khoản (`Locked`) đồng thời khi gán kỹ năng/tạo ca | Kiểm tra `user.Role == Staff` và `user.Status == Active` bên trong cùng transaction đang giữ `UPDLOCK, HOLDLOCK` trên `[Users]` | Nếu tài khoản đã chuyển sang `Locked` trước khi lock được cấp, thao tác bị chặn với `409 STAFF_ACCOUNT_LOCKED`. |

---

## 4. API Contract

Mọi API dùng wrapper thống nhất `ApiResponse<T>`, prefix `/api`, không trả trực tiếp Entity và không tin tưởng `UserId` do client tự gửi để xác định người đăng nhập (luôn đọc từ JWT qua `JwtClaims.GetRequiredSession(User)`).

### 4.1. Staff Skills (`/api/staff`)

| Method | Endpoint | Quyền | Mô tả | Status thành công |
|---|---|---|---|---|
| `GET` | `/api/staff/me/skills?includeInactive=false` | `Staff` | Nhân viên xem kỹ năng của chính mình | `200 OK` |
| `GET` | `/api/staff/{staffId}/skills?includeInactive=false` | `StaffOrManager` (`Staff` chỉ xem của mình) | Xem danh sách kỹ năng của nhân viên | `200 OK` |
| `POST` | `/api/staff/{staffId}/skills` | `Manager` | Gán kỹ năng mới cho nhân viên `Staff` đang `Active` | `201 Created` |
| `DELETE` | `/api/staff/{staffId}/skills/{skillId}` | `Manager` | Vô hiệu hóa mềm kỹ năng (bảo toàn lịch sử) | `200 OK` |

**Request `POST /api/staff/{staffId}/skills` (`AssignStaffSkillRequest`):**
```json
{
  "skillCode": "GROOMING",
  "notes": "Chứng chỉ cắt tỉa lông chó mèo"
}
```

**Response `201 Created` (`ApiResponse<StaffSkillResponse>`):**
```json
{
  "success": true,
  "message": "Staff skill assigned successfully.",
  "data": {
    "id": "b7c0d2a1-4b5a-4f3d-9c21-111111111111",
    "staffId": "22222222-2222-2222-2222-222222222222",
    "staffFullName": "Nguyễn Văn A",
    "skillCode": "GROOMING",
    "isActive": true,
    "notes": "Chứng chỉ cắt tỉa lông chó mèo",
    "assignedByUserId": "33333333-3333-3333-3333-333333333333",
    "assignedAtUtc": "2027-01-10T01:00:00Z",
    "assignedAtLocal": "2027-01-10T08:00:00+07:00",
    "deactivatedByUserId": null,
    "deactivatedAtUtc": null,
    "deactivatedAtLocal": null,
    "timeZone": "Asia/Ho_Chi_Minh",
    "createdAtUtc": "2027-01-10T01:00:00Z",
    "updatedAtUtc": "2027-01-10T01:00:00Z"
  },
  "errorCode": null,
  "errors": null,
  "traceId": null
}
```

### 4.2. Staff Schedules (`/api/staff-schedules`)

| Method | Endpoint | Quyền | Mô tả | Status thành công |
|---|---|---|---|---|
| `GET` | `/api/staff-schedules` | `Manager` | Lọc lịch theo `staffId`, `workDate` hoặc `fromUtc`/`toUtc`, `status`, `shiftType`, `page`, `pageSize` | `200 OK` |
| `GET` | `/api/staff-schedules/me` | `Staff` | Nhân viên xem lịch của chính mình (lọc `workDate`, `fromUtc`/`toUtc`, `status`, `shiftType`, phân trang) | `200 OK` |
| `GET` | `/api/staff-schedules/{id}` | `StaffOrManager` (`Staff` chỉ xem ca của mình) | Xem chi tiết một ca làm việc | `200 OK` |
| `POST` | `/api/staff-schedules` | `Manager` | Tạo ca làm việc (theo template `workDate` hoặc `startTime`/`endTime` tùy chỉnh) | `201 Created` |
| `PUT` | `/api/staff-schedules/{id}` | `Manager` | Cập nhật thời gian/loại ca/giờ nghỉ/ghi chú của ca đang `SCHEDULED` | `200 OK` |
| `DELETE` | `/api/staff-schedules/{id}?reason=...` | `Manager` | Hủy mềm ca làm việc (`CANCELLED`), bảo toàn lịch sử | `200 OK` |

**Request `POST /api/staff-schedules` (ví dụ ca đêm theo mẫu):**
```json
{
  "staffId": "22222222-2222-2222-2222-222222222222",
  "shiftType": "NIGHT",
  "workDate": "2027-01-10",
  "notes": "Trực khu lưu trú qua đêm"
}
```

**Request `POST /api/staff-schedules` (ví dụ ca tùy chỉnh kèm giờ nghỉ):**
```json
{
  "staffId": "22222222-2222-2222-2222-222222222222",
  "shiftType": "CUSTOM",
  "startTime": "2027-01-10T15:00:00+07:00",
  "endTime": "2027-01-10T22:00:00+07:00",
  "breakStart": "2027-01-10T18:00:00+07:00",
  "breakEnd": "2027-01-10T18:30:00+07:00",
  "notes": "Ca chiều tăng cường"
}
```

**Response `201 Created` (`ApiResponse<StaffScheduleResponse>`):**
```json
{
  "success": true,
  "message": "Staff schedule created successfully.",
  "data": {
    "id": "c8d1e3b2-5c6b-4e4e-8d32-444444444444",
    "staffId": "22222222-2222-2222-2222-222222222222",
    "staffFullName": "Nguyễn Văn A",
    "shiftType": "NIGHT",
    "status": "SCHEDULED",
    "workDateLocal": "2027-01-10",
    "startTimeUtc": "2027-01-10T15:00:00Z",
    "endTimeUtc": "2027-01-11T00:00:00Z",
    "startTimeLocal": "2027-01-10T22:00:00+07:00",
    "endTimeLocal": "2027-01-11T07:00:00+07:00",
    "breakStartUtc": null,
    "breakEndUtc": null,
    "breakStartLocal": null,
    "breakEndLocal": null,
    "isOvernight": true,
    "timeZone": "Asia/Ho_Chi_Minh",
    "notes": "Trực khu lưu trú qua đêm",
    "createdByUserId": "33333333-3333-3333-3333-333333333333",
    "updatedByUserId": null,
    "cancelledByUserId": null,
    "cancelledAtUtc": null,
    "cancelledAtLocal": null,
    "cancellationReason": null,
    "createdAtUtc": "2027-01-10T01:00:00Z",
    "updatedAtUtc": "2027-01-10T01:00:00Z"
  },
  "errorCode": null,
  "errors": null,
  "traceId": null
}
```

### 4.3. Bảng mã lỗi FR-04

| ErrorCode | HTTP Status | Tình huống |
|---|---|---|
| `VALIDATION_ERROR` | `400` | Lỗi Data Annotations (thiếu trường bắt buộc, vượt độ dài, trang không hợp lệ) |
| `INVALID_STAFF_SKILL` | `400` | Mã kỹ năng không thuộc 7 mã chuẩn chữ hoa |
| `INVALID_SHIFT_TYPE` | `400` | Loại ca không thuộc `MORNING`, `AFTERNOON`, `NIGHT`, `CUSTOM`, `DAY_OFF` |
| `INVALID_STAFF_ID` | `400` | `staffId` rỗng (`Guid.Empty`) |
| `INVALID_SCHEDULE_TIME_RANGE` | `400` | `endTime <= startTime`, thời lượng > 24 giờ, thiếu cặp thời gian hoặc trộn `workDate` với `startTime/endTime` |
| `INVALID_SCHEDULE_BREAK` | `400` | Giờ nghỉ thiếu 1 đầu, gán giờ nghỉ cho `DAY_OFF`, hoặc giờ nghỉ không nằm chặt trong `(startTime, endTime)` |
| `INVALID_SCHEDULE_FILTER` | `400` | Tham số lọc (`status`, `shiftType`, `fromUtc`/`toUtc`, `workDate`, `staffId`) không hợp lệ |
| `USER_NOT_STAFF` | `400` | Tài khoản đích không thuộc vai trò `Staff` |
| `UNAUTHORIZED` | `401` | Thiếu JWT, JWT không hợp lệ hoặc tài khoản đã bị khóa/hết phiên |
| `FORBIDDEN` | `403` | Không đủ vai trò, truy cập dữ liệu nhân viên khác hoặc tài khoản đang `MustChangePassword` |
| `STAFF_NOT_FOUND` | `404` | Không tìm thấy tài khoản nhân viên đích |
| `STAFF_SKILL_NOT_FOUND` | `404` | Không tìm thấy bản ghi kỹ năng thuộc nhân viên đích |
| `STAFF_SCHEDULE_NOT_FOUND` | `404` | Không tìm thấy ca làm việc |
| `STAFF_ACCOUNT_LOCKED` | `409` | Tài khoản nhân viên đích đang bị khóa (`Locked`) |
| `STAFF_SKILL_ALREADY_EXISTS` | `409` | Nhân viên đã có kỹ năng đang hiệu lực này |
| `STAFF_SKILL_ALREADY_INACTIVE` | `409` | Kỹ năng đã bị vô hiệu hóa trước đó |
| `STAFF_SKILL_CONFLICT` | `409` | Xung đột cập nhật đồng thời (`RowVersion`) trên kỹ năng |
| `STAFF_SCHEDULE_OVERLAP` | `409` | Ca làm việc mới/cập nhật bị chồng lấn theo `[start, end)` với ca `SCHEDULED` khác |
| `SCHEDULE_ALREADY_CANCELLED` | `409` | Không thể cập nhật hoặc hủy lại ca đã ở trạng thái `CANCELLED` |
| `STAFF_SCHEDULE_CONFLICT` | `409` | Xung đột cập nhật đồng thời (`RowVersion`) trên ca làm việc |

---

## 5. Ma trận phân quyền (Authorization Matrix)

| Endpoint | Anonymous | Customer | Admin | Staff (bản thân) | Staff (người khác) | Manager | MustChangePassword |
|---|---|---|---|---|---|---|---|
| `GET /api/staff/me/skills` | 401 | 403 | 403 | 200 | N/A | 403 | 403 |
| `GET /api/staff/{staffId}/skills` | 401 | 403 | 403 | 200 | 403 | 200 | 403 |
| `POST /api/staff/{staffId}/skills` | 401 | 403 | 403 | 403 | 403 | 201 | 403 |
| `DELETE /api/staff/{staffId}/skills/{skillId}` | 401 | 403 | 403 | 403 | 403 | 200 | 403 |
| `GET /api/staff-schedules` | 401 | 403 | 403 | 403 | 403 | 200 | 403 |
| `GET /api/staff-schedules/me` | 401 | 403 | 403 | 200 | N/A | 403 | 403 |
| `GET /api/staff-schedules/{id}` | 401 | 403 | 403 | 200 | 403 | 200 | 403 |
| `POST /api/staff-schedules` | 401 | 403 | 403 | 403 | 403 | 201 | 403 |
| `PUT /api/staff-schedules/{id}` | 401 | 403 | 403 | 403 | 403 | 200 | 403 |
| `DELETE /api/staff-schedules/{id}` | 401 | 403 | 403 | 403 | 403 | 200 | 403 |

*Ghi chú:* `Admin` không mặc định có quyền điều hành nghiệp vụ của `Manager` theo đúng SRS Bảng 2.1 và `README.md`.

---

## 6. Business Rules & Mapping SRS

- **BR-02:** Kiểm tra chồng lấn lịch theo khoảng nửa mở `[start, end)` trong giao dịch nhất quán (`UPDLOCK, HOLDLOCK`).
- **BR-05:** Chuẩn hóa danh mục kỹ năng (`StaffSkills`) và khung ca làm việc (`StaffSchedules`) làm nền tảng cho Manager phân công thủ công theo chuyên môn và ca ở FR-08.
- **BR-14:** Hỗ trợ đầy đủ khung phục vụ `07:00–22:00` (ca sáng/chiều) và chăm sóc lưu trú qua đêm (`22:00–07:00` ngày hôm sau) theo múi giờ Việt Nam.
- **BR-19:** Bảo toàn lịch sử nghiệp vụ — không xóa cứng `StaffSkills` và `StaffSchedules`, toàn bộ thao tác ghi tạo bản ghi `AuditLogs` trong cùng transaction.

---

## 7. Các quyết định thiết kế & OPEN DECISIONS cần Quân xác nhận

### Quyết định thiết kế đã áp dụng
1. **Soft-deactivation cho `StaffSkills` + Filtered Unique Index `[IsActive] = 1`:** Bảo toàn lịch sử tham chiếu từ FR-08, vẫn cho phép gán lại kỹ năng đã từng tắt mà không mất lịch sử cũ.
2. **Soft-cancellation cho `StaffSchedules` (`SCHEDULED` → `CANCELLED`):** Giải phóng slot thời gian cho ca mới trong khi giữ nguyên lịch sử và lý do hủy.
3. **Immutable `StaffUserId` khi `PUT /api/staff-schedules/{id}`:** Muốn đổi nhân viên cho ca thì hủy ca cũ và tạo ca cho nhân viên mới, tránh deadlock khóa hai dòng `Users` và giữ lịch sử rõ ràng.
4. **Hỗ trợ đồng thời ca mẫu (`workDate`) và ca tùy chỉnh (`startTime`/`endTime`) + khung nghỉ giữa ca (`breakStart`/`breakEnd`) + ngày nghỉ (`DAY_OFF`).**
5. **Tối đa 24 giờ cho một bản ghi ca làm việc** (bao gồm `DAY_OFF` trọn ngày 24h và ca qua đêm 9h).

### OPEN DECISIONS cần nhóm trưởng (Nguyễn Minh Quân) xác nhận
1. **OPEN DECISION #1 — Tài khoản `Staff` chưa xác minh email (`EmailVerifiedAt == null`):** Hiện FR-04 cho phép Manager gán kỹ năng và xếp lịch cho `Staff` có `Status == Active` ngay sau khi Manager vừa tạo tài khoản (chưa cần chờ Staff xác minh email lần đầu), và chỉ chặn tài khoản `Locked`. Cần Quân xác nhận có muốn siết thêm điều kiện bắt buộc `EmailVerifiedAt != null` hay giữ nguyên.
2. **OPEN DECISION #2 — Khóa hàng `Users` trong `AccountService.SetStatusAsync`:** `StaffSkillRepository` và `StaffScheduleRepository` khóa `[Users]` bằng `UPDLOCK, HOLDLOCK` khi ghi. Nếu `AccountService.SetStatusAsync` (module Identity của Quân) cũng dùng `WithAccountLockAsync`, thao tác khóa tài khoản và xếp lịch/gán kỹ năng sẽ tuần tự hóa hoàn toàn hai chiều.
3. **OPEN DECISION #3 — Ngưỡng thời lượng tối đa của ca làm việc (`MORNING`/`AFTERNOON`/`NIGHT`/`CUSTOM`):** Hiện giới hạn chung là `<= 24 giờ` (khớp `DAY_OFF`). Nếu nghiệp vụ muốn giới hạn riêng ca làm việc không quá `12` hoặc `16` giờ và nghỉ tối thiểu giữa 2 ca liên tiếp (ví dụ tối thiểu 8 giờ nghỉ), cần thống nhất chính sách trước khi bổ sung rule.
4. **OPEN DECISION #4 — Xếp lịch trong quá khứ:** Hiện hệ thống cho phép Manager nhập lịch với bất kỳ mốc hợp lệ nào (hữu ích khi nhập bù/điều chỉnh hành chính và viết test độc lập thời gian thực). Cần xác nhận có yêu cầu chặn tạo/sửa ca trong quá khứ hay không.
5. **OPEN DECISION #5 — Tạo & áp dụng Migration:** Chưa tạo migration mới theo quy ước quản lý migration tập trung của Quân. Cần Quân review `StaffSkillConfiguration`, `StaffScheduleConfiguration` và tạo migration chính thức vào `Migrations/`.

---

## 8. Điểm tích hợp với FR-08 (`StaffAssignments`)

1. **Khớp kỹ năng (`StaffSkills`):** FR-08 truy vấn `StaffSkills` với `StaffUserId = @id AND SkillCode = @requiredSkill AND IsActive = 1` (tận dụng `UX_StaffSkills_StaffUserId_SkillCode_Active` và `IX_StaffSkills_SkillCode_IsActive`).
2. **Khớp ca làm việc (`StaffSchedules`):** FR-08 kiểm tra nhiệm vụ `[assignStart, assignEnd)` nằm trọn trong một `StaffSchedule` có `Status = 'SCHEDULED'`, `ShiftType <> 'DAY_OFF'`, thỏa `StartTimeUtc <= assignStart AND assignEnd <= EndTimeUtc`, và không giao với khoảng nghỉ `[BreakStartUtc, BreakEndUtc)` nếu có (tận dụng `IX_StaffSchedules_StaffUserId_StartTimeUtc_EndTimeUtc_Active`).
3. **Bảo vệ khi hủy/thu hẹp ca ở Phase sau:** Khi bảng `StaffAssignments` được thêm ở FR-08, `StaffScheduleService.UpdateAsync` và `CancelAsync` sẽ bổ sung kiểm tra ràng buộc (trong cùng `WithStaffLockAsync` transaction) để ngăn hủy hoặc thu hẹp ca đang có `StaffAssignments` ở trạng thái `HELD`/`ASSIGNED`/`IN_PROGRESS` (hoặc yêu cầu Manager đổi người trước).
4. **Đồng bộ transaction giữ chỗ 30 phút (Thiện–Quốc–Sáng):** Khi FR-05/FR-06/FR-08 giữ phòng và giữ nhân viên cùng transaction, khóa hàng nhân viên theo thứ tự nhất quán sẽ được thống nhất để tránh deadlock đa tài nguyên.

---

## 9. Kế hoạch kiểm thử & Kết quả validation

- **Unit Tests (`PetCare.UnitTests`):** `StaffManagementDomainTests`, `StaffSkillServiceTests`, `StaffScheduleServiceTests`.
- **EF Core SQL Server Model & DDL Tests (`PetCare.IntegrationTests`):** `StaffManagementModelConfigurationTests` (kiểm tra bảng, kiểu cột, độ dài, collation, check constraints, filtered unique/composite indexes, FK `NO ACTION`, `UtcDateTimeConverter`, `RowVersion`, DDL sinh bởi SQL Server provider).
- **HTTP Pipeline, Auth, RBAC, Validation & Concurrency Integration Tests (`PetCare.IntegrationTests`):** `StaffSkillsApiTests`, `StaffSchedulesApiTests`.
- **Real SQL Server Constraint & Concurrency QA Test (`PetCare.IntegrationTests`):** `StaffManagementSqlServerQaTests` — được kiểm soát qua biến môi trường `PETCARE_QA_SQLSERVER_CONNECTION` để chạy trên database QA độc lập sau khi được phê duyệt migration & target DB (mặc định `SKIPPED` khi chưa cấu hình DB QA độc lập).

### Kết quả kiểm thử đã chạy (Release configuration)

| Hạng mục | Tổng | PASS | FAIL | SKIPPED | Ghi chú |
|---|---|---|---|---|---|
| `PetCare.UnitTests` | 94 | 94 | 0 | 0 | 43 baseline + 51 FR-04 mới |
| `PetCare.IntegrationTests` (CI/in-process) | 299 | 299 | 0 | 0 | 228 baseline + 71 FR-04 mới (EF Model/DDL, HTTP, Auth, RBAC, Concurrency) |
| `StaffManagementSqlServerQaTests` (SQL Server thực tế) | 1 | 1 | 0 | 0 | Chạy trên database QA tạm độc lập `PetCare_FR04_QA_*` tại `SQLEXPRESS01` (tự xóa sau test): xác minh DDL, `CHECK` constraints, filtered unique index và `UPDLOCK, HOLDLOCK` đồng thời |
| **Tổng hợp** | **394** | **394** | **0** | **0** | **Regression 271/271 PASS; Debug & Release build 0 warnings / 0 errors; 0 package vulnerabilities** |

> **Lưu ý CI & môi trường cục bộ:**
> - Trong CI (`ubuntu-latest`, không có SQL Server container), `StaffManagementSqlServerQaTests` sẽ tự động `SKIP` do không thiết lập biến môi trường `PETCARE_QA_SQLSERVER_CONNECTION`.
> - Máy cục bộ cài `.NET SDK 11.0.101` + runtime `.NET 10.0.16`, không sửa `global.json` (`10.0.401`); kết quả CI với đúng SDK `10.0.401` được xác nhận trên Pull Request vào `dev`.


