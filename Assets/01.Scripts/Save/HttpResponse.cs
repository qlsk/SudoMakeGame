// 서버가 돌려준 상태 코드와 본문
public class HttpResponse
{
    public long Status { get; }
    public string Body { get; }

    public bool IsSuccess => Status is >= 200 and < 300;

    public HttpResponse(long status, string body)
    {
        Status = status;
        Body = body;
    }
}
