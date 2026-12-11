# Orleans 2인 협동 턴제 카드게임 서버

두 사람이 한 방에서 **일반 → 엘리트 → 보스** 전투를 이어 가는 협동 덱 빌딩 게임의 서버입니다.
차례, 에너지, 카드 효과, 전투·보상 전환 같은 게임 규칙은 클라이언트가 아니라 **서버가 판정**합니다.

> **현재 단계** — Orleans와 ASP.NET Core를 실습으로 익히면서 게임 규칙을 직접 입력·검증하고 있습니다.
> 상태는 메모리에만 있고 Silo 하나(localhost 클러스터)로 실행합니다.
> 학습 순서와 실습 기록은 [`docs/learning`](./docs/learning)에 있습니다.

## 기술 스택

- C# · .NET 10 (SDK `10.0.404`, `global.json`으로 고정)
- ASP.NET Core Minimal API
- Microsoft Orleans 9.2.1 (`UseLocalhostClustering`, API와 Silo를 한 프로세스에서 실행)

## 코드 위치

| 경로 | 내용 |
|---|---|
| [`Practice/HttpBasics/Program.cs`](./Practice/HttpBasics/Program.cs) | HTTP API. 요청을 `GetGrain<IRoomGrain>(roomId)`로 해당 방에 전달 |
| [`Practice/HttpBasics/RoomGrain.cs`](./Practice/HttpBasics/RoomGrain.cs) | 방 하나 = Grain 하나. 참가자·준비·차례·손패·덱·체력·방어도·전투 단계를 관리 |
| [`Prototype/`](./Prototype) | 초기 `RunGrain` 프로토타입 (방 생성·입장) |
| [`docs/`](./docs) | 게임 기획서, 서버 기술 스택 정리 |

## 설계 포인트

1. **방 단위 상태 분리** — 방 ID를 키로 `RoomGrain` 하나가 그 방의 상태를 모두 가집니다. 다른 방의 상태와 섞이지 않고, 같은 방에 들어오는 요청은 Grain이 하나씩 처리합니다.
2. **서버 권위 판정** — 현재 차례인지, 그 카드를 손에 들고 있는지, 에너지(턴당 3, 카드당 1)가 남았는지를 `RoomGrain`이 검사한 뒤에만 카드 효과를 적용합니다. 조건이 맞지 않으면 API는 `409 Conflict`를 돌려줍니다.
3. **늦은 요청 거절** — 카드 사용과 턴 종료 요청은 `battleNumber`·`turnCount`를, 보상 요청은 `battleNumber`를 함께 보냅니다. 서버의 현재 값과 다르면 지난 턴에 보낸 요청으로 보고 거절합니다.
4. **중복 요청 방어** — 카드 사용 요청은 `requestId`별 처리 결과를 기억합니다. 같은 요청을 다시 보내면 이전 결과를 돌려주고 효과를 다시 적용하지 않으며, 같은 `requestId`에 다른 입력이 오면 거절합니다.

## 판 진행 단계 (`RoomPhase`)

```
Waiting ──(두 사람 준비 · 방장 시작)──▶ InBattle
InBattle ──(일반·엘리트 승리)──▶ Reward ──(두 사람 모두 선택)──▶ InBattle (다음 전투)
InBattle ──(보스 승리)──▶ Won
InBattle ──(두 사람 모두 체력 0)──▶ Lost
```

적 체력은 일반 24, 엘리트 40, 보스 60입니다. 두 사람이 차례를 마치면 적이 공격하고, 방어도만큼 피해를 줄입니다. 덱이 비면 버린 카드를 다시 씁니다.

## API

| 메서드 | 경로 | 본문 / 쿼리 | 설명 |
|---|---|---|---|
| GET | `/health` | | 상태 확인 |
| GET | `/rooms/{id}` | | 인원, 단계, 현재 차례, 턴 번호, 에너지, 적 체력 |
| GET | `/rooms/{id}/hand` | `?playerId=` | 현재 차례 플레이어의 손패 |
| GET | `/rooms/{id}/block` | `?playerId=` | 플레이어 체력·방어도 |
| POST | `/rooms/{id}/join` | `{ playerId }` | 입장 (정원 2명, 초과 시 409) |
| POST | `/rooms/{id}/ready` | `{ playerId, isReady }` | 준비 상태 변경 |
| POST | `/rooms/{id}/start` | `{ playerId }` | 방장만, 두 사람 모두 준비했을 때 시작 |
| POST | `/rooms/{id}/play-card` | `{ playerId, battleNumber, turnCount, cardId, requestId }` | 카드 사용 |
| POST | `/rooms/{id}/end-turn` | `{ playerId, battleNumber, turnCount }` | 턴 종료 |
| POST | `/rooms/{id}/reward` | `{ playerId, battleNumber, choice }` | 보상 선택 (`0` 건너뛰기, `1~3` 공격·방어·강공격 카드) |

조건이 맞지 않는 POST 요청은 `409 Conflict`, 필수 값이 비면 `400 Bad Request`를 돌려줍니다.

## 실행

```powershell
dotnet run --project .\Practice\HttpBasics --launch-profile http
# http://localhost:5080
```

```powershell
$base = 'http://localhost:5080'
Invoke-RestMethod -Method Post "$base/rooms/1/join" -ContentType 'application/json' -Body '{"playerId":"A"}'
Invoke-RestMethod -Method Post "$base/rooms/1/join" -ContentType 'application/json' -Body '{"playerId":"B"}'
curl.exe -i -X POST "$base/rooms/1/join" -H "Content-Type: application/json" -d '{\"playerId\":\"C\"}'   # 409
```

## 직접 확인한 것

요청을 직접 보내 다음이 거절되는 것을 확인했습니다.

- 정원(2명)을 넘는 3번째 입장
- 이미 사용한 카드를 다시 사용하는 요청

## 다음 단계

- 다수 동시 접속 부하 테스트 (같은 방·여러 방에 동시 요청)
- 턴 종료·보상 요청에도 `requestId` 적용
- 서버 발급 게스트 토큰으로 호출자 확인 (지금은 요청 본문의 `playerId`를 그대로 사용)
- PostgreSQL에 판 상태 저장, 서버 재시작 후 복구
