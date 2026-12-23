using UnityEngine.InputSystem;

// ./bin/이름처럼 경로로 실행하는 게임 프로그램
// 실행 중에는 셸 명령어를 받지 않고, 화면은 session.SetScreen으로 통째로 그린다
// 맨 아래 상태 줄의 정보는 session.SetStatus로 바꾼다
// 끝날 때 셸에 남길 결과는 session.AppendOutput으로 쓰고 session.ExitProgram을 부른다
public interface IProgram
{
    // 실행을 시작한다(첫 화면을 그림)
    void Start(TerminalSession session);

    // 키 하나를 처리한다(입력줄을 켠 동안에는 받지 않음)
    void HandleKey(Key key);

    // 입력줄에서 Enter로 받은 한 줄을 처리한다(session.EnableLineInput으로 켬)
    void HandleLine(string line);

    // 매 프레임 흐른 시간을 처리한다
    void Tick(float deltaTime);

    // Ctrl+X나 pane 닫기로 중단될 때 정리한다(끝나면 셸로 돌아감)
    void Interrupt();
}
