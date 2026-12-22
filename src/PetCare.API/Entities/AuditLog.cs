namespace PetCare.API.Entities;

public sealed class AuditLog
{
    public Guid Id { get; set; }

    // ActorUserId có thể null đối với thao tác do hệ thống thực hiện.
    public Guid? ActorUserId { get; set; }

    public required string Action { get; set; }

    public required string EntityType { get; set; }

    // Tham chiếu logic đến đối tượng nghiệp vụ bị tác động.
    public Guid? EntityId { get; set; }

    // OldValues và NewValues chứa JSON nghiệp vụ.
    // Chỉ gán dữ liệu audit đã loại bỏ mật khẩu, hash mật khẩu, token và secret.
    public string? OldValues { get; set; }

    public string? NewValues { get; set; }

    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User? ActorUser { get; set; }
}
