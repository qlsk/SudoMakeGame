using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// Supabase REST API에 요청을 보내고 실패한 이유를 ServerError로 바꾸는 클래스
public class SupabaseClient
{
    private readonly SupabaseSettings _settings;
    private readonly IHttpSender _sender;

    public SupabaseClient(SupabaseSettings settings, IHttpSender sender)
    {
        _settings = settings;
        _sender = sender;
    }

    // path로 요청을 보내고 답을 받는다(accessToken은 로그인한 뒤의 요청에만, prefer는 데이터 요청에만 넣음)
    public async Task<JToken> SendAsync(
        string method, string path, JObject body = null, string accessToken = null, string prefer = null)
    {
        if (_settings.Url.Length == 0 || _settings.PublishableKey.Length == 0)
        {
            throw new ServerException(ServerError.NotConfigured);
        }

        // publishable 키는 JWT가 아니므로 Authorization에는 로그인 토큰만 넣음
        HttpRequest request = new(method, _settings.Url + path, body?.ToString(Formatting.None));
        request.Headers["apikey"] = _settings.PublishableKey;
        if (accessToken != null)
        {
            request.Headers["Authorization"] = $"Bearer {accessToken}";
        }

        if (prefer != null)
        {
            request.Headers["Prefer"] = prefer;
        }

        HttpResponse response = await _sender.SendAsync(request);
        JToken answer = Parse(response.Body);
        if (!response.IsSuccess)
        {
            throw new ServerException(GetError(response.Status, answer), $"{method} {response.Status} {GetCode(answer)}");
        }

        return answer;
    }

    // 본문을 JSON으로 읽는다(비었거나 JSON이 아니면 null)
    private static JToken Parse(string body)
    {
        if (string.IsNullOrEmpty(body))
        {
            return null;
        }

        try
        {
            return JToken.Parse(body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Auth는 error_code, 데이터 API는 code에 이유를 담음
    private static string GetCode(JToken answer)
    {
        return answer is JObject error ? (string)(error["error_code"] ?? error["code"]) : null;
    }

    private static ServerError GetError(long status, JToken answer)
    {
        return GetCode(answer) switch
        {
            "invalid_credentials" => ServerError.InvalidCredentials,
            "email_not_confirmed" => ServerError.EmailNotConfirmed,
            "validation_failed" or "email_address_invalid" => ServerError.InvalidEmail,
            "user_already_exists" or "email_exists" => ServerError.EmailTaken,
            "weak_password" => ServerError.WeakPassword,
            "signup_disabled" or "email_provider_disabled" => ServerError.SignupDisabled,
            "refresh_token_not_found" or "refresh_token_already_used" => ServerError.LoginExpired,
            "session_not_found" or "session_expired" or "user_not_found" or "user_banned" => ServerError.LoginExpired,
            _ => status switch
            {
                401 => ServerError.LoginExpired,
                429 => ServerError.TooManyRequests,
                >= 500 => ServerError.Offline,
                _ => ServerError.Unknown,
            },
        };
    }
}
