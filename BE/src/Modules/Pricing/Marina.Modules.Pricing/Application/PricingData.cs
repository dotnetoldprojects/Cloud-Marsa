using Marina.SharedKernel;

namespace Marina.Modules.Pricing.Application;

internal static class PricingData
{
    public static (int Page, int PageSize) Paging(int? page, int? pageSize) =>
        (Math.Max(1, page ?? 1), Math.Clamp(pageSize ?? 20, 1, 100));

    public static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static bool IsPlausibleDate(DateTime? value) =>
        value is null || (value.Value.Year >= 1900 && value.Value.Year <= 2200);

    public static Error Validation(string message) => new("VALIDATION_ERROR", message, ErrorType.Validation);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    public static Error Required(string code, string message) => new(code, message, ErrorType.Validation);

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
