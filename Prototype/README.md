# 실습 1 — HTTP로 두 자리 방 만들기

저장소 루트에서 실행한다.

```powershell
dotnet run --project Prototype --urls http://localhost:5080
```

다른 PowerShell 창에서 방을 만들고 참가자 수를 확인한다.

```powershell
$base = 'http://localhost:5080'
$room = Invoke-RestMethod -Method Post "$base/runs"
Invoke-RestMethod "$base/runs/$($room.runId)"
Invoke-RestMethod -Method Post "$base/runs/$($room.runId)/join"
Invoke-RestMethod "$base/runs/$($room.runId)"
curl.exe -i -X POST "$base/runs/$($room.runId)/join"
```

조회 결과는 처음에 1명, 입장 후 2명이다. 마지막 명령은 `409 Conflict`를 받는다. 같은 ID로 다시 조회하면 2명이다. 서버를 재시작하면 기존 ID는 `404 Not Found`가 된다. 이 실습은 참가자 수만 세므로, 각각의 요청을 별개의 입장 시도로 취급한다.

1. `Program.cs`의 `MapPost`가 HTTP 요청을 받는다. `GetGrain<IRunGrain>(id)`로 판의 참조를 얻고, `await`로 처리 결과를 기다린다.
2. `RunGrain.cs`의 인터페이스는 호출 가능한 기능을 선언한다. 클래스는 참가자 수를 메모리에 저장한다.
3. `JoinAsync` 안에서는 참가자 수를 바로 계산하므로 `Task.FromResult`로 결과를 반환한다. 호출하는 API에서는 Grain의 응답을 기다리므로 `await`를 쓴다.

### 직접 해보기

방 정원을 3명으로 바꿔 세 번째 입장은 성공하고 네 번째 입장은 거절되게 해본다. 입장 성공을 표현하는 값이 Grain과 API 양쪽에 어떻게 연결되어 있는지 확인한다.
