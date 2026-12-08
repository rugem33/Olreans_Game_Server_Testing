using Orleans;

var builder = WebApplication.CreateBuilder(args);
builder.UseOrleans(silo => silo.UseLocalhostClustering());
var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok"}));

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

app.MapGet("/rooms/{id}", async(string id, IGrainFactory grains) =>
{
    var room = grains.GetGrain<IRoomGrain>(id);
    int players = await room.GetCountAsync();
    bool started = await room.HasStartedAsync();

    return Results.Ok(new { roomId = id, players, started});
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


app.Run();

record CheckSpaceRequest(int CurrentPlayers, int Capacity);
record JoinRoomRequest(string PlayerId, bool IsReady);
