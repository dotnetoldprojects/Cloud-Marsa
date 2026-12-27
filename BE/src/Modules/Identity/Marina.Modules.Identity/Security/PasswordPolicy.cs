namespace Marina.Modules.Identity.Security;

internal static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    public static string? Validate(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinLength)
        {
            return $"كلمة المرور لازم تكون {MinLength} أحرف على الأقل.";
        }

        if (password.Length > MaxLength)
        {
            return $"كلمة المرور لازم تكون {MaxLength} حرفًا كحد أقصى.";
        }

        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
        {
            return "كلمة المرور لازم تحتوي على حروف وأرقام.";
        }

        return null;
    }
}
