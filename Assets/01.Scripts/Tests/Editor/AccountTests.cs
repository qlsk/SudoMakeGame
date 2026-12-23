using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;

// 회원가입, 로그인, 로그인 유지가 맞게 동작하는지 가짜 서버로 확인하는 테스트
public class AccountTests
{
    private const string Email = "dev@example.com";
    private const string Password = "hunter22";

    private string _path;
    private SaveFolder _folder;
    private FakeSupabase _server;
    private SupabaseClient _client;
    private DateTime _now;

    [SetUp]
    public void SetUp()
    {
        _path = FileUtil.GetUniqueTempPathInProject();
        _folder = new SaveFolder(_path);
        _server = new FakeSupabase();
        _client = new SupabaseClient(FakeSupabase.CreateSettings(), _server);
        _now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_path))
        {
            Directory.Delete(_path, true);
        }
    }

    [Test]
    public void SignUp_DoesNotSignIn()
    {
        Account account = CreateAccount();
        Assert.That(account.SignUpAsync(Email, Password).Result, Is.False);
        Assert.That(account.Email, Is.Null);

        account.SignInAsync(Email, Password).Wait();
        Assert.That(account.Email, Is.EqualTo(Email));
        Assert.That(account.UserId, Is.EqualTo(FakeSupabase.GetUserId(Email)));
    }

    [Test]
    public void SignUp_ReportsWhenMailMustBeConfirmed()
    {
        _server.RequiresConfirmation = true;
        Account account = CreateAccount();
        Assert.That(account.SignUpAsync(Email, Password).Result, Is.True);
        AssertFails(account.SignInAsync(Email, Password), ServerError.EmailNotConfirmed);
    }

    [Test]
    public void Failures_TellReason()
    {
        Account account = CreateAccount();
        AssertFails(account.SignUpAsync("이메일아님", Password), ServerError.InvalidEmail);
        AssertFails(account.SignUpAsync(Email, "123"), ServerError.WeakPassword);
        account.SignUpAsync(Email, Password).Wait();
        AssertFails(account.SignUpAsync(Email, Password), ServerError.EmailTaken);
        AssertFails(account.SignInAsync(Email, "wrong-password"), ServerError.InvalidCredentials);

        _server.IsOffline = true;
        AssertFails(account.SignInAsync(Email, Password), ServerError.Offline);
        Assert.That(account.Email, Is.Null);
    }

    [Test]
    public void EmptySettings_AreReportedWithoutRequest()
    {
        SupabaseClient client = new(FakeSupabase.CreateSettings(string.Empty, string.Empty), _server);
        AssertFails(new Account(client, _folder).SignInAsync(Email, Password), ServerError.NotConfigured);
        Assert.That(_server.Requests, Is.Empty);
    }

    [Test]
    public void Login_SurvivesRestart()
    {
        SignIn();

        // 갱신 토큰은 쓸 때마다 바뀌므로 여러 번 다시 켜도 이어져야 함
        for (int i = 0; i < 3; i++)
        {
            Account restarted = CreateAccount();
            Assert.That(restarted.Email, Is.EqualTo(Email));
            Assert.That(restarted.GetAccessTokenAsync().Result, Is.Not.Empty);
        }
    }

    [Test]
    public void Login_DoesNotStorePassword()
    {
        SignIn();
        string stored = string.Concat(Directory.GetFiles(_path).Select(File.ReadAllText));
        Assert.That(stored, Does.Contain(Email).And.Not.Contain(Password).And.Not.Contain("access-"));
    }

    [Test]
    public void AccessToken_IsRefreshedBeforeItExpires()
    {
        // 토큰은 3600초짜리이고 60초 전부터 새로 받음
        Account account = SignIn();
        string first = account.GetAccessTokenAsync().Result;
        _now = _now.AddSeconds(3539d);
        Assert.That(account.GetAccessTokenAsync().Result, Is.EqualTo(first));
        _now = _now.AddSeconds(1d);
        Assert.That(account.GetAccessTokenAsync().Result, Is.Not.EqualTo(first));
    }

    [Test]
    public void ExpiredLogin_IsForgotten()
    {
        SignIn();
        _server.RevokeRefreshTokens();
        Account restarted = CreateAccount();
        AssertFails(restarted.GetAccessTokenAsync(), ServerError.LoginExpired);
        Assert.That(restarted.Email, Is.Null);
        Assert.That(CreateAccount().Email, Is.Null);
    }

    [Test]
    public void Login_IsKeptWhenOffline()
    {
        SignIn();
        _server.IsOffline = true;
        Account restarted = CreateAccount();
        AssertFails(restarted.GetAccessTokenAsync(), ServerError.Offline);
        Assert.That(restarted.Email, Is.EqualTo(Email));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SignOut_ForgetsLoginEvenWhenOffline(bool isOffline)
    {
        Account account = SignIn();
        _server.IsOffline = isOffline;
        account.SignOutAsync().Wait();
        Assert.That(account.Email, Is.Null);
        Assert.That(CreateAccount().Email, Is.Null);

        // 다른 PC의 로그인까지 끊지 않도록 이 기기만 로그아웃
        int logouts = _server.Requests.Count(request => request.Url.EndsWith("/auth/v1/logout?scope=local"));
        Assert.That(logouts, Is.EqualTo(isOffline ? 0 : 1));
    }

    private Account SignIn()
    {
        Account account = CreateAccount();
        account.SignUpAsync(Email, Password).Wait();
        account.SignInAsync(Email, Password).Wait();
        return account;
    }

    private Account CreateAccount()
    {
        return new Account(_client, _folder, () => _now);
    }

    private static void AssertFails(Task task, ServerError expected)
    {
        ServerException exception = Assert.Throws<ServerException>(() => task.GetAwaiter().GetResult());
        Assert.That(exception.Error, Is.EqualTo(expected));
    }
}
