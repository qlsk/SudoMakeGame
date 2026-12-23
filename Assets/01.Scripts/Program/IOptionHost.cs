// option이 로그아웃과 게임 종료를 맡기는 곳(저장을 다루는 SaveManager가 구현)
public interface IOptionHost
{
    // 로컬로 시작했는지 여부(로그아웃 대신 시작 메뉴로 돌아감)
    bool IsLocal { get; }

    // 저장한 뒤 모든 pane을 닫고 부팅 화면의 시작 메뉴로 돌아간다
    void Logout();

    // 저장한 뒤 게임을 끈다
    void Quit();
}
