using Orleans;

var builder = WebApplication.CreateBuilder(args);
builder.UseOrleans(silo => silo.UseLocalhostClustering());
var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.Use(async (context, next) =>
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        await next(context);

        app.Logger.LogInformation("{Method} {Path} {StatusCode} {ElapsedMs:F1}ms",
        context.Request.Method, context.Request.Path, context.Response.StatusCode, 
        System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    });
}

app.MapGet("/health", () => Results.Ok(new { status = "ok"}));

app.MapGet("/rooms/{id}", async(string id, IGrainFactory grains) =>
{
    var room = grains.GetGrain<IRoomGrain>(id);
    int players = await room.GetCountAsync();
    RoomPhase phase = await room.GetPhaseAsync();
    string? currentPlayer = await room.GetCurrentPlayerAsync();
    int turnCount = await room.GetTurnCountAsync();
    int energy = await room.GetEnergyAsync();
    int enemyHealth = await room.GetEnemyHealthAsync();
    int battleNumber = await room.GetBattleNumberAsync();

    return Results.Ok(new 
    {
        roomId = id, 
        players, 
        phase = phase.ToString(), 
        currentPlayer, 
        turnCount,
        energy,
        enemyHealth,
        battleNumber,
    });
});

app.MapGet("/rooms/{id}/hand", async(string id, string playerId, IGrainFactory grains) =>
{
    var room = grains.GetGrain<IRoomGrain>(id);
    int[] cardIds = await room.GetHandAsync(playerId);

    return Results.Ok(new { cardIds });
});

app.MapGet("/rooms/{id}/block", async (string id, string playerId, IGrainFactory grains) =>
{
    var room = grains.GetGrain<IRoomGrain>(id);
    int health = await room.GetHealthAsync(playerId);
    int block = await room.GetBlockAsync(playerId);

    return Results.Ok(new { playerId, health, block });
});

app.MapGet("/rooms/{id}/deck", async(string id, string playerId, IGrainFactory grains) =>
{
    var room = grains.GetGrain<IRoomGrain>(id);
    DeckCardDto[] deck = await room.GetDeckAsync(playerId);
    return Results.Ok(new { deck });
});



app.MapPost("/rooms/check-space", (CheckSpaceRequest request) =>
{
    if (request.Capacity < 1 || request.CurrentPlayers < 0) return Results.BadRequest(new { message = "인원 또는 정원이 올바르지 않습니다."});

    if(request.CurrentPlayers >= request.Capacity) return Results.Ok(new { hasSpace = false });
    return Results.Ok(new { hasSpace = true});
});

app.MapPost("/rooms/{id}/join", async (
    string id, JoinRoomRequest request, IGrainFactory grains) =>
{
    if(string.IsNullOrWhiteSpace(request.PlayerId)) return Results.BadRequest(new { message = "플레이어 ID를 입력하세요."});

    var room = grains.GetGrain<IRoomGrain>(id);
    bool joined = await room.TryJoinAsync(request.PlayerId);

    return joined ? Results.Ok(new { joined = true, message = "입장 성공"}) : Results.Conflict(new { joined = false, message = "입장 실패"});
});

app.MapPost("/rooms/{id}/ready", async (string id, JoinRoomRequest request, IGrainFactory grains) =>
{
    var room = grains.GetGrain<IRoomGrain>(id);
    bool updated = await room.SetReadyAsync(request.PlayerId, request.IsReady);

    return updated ? Results.Ok() : Results.Conflict();
});

app.MapPost("/rooms/{id}/start", async (string id, JoinRoomRequest request, IGrainFactory grains) =>
{
    var room = grains.GetGrain<IRoomGrain>(id);
    bool started = await room.TryStartAsync(request.PlayerId);

    return started ? Results.Ok() : Results.Conflict();
});

app.MapPost("/rooms/{id}/end-turn", async (string id, EndTurnRequest request, IGrainFactory grains) =>
{
    if(request.RequestId == Guid.Empty) return Results.BadRequest(new { message = "requestId를 입력하세요." });
    var room = grains.GetGrain<IRoomGrain>(id);
    bool ended = await room.TryEndTurnAsync(request.PlayerId, request.BattleNumber, request.TurnCount, request.RequestId);

    return ended ? Results.Ok() : Results.Conflict();
});

app.MapPost("/rooms/{id}/play-card", async (string id, PlayCardRequest request, IGrainFactory grains) =>
{
    if(request.RequestId == Guid.Empty) return Results.BadRequest(new { message = "requestId를 입력하세요." });
    var room =grains.GetGrain<IRoomGrain>(id);
    bool played = await room.TryPlayCardAsync(request.PlayerId, request.BattleNumber, request.TurnCount, request.CardId, request.RequestId);

    return played ? Results.Ok() : Results.Conflict();
});

app.MapPost("/rooms/{id}/reward", async (string id, RewardRequest request, IGrainFactory grains) =>
{
    if(request.RequestId == Guid.Empty) return Results.BadRequest(new { message = "requestId를 입력하세요." });
    var room = grains.GetGrain<IRoomGrain>(id);
    bool confirmed = await room.TryChooseRewardAsync(request.PlayerId, request.BattleNumber, request.Choice, request.RequestId);

    return confirmed ? Results.Ok() : Results.Conflict();
});




app.Run();

record CheckSpaceRequest(int CurrentPlayers, int Capacity);
record JoinRoomRequest(string PlayerId, bool IsReady);

record PlayCardRequest(string PlayerId, int BattleNumber, int TurnCount, int CardId, Guid RequestId);

record EndTurnRequest(string PlayerId, int BattleNumber, int TurnCount, Guid RequestId);

record RewardRequest(string PlayerId, int BattleNumber, int Choice, Guid RequestId);


[GenerateSerializer]
public sealed record DeckCardDto(
    [property: Id(0)] int CardId,
    [property: Id(1)] string Kind);