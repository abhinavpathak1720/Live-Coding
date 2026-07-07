using System.Net.Http.Json;

namespace FrontEnd.Data;

public sealed class OddsClient
{
    private readonly HttpClient _httpClient;

    public OddsClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<BestOddsRow>> GetOddsAsync(string matchId)
    {
        var response = await _httpClient.GetAsync($"/api/odds/{matchId}");
        response.EnsureSuccessStatusCode();
        var rows = await response.Content.ReadFromJsonAsync<List<OddsSnapshot>>();
        return rows?.Select(r => new BestOddsRow { MatchId = r.MatchId, Provider = r.Provider, MarketType = r.MarketType, Odds = r.Odds, Timestamp = r.Timestamp }).ToList() ?? [];
    }

    public Uri GetHubUri() => new(_httpClient.BaseAddress!, "/hubs/odds");
}
