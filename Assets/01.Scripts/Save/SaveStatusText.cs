using System;

// 저장하지 못한 이유를 제목 표시줄에 보일 한 줄로 바꾸는 클래스
public static class SaveStatusText
{
    public static string Get(Exception error)
    {
        return error switch
        {
            ServerException { Error: ServerError.SavedElsewhere } =>
                "다른 곳에서 로그인해 저장을 멈췄습니다. 여기서 계속해도 저장되지 않습니다.",
            ServerException { Error: ServerError.LoginExpired } =>
                "로그인이 만료되어 이 PC에만 보관합니다. 게임을 다시 켜서 로그인하세요.",
            ServerException => "서버에 저장하지 못해 이 PC에 보관했습니다. 다시 시도하는 중입니다.",
            _ => "저장하지 못했습니다. 다시 시도하는 중입니다.",
        };
    }
}
