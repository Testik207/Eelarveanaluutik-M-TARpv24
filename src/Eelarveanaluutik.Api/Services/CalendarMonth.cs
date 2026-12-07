using System.Globalization;

namespace Eelarveanaluutik.Api.Services;

public static class CalendarMonth
{
    public static DateOnly Parse(string? month)
    {
        if (month is null || month.Length != 7 || !DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new RequestValidationException(new Dictionary<string, string[]> { ["Month"] = ["Use a valid month in yyyy-MM format."] });
        return date;
    }
    public static string Format(DateOnly month) => month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public static DateOnly LastDay(DateOnly month) => new(month.Year, month.Month, DateTime.DaysInMonth(month.Year, month.Month));
}
