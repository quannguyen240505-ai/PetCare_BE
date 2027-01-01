using PetCare.API.Enums;

namespace PetCare.API.Entities;

public sealed class StaffSchedule
{
    public Guid Id { get; set; }

    public Guid StaffUserId { get; set; }

    public StaffShiftType ShiftType { get; set; }

    public StaffScheduleStatus Status { get; set; } = StaffScheduleStatus.Scheduled;

    // Khoảng thời gian hiệu lực theo quy ước nửa mở [StartTimeUtc, EndTimeUtc).
    public DateTime StartTimeUtc { get; set; }

    public DateTime EndTimeUtc { get; set; }

    // Khoảng nghỉ tùy chọn nằm chặt bên trong (StartTimeUtc, EndTimeUtc).
    public DateTime? BreakStartUtc { get; set; }

    public DateTime? BreakEndUtc { get; set; }

    public string? Notes { get; set; }

    public Guid CreatedByUserId { get; set; }

    public Guid? UpdatedByUserId { get; set; }

    public Guid? CancelledByUserId { get; set; }

    public DateTime? CancelledAt { get; set; }

    public string? CancellationReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public byte[] RowVersion { get; set; } = [];

    public User StaffUser { get; set; } = null!;

    public User CreatedByUser { get; set; } = null!;

    public User? UpdatedByUser { get; set; }

    public User? CancelledByUser { get; set; }
}
