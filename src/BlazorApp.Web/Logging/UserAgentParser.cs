using System.Text.RegularExpressions;

namespace BlazorApp.Web.Logging;

/// <summary>Small User-Agent reader: browser, version, operating system and device type. Good enough for an audit log.</summary>
public static partial class UserAgentParser
{
    public sealed record Result(string? Browser, string? Version, string? OperatingSystem, string DeviceType);

    public static Result Parse(string? ua)
    {
        if (string.IsNullOrWhiteSpace(ua)) return new(null, null, null, "Unknown");

        // Order matters: Edge and Opera also say "Chrome", Chrome also says "Safari".
        (string Name, Regex Pattern)[] browsers =
        [
            ("Edge", EdgeRx()), ("Opera", OperaRx()), ("Samsung Internet", SamsungRx()), ("Firefox", FirefoxRx()),
            ("Chrome", ChromeRx()), ("Safari", SafariRx()), ("Internet Explorer", IeRx())
        ];
        string? browser = null, version = null;
        foreach (var (name, rx) in browsers)
        {
            var m = rx.Match(ua);
            if (!m.Success) continue;
            browser = name;
            version = m.Groups["v"].Value;
            break;
        }

        string? os =
            ua.Contains("Windows NT 10") ? "Windows 10/11" :
            ua.Contains("Windows NT") ? "Windows" :
            ua.Contains("iPhone") || ua.Contains("iPad") ? "iOS" :
            ua.Contains("Android") ? "Android" :
            ua.Contains("Mac OS X") ? "macOS" :
            ua.Contains("CrOS") ? "ChromeOS" :
            ua.Contains("Linux") ? "Linux" : null;

        var device =
            ua.Contains("iPad") || (ua.Contains("Android") && !ua.Contains("Mobile")) || ua.Contains("Tablet") ? "Tablet" :
            ua.Contains("Mobi") || ua.Contains("iPhone") ? "Mobile" :
            BotRx().IsMatch(ua) ? "Bot" : "Desktop";

        return new(browser, version, os, device);
    }

    [GeneratedRegex(@"Edg(?:e|A|iOS)?/(?<v>[\d.]+)")] private static partial Regex EdgeRx();
    [GeneratedRegex(@"(?:OPR|Opera)/(?<v>[\d.]+)")] private static partial Regex OperaRx();
    [GeneratedRegex(@"SamsungBrowser/(?<v>[\d.]+)")] private static partial Regex SamsungRx();
    [GeneratedRegex(@"(?:Firefox|FxiOS)/(?<v>[\d.]+)")] private static partial Regex FirefoxRx();
    [GeneratedRegex(@"(?:Chrome|CriOS)/(?<v>[\d.]+)")] private static partial Regex ChromeRx();
    [GeneratedRegex(@"Version/(?<v>[\d.]+).*Safari/")] private static partial Regex SafariRx();
    [GeneratedRegex(@"(?:MSIE |Trident/.*rv:)(?<v>[\d.]+)")] private static partial Regex IeRx();
    [GeneratedRegex(@"bot|crawl|spider|slurp", RegexOptions.IgnoreCase)] private static partial Regex BotRx();
}
