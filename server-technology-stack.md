# Orleans 게임 서버 기술 스택

2인 협동 턴제 덱 빌딩 게임의 첫 서버는 **C#/.NET 앱 하나에 ASP.NET Core와 Orleans Silo 하나를 함께 실행하고, PostgreSQL에 판 상태를 저장**한다.

## 채택 기술과 이유

| 역할 | 기술 | 채택 이유와 장점 |
|---|---|---|
| 언어와 실행 환경 | C# / .NET | API와 Grain을 같은 프로세스에서 실행한다. 피해량과 승패 판정은 일반 C# 코드로 작성해 서버 실행 없이 검증할 수 있다. |
| 외부 API | ASP.NET Core Minimal API / HTTP / JSON | 게스트 토큰을 검증하고 초대·준비·카드 사용 요청을 처리한다. 게임 화면이 없어도 HTTP 요청으로 두 플레이어의 흐름을 검증할 수 있다. 상대 행동은 5초마다 상태를 조회해 반영한다. |
| 판 상태와 요청 처리 | Microsoft Orleans / `RunGrain(runId)` | 한 판의 참가자·턴·덱·보상을 같은 Grain이 소유한다. 기본 요청 처리 방식으로 한 판의 변경을 순서대로 처리한다. Silo가 늘어나면 여러 판을 분산해 실행할 수 있다. |
| 활성 상태 조회 | `RunGrain` 메모리 | 활성 상태의 손패·체력·턴 조회를 메모리에서 처리해 판 전체의 반복 조회를 줄인다. |
| 영속 저장 | PostgreSQL / Orleans ADO.NET Persistence / Npgsql | Orleans가 제공하는 PostgreSQL 상태 저장 기능을 사용한다. 재시작 후 턴, 실제 카드 더미 순서, 보상 후보와 선택 결과, 재접속 기한을 복원할 수 있다. 초대 코드와 `runId` 매핑도 같은 DB의 별도 테이블에서 조회할 수 있다. |

## 요청과 저장 흐름

```text
게임 클라이언트 A·B
  ↕ HTTP / JSON
ASP.NET Core API ── 초대 코드 조회 ── PostgreSQL
  ↕ 인증된 playerId와 요청 전달
Orleans Silo → RunGrain → C# 전투 규칙
                  ↕ 판 상태와 요청 처리 기록 저장·복원
               PostgreSQL
```

카드 사용이 승인되면 `RunGrain`은 변경된 판 상태와 `requestId` 처리 결과를 같은 상태로 저장하고, 저장이 성공한 뒤 응답한다. 응답이 유실되어 같은 요청이 다시 와도 저장된 결과를 찾아 카드 효과를 한 번만 적용할 수 있다.

## 대안 비교

| 후보 | 이 프로젝트의 선택 근거 |
|---|---|
| FastAPI | Python으로 HTTP API를 만들 때 적합하다. ASP.NET Core를 쓰면 .NET 앱 안에서 Orleans를 바로 호출할 수 있어 별도 Python 서비스와 서비스 간 호출을 줄인다. |
| MySQL / MariaDB | Orleans ADO.NET 상태 저장을 지원하며 현재 요구를 충족한다. 이번에는 PostgreSQL과 Npgsql을 기준으로 저장소와 초대 코드 테이블을 구성한다. 세 DB의 성능 우위는 이번 선택의 근거로 삼지 않았다. |
| SQLite | 별도 DB 서버 없이 로컬 파일을 쓸 수 있다. Orleans 공식 ADO.NET 상태 저장 지원 목록에 SQLite가 없으므로, PostgreSQL을 쓰면 판 저장과 복구에 기존 공급자를 활용할 수 있다. |
| MongoDB | 판 상태처럼 중첩된 데이터를 문서로 저장할 수 있다. 현재는 `runId` 단위로 판 전체를 복원하고 초대 코드를 조회하므로, PostgreSQL 하나로 필요한 접근을 처리한다. |
| Redis / Memcached | 여러 프로세스가 공유하는 조회용 캐시에 사용할 수 있다. 현재의 화면 조회는 활성 Grain 메모리로 처리한다. 공유 조회가 실제 병목으로 측정되면 캐시를 검토한다. |

PostgreSQL 설정에는 Orleans ADO.NET 기본 스크립트와 상태 저장 스크립트를 사용한다. [ADO.NET 데이터베이스 설정](https://learn.microsoft.com/en-us/dotnet/orleans/host/configuration-guide/adonet-configuration) · [Grain 상태 저장](https://learn.microsoft.com/en-us/dotnet/orleans/grains/grain-persistence)

게임 규칙과 복구 정책은 [게임 서버 기획서](./orleans-game-server-planning-template.md)에 기록한다.
