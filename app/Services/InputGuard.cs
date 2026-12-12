using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Funka.Services;

/// <summary>
/// Centralized input validation, Unicode/injection sanitization, invariant money/date parsing,
/// and session/role authorization checks used across UI pages and database operations.
/// </summary>
public static class InputGuard
{
    public const int MaxEmployeeIdLength = 12;
    public const int MaxPasswordLength = 20;
    public const int MinPasswordLength = 6;

    public const int MaxPersonNameLength = 60;
    public const int MaxProductNameLength = 50;
    public const int MaxSubtitleLength = 100;
    public const int MaxAllergenLength = 28;
    public const int MaxGroupNameLength = 40;
    public const int MaxChoiceLabelLength = 40;
    public const int MaxReferenceLength = 24;
    public const int MaxSearchLength = 50;

    public const int MaxLineQuantity = 99;
    public const decimal MaxUnitPrice = 99_999.99m;
    public const decimal MaxCashTendered = 999_999.99m;

    /// <summary>True when a staff member is currently signed in and active.</summary>
    public static bool IsAuthenticated => App.Order.CurrentEmployee != null && App.Order.CurrentEmployee.IsActive;

    /// <summary>True when the signed-in staff member has the Admin role.</summary>
    public static bool IsAdmin => IsAuthenticated && App.Order.CurrentEmployee!.Role == "Admin";

    public static void EnsureAuthenticated()
    {
        if (!IsAuthenticated)
            throw new UnauthorizedAccessException("Please sign in to continue.");
    }

    public static void EnsureAdmin()
    {
        if (!IsAdmin)
            throw new UnauthorizedAccessException("Administrator access is required for this action.");
    }

    /// <summary>
    /// Strips control characters, newlines, zero-width &amp; bidirectional override characters,
    /// HTML/script angle brackets (&lt;, &gt;), collapses repeated whitespace, neutralizes leading
    /// spreadsheet formula triggers (=, +, -, @), and caps length safely on Rune boundaries.
    /// </summary>
    public static string SanitizeText(string? input, int maxLength, bool stripFormulaPrefix = true)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        var sb = new StringBuilder(input.Length);
        bool lastWasSpace = false;

        foreach (Rune rune in input.EnumerateRunes())
        {
            int val = rune.Value;

            // Drop ASCII/Unicode control chars, nulls, newlines, and bidi/zero-width spoofing chars
            if (Rune.IsControl(rune)
                || (val >= 0x200B && val <= 0x200F)
                || (val >= 0x202A && val <= 0x202E)
                || (val >= 0x2066 && val <= 0x2069)
                || val == 0xFEFF)
            {
                continue;
            }

            // Strip HTML / script / XAML markup delimiters
            if (val == '<' || val == '>')
                continue;

            if (Rune.IsWhiteSpace(rune))
            {
                if (!lastWasSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    lastWasSpace = true;
                }
                continue;
            }

            sb.Append(rune.ToString());
            lastWasSpace = false;
        }

        string cleaned = sb.ToString().Trim();

        if (stripFormulaPrefix)
        {
            while (cleaned.Length > 0 && (cleaned[0] == '=' || cleaned[0] == '+' || cleaned[0] == '@' || cleaned[0] == '-'))
                cleaned = cleaned[1..].TrimStart();
        }

        return TruncateRunes(cleaned, maxLength);
    }

    /// <summary>
    /// Validates and sanitizes a staff member's full name (letters, spaces, periods, hyphens, apostrophes).
    /// Returns "" if invalid or empty after cleaning.
    /// </summary>
    public static string SanitizePersonName(string? input)
    {
        string cleaned = SanitizeText(input, MaxPersonNameLength, stripFormulaPrefix: true);
        if (cleaned == "")
            return "";

        bool hasLetter = false;
        foreach (Rune rune in cleaned.EnumerateRunes())
        {
            var cat = Rune.GetUnicodeCategory(rune);
            bool allowed = cat == UnicodeCategory.UppercaseLetter
                        || cat == UnicodeCategory.LowercaseLetter
                        || cat == UnicodeCategory.TitlecaseLetter
                        || cat == UnicodeCategory.ModifierLetter
                        || cat == UnicodeCategory.OtherLetter
                        || cat == UnicodeCategory.NonSpacingMark
                        || rune.Value == ' '
                        || rune.Value == '.'
                        || rune.Value == '-'
                        || rune.Value == '\'';
            if (!allowed)
                return "";
            if (Rune.IsLetter(rune))
                hasLetter = true;
        }

        return hasLetter ? cleaned : "";
    }

    /// <summary>
    /// Sanitizes an optional QRPh reference number (ASCII alphanumeric and hyphens only, max 24 chars).
    /// Returns null if the user entered disallowed characters so the caller can reject invalid input.
    /// </summary>
    public static string? ValidateReference(string? input)
    {
        string trimmed = (input ?? "").Trim();
        if (trimmed == "")
            return "";
        if (trimmed.Length > MaxReferenceLength)
            return null;
        if (!Regex.IsMatch(trimmed, @"^[A-Za-z0-9\-]+$"))
            return null;
        return trimmed.ToUpperInvariant();
    }

    /// <summary>
    /// Extracts up to 2 uppercase initials safely using Unicode Runes (never splits UTF-16 surrogate pairs
    /// and skips punctuation-only tokens or single-letter middle initials like "C.").
    /// </summary>
    public static string SafeInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return "?";

        var initials = new List<string>(2);
        string[] words = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        foreach (string word in words)
        {
            string trimmed = word.Trim('.', '-', '\'');
            if (trimmed.Length == 0)
                continue;

            // Skip middle initial like "C." once we already have the first initial
            int runeCount = trimmed.EnumerateRunes().Count();
            if (runeCount <= 1 && word.EndsWith('.') && initials.Count > 0)
                continue;

            // Find the first letter rune in the word
            foreach (Rune rune in trimmed.EnumerateRunes())
            {
                if (Rune.IsLetter(rune) || Rune.IsNumber(rune))
                {
                    initials.Add(Rune.ToUpperInvariant(rune).ToString());
                    break;
                }
            }

            if (initials.Count == 2)
                break;
        }

        return initials.Count > 0 ? string.Concat(initials) : "?";
    }

    /// <summary>
    /// Parses a PHP currency input using InvariantCulture (accepting optional ₱, spaces, and thousands commas,
    /// while rejecting negative signs, scientific notation, NaN, or amounts outside [min, max]).
    /// </summary>
    public static bool TryParseMoney(string? text, decimal min, decimal max, out decimal amount)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string clean = text.Replace("₱", "").Replace("+", "").Trim();

        // Reject negative numbers explicitly
        if (clean.StartsWith('-'))
            return false;

        // If commas are present: if there is no '.' and the comma is followed by 1-2 digits at the end (e.g. "180,50"),
        // treat that single comma as a decimal point; otherwise strip thousands-separator commas.
        int lastComma = clean.LastIndexOf(',');
        int lastDot = clean.LastIndexOf('.');
        if (lastComma >= 0 && lastDot < 0 && clean.IndexOf(',') == lastComma && (clean.Length - lastComma - 1) is 1 or 2)
            clean = clean.Replace(',', '.');
        else
            clean = clean.Replace(",", "");

        if (!decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal parsed))
            return false;

        parsed = Math.Round(parsed, 2, MidpointRounding.AwayFromZero);
        if (parsed < min || parsed > max)
            return false;

        amount = parsed;
        return true;
    }

    /// <summary>Resilient ISO-8601 DateTime parser that never throws on malformed or empty database strings.</summary>
    public static DateTime ParseIsoOrFallback(string? value, DateTime? fallback = null)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime parsed))
                return parsed;
            if (DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out parsed))
                return parsed;
        }
        return fallback ?? DateTime.Now;
    }

    private static string TruncateRunes(string text, int maxRunes)
    {
        if (text.Length <= maxRunes)
            return text;

        var sb = new StringBuilder(maxRunes);
        int count = 0;
        foreach (Rune r in text.EnumerateRunes())
        {
            if (count >= maxRunes)
                break;
            sb.Append(r.ToString());
            count++;
        }
        return sb.ToString().TrimEnd();
    }
}
