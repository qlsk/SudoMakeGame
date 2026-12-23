using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

// UnityWebRequest로 HTTP 요청을 보내는 클래스
public class UnityHttpSender : IHttpSender
{
    // 답을 기다리는 최대 시간(초)
    private const int TimeoutSeconds = 10;

    public async Task<HttpResponse> SendAsync(HttpRequest request)
    {
        using UnityWebRequest web = new(request.Url, request.Method);
        web.downloadHandler = new DownloadHandlerBuffer();
        web.timeout = TimeoutSeconds;
        if (request.Body != null)
        {
            web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(request.Body));
            web.SetRequestHeader("Content-Type", "application/json");
        }

        foreach (KeyValuePair<string, string> header in request.Headers)
        {
            web.SetRequestHeader(header.Key, header.Value);
        }

        // 400번대 답은 부르는 쪽에서 이유를 읽으므로 연결 실패만 오류로 알림
        await web.SendWebRequest();
        if (web.result is UnityWebRequest.Result.ConnectionError or UnityWebRequest.Result.DataProcessingError)
        {
            throw new ServerException(ServerError.Offline, web.error);
        }

        return new HttpResponse(web.responseCode, web.downloadHandler.text);
    }
}
