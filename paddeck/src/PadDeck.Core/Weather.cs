using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace PadDeck.Core;

public sealed record WeatherNow(int Temp, int High, int Low, string Text, string Icon);
public sealed record Place(string Name, string Region, double Lat, double Lon);

/// <summary>
/// Weather from Open-Meteo (free, no account). Only the PC talks to it, and only
/// when a weather tile exists; the tablet stays on the local network.
/// </summary>
public sealed class WeatherService
{
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(2);

    private sealed class Entry
    {
        public WeatherNow? Value;
        public DateTime NextFetch = DateTime.MinValue;
        public int Busy;
    }

    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, Entry> _cache = new();

    public WeatherService(HttpMessageHandler? handler = null)
    {
        _http = handler == null ? new HttpClient() : new HttpClient(handler);
        _http.Timeout = TimeSpan.FromSeconds(10);
    }

    public static string Key(double lat, double lon) =>
        lat.ToString("0.00", CultureInfo.InvariantCulture) + "," + lon.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Last known weather, never waiting on the network; a refresh runs in the background when due.</summary>
    public WeatherNow? Get(double lat, double lon)
    {
        var entry = _cache.GetOrAdd(Key(lat, lon), _ => new Entry());
        if (DateTime.UtcNow >= entry.NextFetch && Interlocked.CompareExchange(ref entry.Busy, 1, 0) == 0)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    entry.Value = await Fetch(lat, lon);
                    entry.NextFetch = DateTime.UtcNow + Fresh;
                }
                catch (Exception)
                {
                    entry.NextFetch = DateTime.UtcNow + RetryAfterFailure; // offline: keep the old value
                }
                finally
                {
                    Volatile.Write(ref entry.Busy, 0);
                }
            });
        }
        return entry.Value;
    }

    public async Task<WeatherNow> Fetch(double lat, double lon)
    {
        var url = "https://api.open-meteo.com/v1/forecast?latitude=" + lat.ToString("0.###", CultureInfo.InvariantCulture) +
                  "&longitude=" + lon.ToString("0.###", CultureInfo.InvariantCulture) +
                  "&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1";
        using var doc = JsonDocument.Parse(await _http.GetStringAsync(url));
        var current = doc.RootElement.GetProperty("current");
        var daily = doc.RootElement.GetProperty("daily");
        var (text, icon) = Describe(current.GetProperty("weather_code").GetInt32());
        return new WeatherNow(
            Round(current.GetProperty("temperature_2m")),
            Round(daily.GetProperty("temperature_2m_max")[0]),
            Round(daily.GetProperty("temperature_2m_min")[0]),
            text, icon);
    }

    public async Task<List<Place>> Search(string query)
    {
        var url = "https://geocoding-api.open-meteo.com/v1/search?count=6&language=" + Lang.Current + "&name=" + Uri.EscapeDataString(query);
        using var doc = JsonDocument.Parse(await _http.GetStringAsync(url));
        var places = new List<Place>();
        if (!doc.RootElement.TryGetProperty("results", out var results)) return places;
        foreach (var r in results.EnumerateArray())
        {
            string Text(string name) => r.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
            var region = string.Join(", ", new[] { Text("admin1"), Text("country") }.Where(s => s.Length > 0).Distinct());
            places.Add(new Place(Text("name"), region, r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble()));
        }
        return places;
    }

    private static int Round(JsonElement e) => (int)Math.Round(e.GetDouble(), MidpointRounding.AwayFromZero);

    /// <summary>WMO weather code to words and a symbol.</summary>
    public static (string Text, string Icon) Describe(int code) => code switch
    {
        0 => (Lang.L("맑음", "Clear"), "☀"),
        1 => (Lang.L("대체로 맑음", "Mostly clear"), "☀"),
        2 => (Lang.L("구름 조금", "Partly cloudy"), "⛅"),
        3 => (Lang.L("흐림", "Cloudy"), "☁"),
        45 or 48 => (Lang.L("안개", "Fog"), "☁"),
        >= 51 and <= 57 => (Lang.L("이슬비", "Drizzle"), "☂"),
        >= 61 and <= 67 => (Lang.L("비", "Rain"), "☂"),
        >= 71 and <= 77 => (Lang.L("눈", "Snow"), "❄"),
        >= 80 and <= 82 => (Lang.L("소나기", "Showers"), "☂"),
        85 or 86 => (Lang.L("눈", "Snow"), "❄"),
        >= 95 => (Lang.L("뇌우", "Thunderstorm"), "⚡"),
        _ => ("-", "☁"),
    };
}
