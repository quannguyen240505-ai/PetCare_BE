using PetCare.API.Enums;

namespace PetCare.API.Entities;

public sealed class AccountToken
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    // Lưu giá trị băm của token để đối chiếu khi xác minh.
    public required string TokenHash { get; set; }

    public required AccountTokenType TokenType { get; set; }

    public string? TargetEmail { get; set; }

    // Thời điểm hết hạn UTC do bên phát hành token cung cấp.
    public required DateTime ExpiresAt { get; set; }

    public int FailedAttempts { get; set; }

    public DateTime? UsedAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // EF gán navigation khi quan hệ User được tải.
    public User User { get; set; } = null!;
}
