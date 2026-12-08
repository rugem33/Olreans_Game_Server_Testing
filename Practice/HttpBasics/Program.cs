var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok"}));

app.MapPost("/rooms/check-space", (CheckSpaceRequest request) =>
{
    if (request.Capacity < 1 || request.CurrentPlayers < 0) return Results.BadRequest(new { message = "인원 또는 정원이 올바르지 않습니다."});

    if(request.CurrentPlayers >= request.Capacity) return Results.Ok(new { hasSpace = false });
    return Results.Ok(new { hasSpace = true});
});

app.Run();

record CheckSpaceRequest(int CurrentPlayers, int Capacity);
