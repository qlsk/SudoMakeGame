// 서버에 요청했다가 실패한 이유
public enum ServerError
{
    Unknown, // 알 수 없는 오류
    NotConfigured, // 서버 주소나 키가 비어 있음
    Offline, // 인터넷이나 서버에 연결할 수 없음
    TooManyRequests, // 짧은 시간에 너무 많이 요청함
    InvalidCredentials, // 이메일이나 비밀번호가 틀림
    EmailNotConfirmed, // 메일 인증을 하지 않음
    InvalidEmail, // 이메일 형식이 틀림
    EmailTaken, // 이미 가입한 이메일
    WeakPassword, // 비밀번호가 규칙에 맞지 않음
    SignupDisabled, // 회원가입을 받지 않음
    LoginExpired, // 로그인이 만료됨
    SavedElsewhere, // 다른 곳에서 로그인해 더 저장할 수 없음
}
