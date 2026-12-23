using System.Collections.Generic;

// 서버로 보낼 요청 하나
public class HttpRequest
{
    public string Method { get; }
    public string Url { get; }

    // JSON 본문(없으면 null)
    public string Body { get; }

    public Dictionary<string, string> Headers { get; } = new();

    public HttpRequest(string method, string url, string body = null)
    {
        Method = method;
        Url = url;
        Body = body;
    }
}
