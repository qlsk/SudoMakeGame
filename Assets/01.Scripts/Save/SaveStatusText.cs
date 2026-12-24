using System;

// 저장하지 못한 이유나 다시 저장된 것을 공지할 한 줄로 바꾸는 클래스(네 칸으로 나눈 좁은 pane에도 들어가게 짧게 씀)
public static class SaveStatusText
{
    // error가 null이면 실패했던 저장이 다시 성공한 것
    public static string Get(Exception error)
    {
        return error switch
        {
            null => "다시 저장되었습니다.",
            ServerException { Error: ServerError.SavedElsewhere } =>
                "다른 곳에서 로그인해 저장을 멈췄습니다.",
            ServerException { Error: ServerError.LoginExpired } =>
                "로그인 만료. 다시 켜서 로그인하세요.",
            ServerException => "서버 저장 실패. 이 PC에 보관했습니다.",
            _ => "저장 실패. 다시 시도하는 중입니다.",
        };
    }
}
