namespace BackEnd.Services;

public record OddsUpdate(
    string MatchId,
    string Provider,
    string MarketType,
    decimal Odds,
    DateTime Timestamp);

public record OddsSnapshot(
    string MatchId,
    string Provider,
    string MarketType,
    decimal Odds,
    DateTime Timestamp);
