// 다음 실행 때 비밀번호 없이 로그인하려고 PC에 남기는 정보(비밀번호는 저장하지 않음)
public class SavedLogin
{
    public string Email { get; set; }
    public string UserId { get; set; }

    // 새 로그인 토큰을 받을 때마다 바뀌는 갱신 토큰
    public string RefreshToken { get; set; }
}
