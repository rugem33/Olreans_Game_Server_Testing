# 직접 치는 C# · ASP.NET Core · Orleans 실습

저장소 루트에서 시작한다. 아래 코드는 `Practice` 아래에 직접 입력한다. 각 단계에서 기대 결과를 확인한 뒤 진행한다.

## 1. C#에서 정원 규칙 만들기

```powershell
dotnet new console -o Practice/RoomRules -f net10.0
```

`Practice/RoomRules/Program.cs`를 다음 코드로 바꾼다.

```csharp
var room = new Room();
Console.WriteLine(room.Join());
Console.WriteLine(room.Join());
Console.WriteLine(room.Join());
Console.WriteLine(room.Count);

class Room
{
    public int Count { get; private set; }

    public bool Join()
    {
        if (Count >= 2)
            return false;

        Count++;
        return true;
    }
}
```

`dotnet run --project Practice/RoomRules`를 실행한다. `True`, `True`, `False`, `2`가 순서대로 나와야 한다. 정원을 3으로 바꿔보고, 세 번째 호출과 마지막 숫자가 어떻게 바뀌는지 확인한다.

## 2. ASP.NET Core로 HTTP 요청 받기

```powershell
dotnet new web -o Practice/RoomApi -f net10.0
```

`Practice/RoomApi/Program.cs`를 다음 코드로 바꾼다.

```csharp
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();
```

첫 번째 PowerShell 창에서 서버를 실행한다.

```powershell
dotnet run --project Practice/RoomApi -- --urls http://localhost:5080
```

두 번째 PowerShell 창에서 `Invoke-RestMethod http://localhost:5080/health`를 실행한다. `status`에 `ok`가 나오면 요청이 `MapGet`에 도착한 것이다. 다음 단계 전에 서버를 `Ctrl+C`로 멈춘다.

## 3. Orleans에 방 규칙 연결하기

```powershell
dotnet add Practice/RoomApi/RoomApi.csproj package Microsoft.Orleans.Server --version 9.2.1
```

`Practice/RoomApi/RoomGrain.cs`를 만들어 다음 코드를 입력한다. 1단계의 정원 검사를 `JoinAsync`로 옮긴 형태다.

```csharp
using Orleans;

public interface IRoomGrain : IGrainWithStringKey
{
    Task<bool> JoinAsync();
    Task<int> GetCountAsync();
}

public class RoomGrain : Grain, IRoomGrain
{
    private int _count;

    public Task<bool> JoinAsync()
    {
        if (_count >= 2)
            return Task.FromResult(false);

        _count++;
        return Task.FromResult(true);
    }

    public Task<int> GetCountAsync() => Task.FromResult(_count);
}
```

`Program.cs` 맨 위에 `using Orleans;`를 추가한다. `builder.Build()` 앞에 아래 줄을 넣어 로컬 Silo를 설정한다.

```csharp
builder.UseOrleans(silo => silo.UseLocalhostClustering());
```

`app.Run()` 앞에 두 API를 추가한다.

```csharp
app.MapPost("/rooms/{id}/join", async (string id, IGrainFactory grains) =>
{
    var room = grains.GetGrain<IRoomGrain>(id);
    bool joined = await room.JoinAsync();
    return joined ? Results.Ok() : Results.Conflict();
});

app.MapGet("/rooms/{id}", async (string id, IGrainFactory grains) =>
{
    var room = grains.GetGrain<IRoomGrain>(id);
    return Results.Ok(new { players = await room.GetCountAsync() });
});
```

2단계 실행 명령으로 서버를 다시 실행하고 다른 창에서 입력한다.

```powershell
curl.exe -i -X POST http://localhost:5080/rooms/alpha/join
curl.exe -i -X POST http://localhost:5080/rooms/alpha/join
curl.exe -i -X POST http://localhost:5080/rooms/alpha/join
Invoke-RestMethod http://localhost:5080/rooms/alpha
Invoke-RestMethod http://localhost:5080/rooms/beta
```

입장 상태 코드는 `200 → 200 → 409`이고, 조회는 `alpha`가 2명, `beta`가 0명이다. 이 실습에서는 문자열 ID로 직접 방을 호출하며, 참가자 수만 저장한다.

`JoinAsync` 내부의 계산은 즉시 끝나므로 `Task.FromResult`를 쓴다. API에서는 Grain의 응답을 기다리므로 람다에 `async`를 붙이고 호출 앞에 `await`를 쓴다.

## 직접 풀어보기

1. 정원을 3명으로 바꾼다. 같은 방에 세 번째 요청은 성공하고 네 번째는 `409`인지 확인한다.
2. `LeaveAsync`를 인터페이스와 클래스에 추가하고 `POST /rooms/{id}/leave`에 연결한다. 빈 방에서 퇴장을 요청해도 인원이 음수가 되지 않아야 한다.
3. 서버를 재시작하고 `alpha`를 조회한다. 결과가 0명으로 돌아오는지 확인한다.
