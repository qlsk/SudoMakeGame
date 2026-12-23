using System;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// 회원가입, 로그인, 로그인 유지를 처리하고 요청에 쓸 로그인 토큰을 관리하는 클래스(Supabase Auth)
public class Account
{
    private const string FileName = "login.json";

    // 요청하는 도중에 만료되지 않도록 미리 갱신하는 시간(초)
    private const double RefreshMarginSeconds = 60d;

    private readonly SupabaseClient _client;
    private readonly SaveFolder _folder;

    // 현재 시각(테스트에서 만료를 확인할 때만 바꿈)
    private readonly Func<DateTime> _getNow;

    private SavedLogin _login;
    private string _accessToken;
    private DateTime _expiresAt;

    // 로그인을 유지하고 있는 이메일(없으면 null)
    public string Email => _login?.Email;

    public string UserId => _login?.UserId;

    public Account(SupabaseClient client, SaveFolder folder, Func<DateTime> getNow = null)
    {
        _client = client;
        _folder = folder;
        _getNow = getNow ?? (() => DateTime.UtcNow);
        _login = ReadLogin();
    }

    // 계정을 만든다(메일 인증을 해야 로그인할 수 있으면 true)
    public async Task<bool> SignUpAsync(string email, string password)
    {
        JToken answer = await _client.SendAsync("POST", "/auth/v1/signup", CreateCredentials(email, password));

        // 인증이 필요 없으면 바로 로그인 토큰이 옴(기획대로 로그인은 따로 하므로 쓰지 않음)
        return answer?["access_token"] == null;
    }

    public async Task SignInAsync(string email, string password)
    {
        JObject credentials = CreateCredentials(email, password);
        ApplyToken(await _client.SendAsync("POST", "/auth/v1/token?grant_type=password", credentials));
    }

    // 로그아웃하고 이 PC에 남긴 로그인 정보를 지운다(다른 PC의 로그인은 그대로 둠)
    public async Task SignOutAsync()
    {
        try
        {
            string token = await GetAccessTokenAsync();
            await _client.SendAsync("POST", "/auth/v1/logout?scope=local", null, token);
        }
        catch (ServerException)
        {
            // 서버에 알리지 못해도 이 PC에서는 로그아웃해야 함
        }

        Forget();
    }

    // 요청에 쓸 로그인 토큰을 돌려준다(곧 만료되거나 forceRefresh면 새로 받음)
    public async Task<string> GetAccessTokenAsync(bool forceRefresh = false)
    {
        if (_login == null)
        {
            throw new ServerException(ServerError.LoginExpired);
        }

        if (forceRefresh || _accessToken == null || _getNow() >= _expiresAt)
        {
            await RefreshAsync();
        }

        return _accessToken;
    }

    private async Task RefreshAsync()
    {
        JObject body = new() { ["refresh_token"] = _login.RefreshToken };
        try
        {
            ApplyToken(await _client.SendAsync("POST", "/auth/v1/token?grant_type=refresh_token", body));
        }
        catch (ServerException exception) when (exception.Error == ServerError.LoginExpired)
        {
            // 더 쓸 수 없는 토큰이므로 다음에는 비밀번호로 로그인하게 함
            Forget();
            throw;
        }
    }

    // 받은 토큰을 기억하고 다음 실행 때 쓸 정보를 PC에 남긴다
    private void ApplyToken(JToken answer)
    {
        _accessToken = (string)answer["access_token"];
        _expiresAt = _getNow().AddSeconds((double)answer["expires_in"] - RefreshMarginSeconds);
        _login = new SavedLogin
        {
            Email = (string)answer["user"]["email"],
            UserId = (string)answer["user"]["id"],
            RefreshToken = (string)answer["refresh_token"],
        };
        _folder.Write(FileName, JsonConvert.SerializeObject(_login));
    }

    private void Forget()
    {
        _login = null;
        _accessToken = null;
        _folder.Delete(FileName);
    }

    // PC에 남긴 로그인 정보를 읽는다(없거나 깨졌으면 null)
    private SavedLogin ReadLogin()
    {
        try
        {
            string json = _folder.Read(FileName);
            SavedLogin login = json == null ? null : JsonConvert.DeserializeObject<SavedLogin>(json);
            return string.IsNullOrEmpty(login?.RefreshToken) ? null : login;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JObject CreateCredentials(string email, string password)
    {
        return new JObject { ["email"] = email, ["password"] = password };
    }
}
