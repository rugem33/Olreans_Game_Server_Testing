using Orleans;

var builder = WebApplication.CreateBuilder(args);
builder.UseOrleans(silo => silo.UseLocalhostClustering());
var app = builder.Build();

app.MapPost("/runs", async (IGrainFactory grains) =>
{
    var id = Guid.NewGuid();
    var run = grains.GetGrain<IRunGrain>(id);
    await run.CreateAsync();
    return Results.Created($"/runs/{id}", new { runId = id, players = 1 });
});

app.MapPost("/runs/{id:guid}/join", async (Guid id, IGrainFactory grains) =>
{
    var run = grains.GetGrain<IRunGrain>(id);
    return await run.JoinAsync() switch
    {
        0 => Results.NotFound(),
        2 => Results.Ok(new { players = 2 }),
        _ => Results.Conflict(new { error = "Room is full" })
    };
});

app.MapGet("/runs/{id:guid}", async (Guid id, IGrainFactory grains) =>
{
    var players = await grains.GetGrain<IRunGrain>(id).GetPlayerCountAsync();
    return players == 0 ? Results.NotFound() : Results.Ok(new { runId = id, players });
});

app.Run();
