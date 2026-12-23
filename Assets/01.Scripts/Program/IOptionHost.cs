// option이 로그아웃, 게임 종료, 진행도 초기화를 맡기는 곳(저장을 다루는 SaveManager가 구현)
public interface IOptionHost
{
    // 로컬로 시작했는지 여부(로그아웃 대신 시작 메뉴로 돌아감)
    bool IsLocal { get; }

    // 진행도를 초기화할 수 있는지 여부(다른 곳에서 로그인해 저장이 멈췄으면 할 수 없음)
    bool CanReset { get; }

    // 저장한 뒤 모든 pane을 닫고 부팅 화면의 시작 메뉴로 돌아간다
    void Logout();

    // 저장한 뒤 게임을 끈다
    void Quit();

    // 저장된 진행을 새 게임으로 바꾸고 시작 메뉴로 돌아간다(로그인은 유지)
    void ResetProgress();
}
