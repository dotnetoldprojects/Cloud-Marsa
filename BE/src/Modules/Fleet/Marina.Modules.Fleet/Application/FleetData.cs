using Marina.SharedKernel;

namespace Marina.Modules.Fleet.Application;

internal sealed class AssetNameRow
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;
}

internal static class FleetData
{
    public static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static (int Page, int PageSize) Paging(int? page, int? pageSize) =>
        (Math.Max(1, page ?? 1), Math.Clamp(pageSize ?? 20, 1, 100));

    public static bool IsPlausibleDate(DateTime? value) =>
        value is null || (value.Value.Year >= 1900 && value.Value.Year <= 2200);

    public static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");

    public static Error Validation(string message) => new("VALIDATION_ERROR", message, ErrorType.Validation);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    public static (string? Value, Error? Error) OptionalText(string? value, int maxLength, string label)
    {
        var normalized = NormalizeOptional(value);
        if (normalized is not null && normalized.Length > maxLength)
        {
            return (null, Validation($"{label} طويل جدًا ({maxLength} حرفًا كحد أقصى)."));
        }

        return (normalized, null);
    }

    public static Error? DateRange(DateTime? from, DateTime? to, string message)
    {
        if (!IsPlausibleDate(from) || !IsPlausibleDate(to))
        {
            return Validation("التواريخ لازم تكون بين سنة 1900 وسنة 2200.");
        }

        if (from is not null && to is not null && to.Value.Date < from.Value.Date)
        {
            return Validation(message);
        }

        return null;
    }
}
