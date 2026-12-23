using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

// 테스트에서 Supabase 대신 답하는 메모리 속 가짜 서버(요청이 바로 끝나므로 기다릴 필요가 없음)
public class FakeSupabase : IHttpSender
{
    private const string Url = "https://test.supabase.co";
    private const string PublishableKey = "sb_publishable_test";
    private const string SavesPath = "/rest/v1/saves";

    // 이메일별 비밀번호, 로그인 토큰의 주인, 계정마다 하나인 저장 행
    private readonly Dictionary<string, string> _passwords = new();
    private readonly Dictionary<string, string> _accessTokens = new();
    private readonly Dictionary<string, string> _refreshTokens = new();
    private int _tokenCount;

    // 계정(사용자 ID)마다 하나인 저장 행
    public Dictionary<string, JObject> Rows { get; } = new();

    // 지금까지 받은 요청
    public List<HttpRequest> Requests { get; } = new();

    public bool IsOffline { get; set; }
    public bool RequiresConfirmation { get; set; }

    // 가짜 서버의 주소와 키를 넣은 설정을 만든다
    public static SupabaseSettings CreateSettings(string url = Url, string key = PublishableKey)
    {
        SupabaseSettings settings = ScriptableObject.CreateInstance<SupabaseSettings>();
        SerializedObject serialized = new(settings);
        serialized.FindProperty("_url").stringValue = url;
        serialized.FindProperty("_publishableKey").stringValue = key;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return settings;
    }

    public static string GetUserId(string email)
    {
        return $"id-of-{email.Split('@')[0]}";
    }

    // 서버가 가진 로그인 토큰을 모두 만료시킨다
    public void ExpireAccessTokens()
    {
        _accessTokens.Clear();
    }

    // 로그인 유지에 쓰는 갱신 토큰을 모두 없앤다
    public void RevokeRefreshTokens()
    {
        _refreshTokens.Clear();
    }

    public Task<HttpResponse> SendAsync(HttpRequest request)
    {
        if (IsOffline)
        {
            throw new ServerException(ServerError.Offline);
        }

        Requests.Add(request);
        if (request.Headers["apikey"] != PublishableKey)
        {
            return Answer(401, new JObject { ["message"] = "Invalid API key" });
        }

        // 주소를 경로와 조건으로 나눔
        Uri uri = new(request.Url);
        Dictionary<string, string> query = uri.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));
        JObject body = request.Body == null ? null : JObject.Parse(request.Body);
        return uri.AbsolutePath switch
        {
            "/auth/v1/signup" => SignUp(body),
            "/auth/v1/token" when query["grant_type"] == "password" => SignIn(body),
            "/auth/v1/token" => Refresh(body),
            "/auth/v1/logout" => Answer(204, null),
            SavesPath => HandleSaves(request, query, body),
            _ => Answer(404, new JObject()),
        };
    }

    private Task<HttpResponse> SignUp(JObject body)
    {
        string email = (string)body["email"];
        if (!email.Contains('@'))
        {
            return Fail(400, "validation_failed");
        }

        if (((string)body["password"]).Length < 6)
        {
            return Fail(422, "weak_password");
        }

        if (!_passwords.TryAdd(email, (string)body["password"]))
        {
            return Fail(422, "user_already_exists");
        }

        return RequiresConfirmation ? Answer(200, new JObject { ["id"] = GetUserId(email) }) : IssueToken(email);
    }

    private Task<HttpResponse> SignIn(JObject body)
    {
        string email = (string)body["email"];
        if (!_passwords.TryGetValue(email, out string password) || password != (string)body["password"])
        {
            return Fail(400, "invalid_credentials");
        }

        return RequiresConfirmation ? Fail(400, "email_not_confirmed") : IssueToken(email);
    }

    // 갱신 토큰은 한 번만 쓸 수 있고, 쓰면 새 토큰으로 바뀜
    private Task<HttpResponse> Refresh(JObject body)
    {
        return _refreshTokens.Remove((string)body["refresh_token"], out string email)
            ? IssueToken(email)
            : Fail(400, "refresh_token_not_found");
    }

    private Task<HttpResponse> IssueToken(string email)
    {
        _tokenCount++;
        string accessToken = $"access-{_tokenCount}";
        string refreshToken = $"refresh-{_tokenCount}";
        _accessTokens[accessToken] = GetUserId(email);
        _refreshTokens[refreshToken] = email;
        return Answer(200, new JObject
        {
            ["access_token"] = accessToken,
            ["refresh_token"] = refreshToken,
            ["expires_in"] = 3600,
            ["user"] = new JObject { ["id"] = GetUserId(email), ["email"] = email },
        });
    }

    // 로그인한 계정의 행만 보이고 고칠 수 있음(Row Level Security)
    private Task<HttpResponse> HandleSaves(HttpRequest request, Dictionary<string, string> query, JObject body)
    {
        request.Headers.TryGetValue("Authorization", out string authorization);
        string token = authorization?.Replace("Bearer ", string.Empty);
        if (token == null || !_accessTokens.TryGetValue(token, out string userId))
        {
            return Answer(401, new JObject { ["code"] = "PGRST301", ["message"] = "JWT expired" });
        }

        bool hasRow = Rows.TryGetValue(userId, out JObject row);
        if (request.Method == "POST")
        {
            if ((string)body["user_id"] != userId)
            {
                return Answer(403, new JObject { ["code"] = "42501" });
            }

            // 이미 행이 있으면 아무것도 바꾸지 않고 빈 목록(resolution=ignore-duplicates)
            if (hasRow)
            {
                return Answer(200, new JArray());
            }

            Rows[userId] = new JObject { ["data"] = null };
            Rows[userId].Merge(body);
            return Answer(201, new JArray(Rows[userId].DeepClone()));
        }

        // 조건에 맞는 행이 없으면 빈 목록
        bool isMatched = hasRow
            && query["user_id"] == $"eq.{userId}"
            && (!query.TryGetValue("session_id", out string session) || session == $"eq.{row["session_id"]}");
        if (!isMatched)
        {
            return Answer(200, new JArray());
        }

        if (request.Method == "PATCH")
        {
            foreach (JProperty property in body.Properties())
            {
                row[property.Name] = property.Value;
            }
        }

        return Answer(200, new JArray(row.DeepClone()));
    }

    private static Task<HttpResponse> Fail(int status, string errorCode)
    {
        return Answer(status, new JObject { ["code"] = status, ["error_code"] = errorCode, ["msg"] = errorCode });
    }

    private static Task<HttpResponse> Answer(int status, JToken body)
    {
        return Task.FromResult(new HttpResponse(status, body?.ToString() ?? string.Empty));
    }
}
