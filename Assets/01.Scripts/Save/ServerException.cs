using System;

// 서버 요청이 실패했을 때의 오류
public class ServerException : Exception
{
    public ServerError Error { get; }

    // detail은 로그에만 남기는 서버의 답
    public ServerException(ServerError error, string detail = null) : base($"{error} {detail}".TrimEnd())
    {
        Error = error;
    }
}
