// 부팅 화면에서 지금 입력받는 것
public enum BootStep
{
    Menu, // 메뉴 번호
    Email, // 이메일
    Password, // 비밀번호
    PasswordCheck, // 회원가입할 때 한 번 더 입력하는 비밀번호
    Waiting, // 서버의 답을 기다리는 중(입력받지 않음)
}
