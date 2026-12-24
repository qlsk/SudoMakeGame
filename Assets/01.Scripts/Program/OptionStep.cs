// option에서 지금 하고 있는 일
public enum OptionStep
{
    Menu, // 항목 고르기
    ResetConfirm, // 초기화할지 묻기
    SyncId, // 옮길 계정의 아이디
    SyncPassword, // 옮길 계정의 비밀번호
    SyncConfirm, // 계정으로 옮길지 묻기
    Waiting, // 서버의 답을 기다리는 중(입력받지 않음)
    Leaving, // 로그아웃이나 종료를 기다리는 중(입력받지 않음)
}
