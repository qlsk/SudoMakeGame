# TODO: 2026-12-24 플레이 피드백

> 직접 플레이하며 나온 피드백을 정리하고, 질문으로 확정한 규칙을 [GDD.md](GDD.md)와 [FeatureChecklist.md](FeatureChecklist.md)에 반영했습니다. 규칙은 GDD가 기준이고, 여기에는 할 일과 손댈 곳만 적습니다.
>
> 순서는 의존 관계 기준입니다. 공통 기반(숫자 표기, 공지, 스크롤)을 먼저 만들어 두면 뒤 항목이 그걸 그대로 씁니다.

## 확정한 결정

| 피드백 | 확정한 규칙 | GDD |
| --- | --- | --- |
| docs 안에 README.txt와 게임 설명 | 처음 루트에는 `docs/`와 `option`만. `docs/README.txt`를 읽으면 `code`가 생김. `docs/GUIDE.txt`는 처음부터 보임 | 2장, 9장 |
| 코드가 가득 차면 타이핑 안 됨 | 한계치면 키 입력을 완전히 무시(소스, 몰입, 카페인, 버그, 부채, 총 타이핑 모두 그대로). 공지 `코드가 가득 찼습니다.` | 3.1 |
| build 해금 조건 → stats 확인 | `stats`를 처음 실행하면 `build`가 생김. 누적 코드 30 조건은 없앰 | 3장 표, 5장, 8.2 |
| build 시간 낮추기 | 미니게임 20초 → 5초, 인디 10분 → 1분. 중형·AAA는 그대로 | 8.6 |
| release도 프로그램으로 | pane을 차지. 예상 수익·팬을 실시간 표시, Enter로 배포, 결과 표 유지, Ctrl + X로 나감 | 3.4 |
| 터미널 강화로 마우스 해금 | `upgrade` 장비 `마우스`. 터미널 지식으로 열림, 돈 100 + 패키지 3, 최대 1레벨, 패널티 없음. AI pane은 클릭해도 활성 pane이 되지 않음 | 2장, 8.4 |
| 숫자 수학적 표기 | 1,000부터 유효숫자 3자리, `k`·`M`·`B`·`T`, 버림 | 2장 숫자 표기 |
| learn·upgrade 상단 정보 표기 X | 아스키 아트 옆의 재화 값과 `배운 지식 n / 26`을 뺌. 효과 줄의 `~ 해금` 문구와 부족 안내는 그대로 둠 | 3장 learn과 upgrade의 화면 |
| option 프로그램 | 타건음 켜기/끄기, 볼륨(0~100, 10 단위), 로그아웃, 게임 종료. 처음부터 있고 포맷해도 남음. 설정은 PC에 저장 | 3.10 |
| 키보드 타건음 | 모든 키 입력(셸, 부팅 화면, 모든 프로그램). 입력이 무시돼도 남. 샘플 여러 개 무작위 | 2장 |
| 공지 텍스트 | 셸은 출력에 한 줄. 프로그램은 상태 줄 아랫줄에 5초 | 2장 공지 |
| PgUp / PgDn 스크롤 | 활성 pane 출력을 한 화면씩. 위로 올려 둔 동안 새 출력이 와도 자리 유지, 글자를 입력하면 맨 아래로 | 2장 |
| Ctrl + Shift + Tab | 이전 pane으로 포커스 | 2장, 9장 README |
| pane이 하나면 테두리 강조 X | pane 1개일 때는 활성 테두리 색을 쓰지 않음 | 2장 |
| code·build의 갱신 시점 | 코드(또는 한계치)가 바뀔 때만 상태 줄과 규모 목록을 다시 그림 | 3.1, 3.3 |

## 할 일

### 1. 바로 고칠 수 있는 것

- [x] **빌드 시간**: `Assets/11.Data/BalanceData.asset`의 미니게임 `_buildSeconds` 20 → 5, 인디 600 → 60. 밸런스 테스트가 이 값을 쓰면 함께 고침
- [x] **build 해금 조건**: `UnlockRules`에서 누적 코드 30 대신 `stats` 첫 실행. 실행 여부를 `GameState`에 기록하고 저장 데이터에 넣음. 포맷하면 초기화(포맷 뒤 `stats`를 다시 실행해야 `build`가 돌아옴). 예전 저장은 이미 `build`가 있으면 실행한 것으로 봄
- [x] **pane 1개면 테두리 강조 X**: `TerminalPane`/`TerminalManager`에서 pane 수가 1이면 활성 테두리 색을 끔
- [x] **Ctrl + Shift + Tab**: `InputHandler`·`TerminalManager`에 이전 pane 포커스 추가. Ctrl + Tab과 같은 화면 위치 순서를 거꾸로 돌고, AI pane은 건너뜀
- [x] **learn·upgrade 상단 정보 제거**: `LearnScreen`, `UpgradeScreen`의 아스키 아트 옆 재화 값과 `배운 지식 n / 26`

### 2. 공통 기반

- [x] **숫자 축약 표기**: `TerminalFormat.Number`에 k·M·B·T 축약(유효숫자 3자리, 버림)을 넣고, 게임 화면의 숫자가 모두 이 함수를 거치는지 확인. `CodeProgram.ShowStatus`처럼 `{0:N0}`을 직접 쓰는 곳을 바꿈. 소수점이 필요한 1,000 미만 값은 지금 표시를 유지
- [x] **공지**: 셸 pane은 출력에 한 줄, 프로그램 pane은 상태 줄 아랫줄에 5초. 공지할 일은 프로그램 생김(`ProgramInstaller`), 한계치 처음 도달(`GameState.LimitReached`, 체크리스트 4장의 남은 경고 출력), 코드 가득 참. 상태 줄 아랫줄 자리는 `TerminalPane.prefab`에서 Unity Editor로 추가
- [x] **PgUp / PgDn 스크롤**: 활성 pane의 출력과 프로그램 화면을 한 화면씩 스크롤. 맨 아래가 아닐 때는 새 출력에 따라 내려가지 않고, 글자를 입력하면 맨 아래로 복귀. `InputHandler`의 액션은 `InputSystem_Actions.inputactions`에 추가 (구현: 기존 InputHandler처럼 `Keyboard.current`로 직접 읽음)

### 3. 프로그램 동작 변경

- [x] **code: 가득 차면 입력 무시**: `CodeProgram.HandleKey`에서 코드가 한계치면 `WriteCode`·소스 쓰기를 하지 않고 공지만 띄움. 몰입·카페인·버그·총 타이핑이 `WriteCode` 안에서 바뀌므로 함께 막히는지 테스트로 확인
- [x] **code: 상태 줄은 코드가 바뀔 때만**: 지금은 `Tick`마다 값을 비교함. `GameState`에 코드·한계치 변경 알림을 두고 구독해서 그때만 `ShowStatus`. 프로그램이 끝나면 구독 해제
- [x] **build: 코드가 바뀔 때 화면 갱신**: 규모 목록의 보유·필요 코드와 살 수 있는지 표시를 같은 알림으로 다시 그림
- [x] **release를 프로그램으로**: `ReleaseProgram`이 바로 끝나지 않고 pane을 차지. 위쪽에 보유 패키지·쓸 위시리스트·예상 수익·예상 팬을 실시간으로, Enter로 배포, 마지막 결과 표를 아래쪽에 유지. 예상값은 `ReleaseResult`의 계산을 실제로 배포하지 않고 쓸 수 있게 나눔. AI 배포(`AgentReleaseProgram`)는 그대로

### 4. 파일 시스템

- [x] **docs/ 폴더**: `VirtualFileSystem`에서 루트에 `docs/`를 만들고 `README.txt`를 그 안으로 옮김. `GUIDE.txt` 원문(GDD 9장)을 `docs/`에 추가. `code` 해금은 `docs/README.txt` 열람으로 바꿈. 예전 저장을 불러와도 같은 구조가 되는지 확인
- [x] **GDD 6.3 예시처럼 `ls -a` 결과에 `docs/`가 보이는지** 확인

### 5. 새 기능

- [x] **upgrade 마우스**: `UpgradeType`에 `Mouse` 추가(저장 데이터 호환을 위해 열거형 끝에), `BalanceData`에 장비 항목(터미널 지식, 돈 100 + 패키지 3, 최대 1레벨, 패널티 없음). 사면 `Lv.1 (최대)`로 표시. 산 뒤에만 pane 클릭으로 활성 pane 전환, AI pane은 제외. 포맷하면 초기화 (구현: 다른 최대 레벨 항목처럼 `Lv.1` + 비용 칸 `MAX`)
- [x] **option 프로그램**: `ProgramNames`에 `option`, 처음부터 루트에 두고 포맷해도 남김. 번호 메뉴(타건음 / 볼륨 / 로그아웃 또는 `시작 메뉴로` / 게임 종료). 설정은 진행 데이터가 아니라 PC에 저장
  - 로그아웃: 저장 → 모든 pane 닫기 → `BootProgram` 시작 메뉴. 계정이면 로그인 정보 삭제(`Account.SignOutAsync`), 로컬이면 그대로
  - 게임 종료: 종료할 때 저장 규칙(마지막 저장 5초 대기)을 따른 뒤 종료
- [x] **키보드 타건음**: 사운드 파일 여러 개를 라이선스와 출처 파일(`Licenses/`)과 함께 추가. `--- Manager ---` 아래에 오디오를 맡는 오브젝트를 Unity Editor에서 추가(추가하면 CLAUDE.md의 씬 구성 목록도 갱신). 키를 누를 때마다 무작위 샘플 재생, 길게 눌러도 한 번. `option`의 켜기/끄기와 볼륨 반영 (구현: `Assets/09.Audio/Typing`의 CC0 녹음 23개, 오브젝트 이름 `SoundManager`)

### 6. 마무리

- [x] 바뀐 규칙마다 Edit Mode 테스트 추가·수정 (해금 조건, 숫자 표기, 가득 찬 코드, release 예상값, 마우스 업그레이드, 저장 호환)
- [x] 플레이 모드에서 처음부터 `docs/README.txt` → `code` → `stats` → `build` → `release` 흐름 확인
- [ ] GDD 8.1 시뮬레이션 다시 계산 (빌드 시간과 `build` 해금이 바뀜, GDD 10장에 적어 둠)
- [x] 끝난 항목은 [FeatureChecklist.md](FeatureChecklist.md)에서 `[x]`로 바꿈
