using BackEnd.Hubs;
using BackEnd.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .WithOrigins(
                "http://localhost:8081",
                "http://127.0.0.1:8081",
                "http://localhost:8082",
                "http://127.0.0.1:8082",
                "http://localhost:4200",
                "http://127.0.0.1:4200")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});
builder.Services.Configure<OddsAggregationOptions>(builder.Configuration.GetSection("OddsAggregation"));
builder.Services.AddSingleton<OddsAggregationService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<OddsAggregationService>());
builder.Services.AddSingleton<IOddsBroadcaster>(sp => sp.GetRequiredService<OddsAggregationService>());

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseHttpsRedirection();
app.UseCors("Frontend");

app.MapGet("/api/odds", (OddsAggregationService service) => Results.Ok(service.GetAllBestOdds().Select(s => new
{
    s.MatchId,
    s.Provider,
    s.MarketType,
    s.Odds,
    s.Timestamp
})));

app.MapGet("/api/odds/{matchId}", (string matchId, OddsAggregationService service) =>
{
    var rows = service.GetBestOddsForMatch(matchId);
    return Results.Ok(rows.Select(s => new
    {
        s.MatchId,
        s.Provider,
        s.MarketType,
        s.Odds,
        s.Timestamp
    }));
});

app.MapPost("/api/odds/test", (OddsUpdate update, OddsAggregationService service) =>
{
    service.ReceiveUpdate(update);
    return Results.Accepted();
});

app.MapHub<OddsHub>("/hubs/odds");

app.Run();

internal record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
