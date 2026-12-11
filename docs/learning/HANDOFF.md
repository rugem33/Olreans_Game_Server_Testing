# Orleans 게임 서버 작업 인수인계

## 프로젝트와 실행

2인 협동 턴제 덱 빌딩 게임이다. 현재는 서버 구현에 필요한 기술을 익히는 로컬 메모리 실습 단계다. 작업 브랜치는 `main`이다. 프로젝트 대상은 `net10.0`이며 `global.json`에서 SDK `10.0.404`를 지정한다.

```powershell
dotnet --version
dotnet run --project .\Practice\HttpBasics --launch-profile http
```

HTTP 주소는 `http://localhost:5080`이다. VS Code C# Dev Kit에서 F5로 실행할 때는 `HttpBasics`를 선택한다. 요청은 별도 PowerShell 터미널에서 보낸다. Windows PowerShell 5.1에서는 HTTP 실패 상태와 본문을 함께 확인할 때 `curl.exe -i`를 사용한다.

## 현재 코드

- [Program.cs](../../Practice/HttpBasics/Program.cs)는 ASP.NET Core Minimal API다. [RoomGrain.cs](../../Practice/HttpBasics/RoomGrain.cs)는 방별 참가자·턴·손패·전투를 관리한다.
- 일반 → 엘리트 → 보스 전투와 중간 보상, 승패 상태까지 연결했다. 카드 사용과 턴 종료는 전투 번호와 턴 번호를 검사한다. 보상은 전투 번호를 검사한다.
- 20차 실습 코드까지 반영했다. 카드 사용은 `requestId`로 처리 결과를 기억한다. 턴 종료와 보상에는 아직 `requestId`가 연결되지 않았다.
- [공부 순서](./튜토리얼%20순서.md), [서버 실습](./hands-on-tutorial.md), [게임 기획서](../orleans-game-server-planning-template.md), [기술 스택](../server-technology-stack.md)을 참고한다. 실제 서버의 영속 저장은 PostgreSQL 계획이다. 현재 실습은 Silo 하나와 메모리 상태로 진행한다.

## 이어서 할 일

1. 21차 실습은 카드에 적용한 요청 재시도 처리를 턴 종료와 보상으로 확장하는 단계다. 같은 요청 ID와 입력을 재전송하면 기존 결과를 반환하고, 같은 ID로 입력을 바꾸면 거절하는 흐름을 검증한다.
2. 반복 입력을 줄일 PowerShell 요청 스크립트와 서버 로그를 논의했다. 스크립트는 매번 새 방에서 두 사람 입장·준비·시작을 자동화하고, 선택적으로 상태 코드와 턴 번호를 검증하는 구상이다. 서버 로그는 `ILogger`로 처리 결과와 거절 이유를 확인하는 구상이다. 사용자가 구현 시점을 정한다.

사용자는 실습 코드를 직접 입력하며 배우고 싶어 한다. 다음 실습을 요청받으면 넣을 파일과 위치, 입력할 코드, 예상 결과를 단계별로 안내한다. 실습을 바탕으로 한 실제 게임 서버 구현은 이후 단계다.
