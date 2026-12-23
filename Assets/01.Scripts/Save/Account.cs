using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// 회원가입, 로그인, 로그인 유지를 처리하고 요청에 쓸 로그인 토큰을 관리하는 클래스(Supabase Auth)
public class Account
{
    private const string FileName = "login.json";

    // Supabase는 이메일로만 가입할 수 있어 아이디 뒤에 붙이는 주소(.invalid는 메일을 받을 수 없는 예약된 도메인)
    // 바꾸면 이미 가입한 계정으로 로그인할 수 없으므로 바꾸지 않는다
    private const string EmailSuffix = "@players.sudomakegame.invalid";

    // 아이디는 영문 소문자, 숫자, 밑줄 4~20자
    private static readonly Regex IdPattern = new(@"^[a-z0-9_]{4,20}\z");

    // 요청하는 도중에 만료되지 않도록 미리 갱신하는 시간(초)
    private const double RefreshMarginSeconds = 60d;

    private readonly SupabaseClient _client;
    private readonly SaveFolder _folder;

    // 현재 시각(테스트에서 만료를 확인할 때만 바꿈)
    private readonly Func<DateTime> _getNow;

    private SavedLogin _login;
    private string _accessToken;
    private DateTime _expiresAt;

    // 로그인을 유지하고 있는 아이디(없으면 null)
    public string Id => _login?.Id;

    public string UserId => _login?.UserId;

    public Account(SupabaseClient client, SaveFolder folder, Func<DateTime> getNow = null)
    {
        _client = client;
        _folder = folder;
        _getNow = getNow ?? (() => DateTime.UtcNow);
        _login = ReadLogin();
    }

    // 계정을 만들 수 있는 아이디인지 확인한다(대문자는 소문자로 바꿔서 봄)
    public static bool IsValidId(string id)
    {
        return IdPattern.IsMatch(NormalizeId(id));
    }

    // 계정을 만든다(로그인은 따로 함)
    public async Task SignUpAsync(string id, string password)
    {
        JToken answer = await _client.SendAsync("POST", "/auth/v1/signup", CreateCredentials(id, password));

        // 로그인 토큰이 오지 않으면 서버에 메일 인증이 켜져 있어 이 계정으로 로그인할 수 없음
        if (answer?["access_token"] == null)
        {
            throw new ServerException(ServerError.EmailNotConfirmed);
        }
    }

    public async Task SignInAsync(string id, string password)
    {
        JObject credentials = CreateCredentials(id, password);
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
            Id = ((string)answer["user"]["email"]).Replace(EmailSuffix, string.Empty),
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

    private static string NormalizeId(string id)
    {
        return id.ToLowerInvariant();
    }

    // 아이디를 서버가 받는 이메일 모양으로 바꿔 비밀번호와 함께 담는다
    private static JObject CreateCredentials(string id, string password)
    {
        if (!IsValidId(id))
        {
            throw new ServerException(ServerError.InvalidId);
        }

        return new JObject { ["email"] = NormalizeId(id) + EmailSuffix, ["password"] = password };
    }
}
