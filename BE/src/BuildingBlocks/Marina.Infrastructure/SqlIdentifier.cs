using System.Text.RegularExpressions;

namespace Marina.Infrastructure;

internal static partial class SqlIdentifier
{
    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]{0,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();

    public static string Validate(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || !NamePattern().IsMatch(name))
        {
            throw new InvalidOperationException($"Invalid SQL identifier: '{name}'.");
        }

        return name;
    }
}
