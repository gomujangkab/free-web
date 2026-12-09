using System.Globalization;

namespace PadDeck.Core;

/// <summary>
/// Korean or English for everything PadDeck itself says. The config holds "auto", "ko" or "en";
/// "auto" follows the language Windows is shown in.
/// </summary>
public static class Lang
{
    private static string? _setting;

    /// <summary>Set by tests so their expectations do not depend on the machine they run on.</summary>
    public static string? Forced { get; set; }

    public static string Current => For(_setting);

    /// <summary>The language a given setting means right now ("ko" or "en").</summary>
    public static string For(string? setting) => Forced ?? Resolve(setting);

    public static void Use(string? setting) => _setting = setting;

    public static string Resolve(string? setting) => setting switch
    {
        "ko" or "en" => setting,
        _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ko" ? "ko" : "en",
    };

    /// <summary>Picks the text for the current language.</summary>
    public static string L(string ko, string en) => Current == "en" ? en : ko;
}
