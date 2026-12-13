using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Funka.Services;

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

    public static bool IsAuthenticated => App.Order.CurrentEmployee != null && App.Order.CurrentEmployee.IsActive;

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

    public static string SanitizeText(string? input, int maxLength, bool stripFormulaPrefix = true)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        var sb = new StringBuilder(input.Length);
        bool lastWasSpace = false;

        foreach (Rune rune in input.EnumerateRunes())
        {
            int val = rune.Value;

            if (Rune.IsControl(rune)
                || (val >= 0x200B && val <= 0x200F)
                || (val >= 0x202A && val <= 0x202E)
                || (val >= 0x2066 && val <= 0x2069)
                || val == 0xFEFF)
            {
                continue;
            }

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

            int runeCount = trimmed.EnumerateRunes().Count();
            if (runeCount <= 1 && word.EndsWith('.') && initials.Count > 0)
                continue;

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

    public static bool TryParseMoney(string? text, decimal min, decimal max, out decimal amount)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string clean = text.Replace("₱", "").Replace("+", "").Trim();

        if (clean.StartsWith('-'))
            return false;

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
