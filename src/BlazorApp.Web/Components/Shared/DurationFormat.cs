using System.Globalization;
using Microsoft.Extensions.Localization;

namespace BlazorApp.Web.Components.Shared;

/// <summary>Formats a number of hours as "45 min", "5.2 h" or "3.1 d" (units localized, Latin digits).</summary>
public static class DurationFormat
{
    public static string Format(double? hours, IStringLocalizer l)
    {
        if (hours is null) return "—";
        var h = hours.Value;
        if (h < 1) return $"{Math.Round(h * 60).ToString("0", CultureInfo.InvariantCulture)} {l["UnitMin"]}";
        if (h < 48) return $"{h.ToString("0.#", CultureInfo.InvariantCulture)} {l["UnitHour"]}";
        return $"{(h / 24).ToString("0.#", CultureInfo.InvariantCulture)} {l["UnitDay"]}";
    }
}
