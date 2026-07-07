namespace FrontEnd.Data;

public class OddsSnapshot
{
    public string MatchId { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string MarketType { get; set; } = string.Empty;
    public decimal Odds { get; set; }
    public DateTime Timestamp { get; set; }
}

public class BestOddsRow : OddsSnapshot
{
    public bool IsHighlighted { get; set; }
}
