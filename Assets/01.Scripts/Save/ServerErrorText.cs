// 서버 요청이 실패한 이유를 화면에 보일 한 줄로 바꾸는 클래스
public static class ServerErrorText
{
    public static string Get(ServerError error)
    {
        return error switch
        {
            ServerError.NotConfigured => "서버 설정이 없습니다. 로컬로 시작하세요.",
            ServerError.Offline => "서버에 연결할 수 없습니다. 인터넷 연결을 확인하세요.",
            ServerError.TooManyRequests => "요청이 너무 많습니다. 잠시 뒤에 다시 시도하세요.",
            ServerError.InvalidCredentials => "이메일이나 비밀번호가 맞지 않습니다.",
            ServerError.EmailNotConfirmed => "메일 인증이 필요합니다. 받은 메일의 링크를 눌러 주세요.",
            ServerError.InvalidEmail => "이메일 형식이 맞지 않습니다.",
            ServerError.EmailTaken => "이미 가입한 이메일입니다.",
            ServerError.WeakPassword => "비밀번호가 너무 짧거나 단순합니다.",
            ServerError.SignupDisabled => "지금은 회원가입을 받지 않습니다.",
            ServerError.LoginExpired => "로그인이 만료되었습니다. 다시 로그인하세요.",
            ServerError.SavedElsewhere => "다른 곳에서 로그인했습니다.",
            _ => "알 수 없는 오류가 났습니다. 잠시 뒤에 다시 시도하세요.",
        };
    }
}
