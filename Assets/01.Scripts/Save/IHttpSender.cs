using System.Threading.Tasks;

// HTTP 요청을 보내는 방법(테스트에서는 가짜 서버로 바꿈)
public interface IHttpSender
{
    // 요청을 보내고 답을 받는다(연결할 수 없으면 ServerException)
    Task<HttpResponse> SendAsync(HttpRequest request);
}
