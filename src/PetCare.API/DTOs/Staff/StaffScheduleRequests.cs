using System.ComponentModel.DataAnnotations;

namespace PetCare.API.DTOs.Staff;

public class StaffScheduleMutationRequest
{
    [Required]
    [StringLength(20)]
    public string ShiftType { get; init; } = string.Empty;

    /// <summary>
    /// Ngày làm việc theo giờ Việt Nam (Asia/Ho_Chi_Minh) khi tạo ca theo mẫu MORNING/AFTERNOON/NIGHT/DAY_OFF.
    /// </summary>
    public DateOnly? WorkDate { get; init; }

    /// <summary>
    /// Thời điểm bắt đầu (ISO-8601 có múi giờ, ví dụ Z hoặc +07:00). Dùng khi tạo ca tùy chỉnh hoặc ghi đè giờ ca.
    /// </summary>
    public DateTimeOffset? StartTime { get; init; }

    /// <summary>
    /// Thời điểm kết thúc theo khoảng nửa mở [StartTime, EndTime).
    /// </summary>
    public DateTimeOffset? EndTime { get; init; }

    public DateTimeOffset? BreakStart { get; init; }

    public DateTimeOffset? BreakEnd { get; init; }

    [StringLength(500)]
    public string? Notes { get; init; }
}

public sealed class CreateStaffScheduleRequest : StaffScheduleMutationRequest
{
    [Required]
    public Guid? StaffId { get; init; }
}

public sealed class UpdateStaffScheduleRequest : StaffScheduleMutationRequest
{
}

public sealed class CancelStaffScheduleRequest
{
    [StringLength(500)]
    public string? Reason { get; init; }
}

public class MyStaffScheduleListRequest
{
    public DateTimeOffset? FromUtc { get; init; }

    public DateTimeOffset? ToUtc { get; init; }

    public DateOnly? WorkDate { get; init; }

    [StringLength(20)]
    public string? Status { get; init; }

    [StringLength(20)]
    public string? ShiftType { get; init; }

    [Range(1, 1_000_000)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

public sealed class StaffScheduleListRequest : MyStaffScheduleListRequest
{
    public Guid? StaffId { get; init; }
}
