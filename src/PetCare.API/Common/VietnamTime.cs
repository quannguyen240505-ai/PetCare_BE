namespace PetCare.API.Common;

/// <summary>
/// Chuẩn hóa chuyển đổi thời gian giữa UTC (lưu trữ) và múi giờ Việt Nam Asia/Ho_Chi_Minh (hiển thị).
/// </summary>
public static class VietnamTime
{
    public const string IanaTimeZoneId = "Asia/Ho_Chi_Minh";
    private const string WindowsTimeZoneId = "SE Asia Standard Time";
    private static readonly TimeSpan FixedOffset = TimeSpan.FromHours(7);

    public static TimeZoneInfo TimeZone { get; } = ResolveTimeZone();

    public static DateTimeOffset ToVietnamTime(DateTime utcDateTime)
    {
        var utc = EnsureUtc(utcDateTime);
        return TimeZoneInfo.ConvertTime(new DateTimeOffset(utc, TimeSpan.Zero), TimeZone);
    }

    public static DateTimeOffset? ToVietnamTime(DateTime? utcDateTime) =>
        utcDateTime.HasValue ? ToVietnamTime(utcDateTime.Value) : null;

    public static DateOnly ToVietnamDate(DateTime utcDateTime) =>
        DateOnly.FromDateTime(ToVietnamTime(utcDateTime).DateTime);

    public static DateTime FromVietnamLocal(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        var offset = TimeZone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).UtcDateTime;
    }

    public static (DateTime StartUtc, DateTime EndUtc) GetVietnamDayRangeUtc(DateOnly date) =>
        (FromVietnamLocal(date, TimeOnly.MinValue), FromVietnamLocal(date.AddDays(1), TimeOnly.MinValue));

    public static bool IsOvernightShift(DateTime startUtc, DateTime endUtc)
    {
        var startLocal = ToVietnamTime(startUtc);
        var endLocal = ToVietnamTime(endUtc);

        if (endLocal.Date <= startLocal.Date)
        {
            return false;
        }

        // Kết thúc đúng 00:00 ngày kế tiếp (ví dụ ca kết thúc nửa đêm hoặc DAY_OFF trọn ngày) không tính là ca qua đêm.
        return !(endLocal.Date == startLocal.Date.AddDays(1) && endLocal.TimeOfDay == TimeSpan.Zero);
    }

    private static DateTime EnsureUtc(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("Only UTC DateTime values can be converted.", nameof(value));
        }

        return value;
    }

    private static TimeZoneInfo ResolveTimeZone()
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById(IanaTimeZoneId, out var iana))
        {
            return iana;
        }

        if (TimeZoneInfo.TryFindSystemTimeZoneById(WindowsTimeZoneId, out var windows))
        {
            return windows;
        }

        return TimeZoneInfo.CreateCustomTimeZone(
            IanaTimeZoneId,
            FixedOffset,
            "(UTC+07:00) Ho Chi Minh City",
            "Indochina Time");
    }
}
