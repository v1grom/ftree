using System.Globalization;

namespace Kindred;

// Keep version 1 strings readable by older clients. Unrecognised values stay verbatim.
public enum Precision { Exact, Year, Around, Before, After, Range, Text }

public readonly record struct LifeDate(Precision Mode, string Start, string End = "")
{
    public static bool IsYear(string s) => s.Length == 4 && s != "0000" && s.All(char.IsAsciiDigit);

    public static LifeDate Parse(string value)
    {
        if (value == "") return new(Precision.Exact, "");
        if (DateOnly.TryParseExact(value, ["yyyy-MM-dd", "dd.MM.yyyy"], CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date))
            return new(Precision.Exact, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (IsYear(value)) return new(Precision.Year, value);
        if (value.Length == 9 && value[4] is '–' or '-' && IsYear(value[..4]) && IsYear(value[5..])
            && string.CompareOrdinal(value[..4], value[5..]) <= 0)
            return new(Precision.Range, value[..4], value[5..]);
        var parts = value.Split(' ', 2);
        if (parts.Length == 2 && IsYear(parts[1]))
        {
            if (parts[0] == "около") return new(Precision.Around, parts[1]);
            if (parts[0] == "до") return new(Precision.Before, parts[1]);
            if (parts[0] == "после") return new(Precision.After, parts[1]);
        }
        return new(Precision.Text, value);
    }

    public string Format(bool compact = false) => Mode switch
    {
        Precision.Exact when Start != "" => compact ? Start[..4] : $"{Start[8..]}.{Start[5..7]}.{Start[..4]}",
        Precision.Around => (compact ? "≈" : "около ") + Start,
        Precision.Before => (compact ? "<" : "до ") + Start,
        Precision.After => (compact ? ">" : "после ") + Start,
        Precision.Range => $"{Start}–{End}",
        Precision.Text when compact && Start.StartsWith("около ", StringComparison.Ordinal)
            && Parse(Start[6..]) is { Mode: Precision.Exact, Start.Length: 10 } date => "≈" + date.Start[..4],
        _ => Start
    };

    public DateOnly? Bound(bool upper)
    {
        if (Start == "") return null;
        if (Mode == Precision.Exact) return DateOnly.ParseExact(Start, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (Mode is Precision.Text or Precision.Around || (Mode == Precision.Before && !upper)
            || (Mode == Precision.After && upper)) return null;
        int year = int.Parse(upper && Mode == Precision.Range ? End : Start);
        if (Mode == Precision.Before) year--;
        if (Mode == Precision.After) year++;
        if (year is < 1 or > 9999) return null;
        return upper ? new(year, 12, 31) : new(year, 1, 1);
    }

    public static string? OldStyle(string value)
    {
        var parsed = Parse(value);
        if (parsed.Mode != Precision.Exact || parsed.Start.Length != 10) return null;
        if (!DateOnly.TryParseExact(parsed.Start, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return null;
        if (date >= new DateOnly(1918, 2, 14)) return null;
        int a = (14 - date.Month) / 12;
        int y = date.Year + 4800 - a;
        int m = date.Month + 12 * a - 3;
        int jdn = date.Day + (153 * m + 2) / 5 + 365 * y + y / 4 - y / 100 + y / 400 - 32045;
        int c = jdn + 32082;
        int d = (4 * c + 3) / 1461;
        int e = c - 1461 * d / 4;
        int m2 = (5 * e + 2) / 153;
        int day = e - (153 * m2 + 2) / 5 + 1;
        int month = m2 + 3 - 12 * (m2 / 10);
        int year = d - 4800 + (m2 / 10);
        return $"{day:00}.{month:00}.{year:0000}";
    }

    public static string Summary(string birth, string death, DateOnly today)
    {
        var from = Parse(birth);
        var to = Parse(death);
        if (from.Bound(false) > to.Bound(true)) return "Проверьте даты — смерть указана раньше рождения.";
        if (from.Mode != Precision.Exact || from.Bound(false) is not {} born) return "";
        if (death != "" && to.Mode != Precision.Exact) return "";
        var until = to.Bound(true) ?? today;
        if (until < born) return "";
        int age = until.Year - born.Year;
        if (born.AddYears(age) > until) age--;
        var unit = age % 100 is >= 11 and <= 14 ? "лет" : (age % 10) switch
        {
            1 => "год", 2 or 3 or 4 => "года", _ => "лет"
        };
        var label = death == "" ? "На сегодня" : "На дату смерти";
        return $"{label} · {age} {unit}";
    }
}
