using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PetCare.API.Data.Configurations;

internal sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    // Khôi phục DateTimeKind.Utc khi đọc datetime2 theo quy ước timestamp UTC.
    public UtcDateTimeConverter()
        : base(
            value => RequireUtc(value),
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
    {
    }

    private static DateTime RequireUtc(DateTime value)
    {
        // Chỉ ghi UTC để giữ nguyên thời điểm và tránh phụ thuộc múi giờ máy chạy ứng dụng.
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("Only UTC DateTime values can be stored.", nameof(value));
        }

        return value;
    }
}
