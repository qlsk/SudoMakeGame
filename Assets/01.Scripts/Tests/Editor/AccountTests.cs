using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;

// 회원가입, 로그인, 로그인 유지가 맞게 동작하는지 가짜 서버로 확인하는 테스트
public class AccountTests
{
    private const string Id = "dev_01";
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
        account.SignUpAsync(Id, Password).Wait();
        Assert.That(account.Id, Is.Null);

        account.SignInAsync(Id, Password).Wait();
        Assert.That(account.Id, Is.EqualTo(Id));
        Assert.That(account.UserId, Is.EqualTo(FakeSupabase.GetUserId(Id)));
    }

    [Test]
    public void SignUp_FailsWhenServerRequiresMail()
    {
        _server.RequiresConfirmation = true;
        Account account = CreateAccount();
        AssertFails(account.SignUpAsync(Id, Password), ServerError.EmailNotConfirmed);
        AssertFails(account.SignInAsync(Id, Password), ServerError.EmailNotConfirmed);
    }

    // 화면에는 아이디만 보이고, 서버에는 메일을 받을 수 없는 주소로 보냄
    [Test]
    public void Id_IsSentAsUndeliverableEmail()
    {
        Account account = SignIn();
        Assert.That(_server.Requests[0].Body, Does.Contain("\"dev_01@players.sudomakegame.invalid\""));
        Assert.That(account.Id, Is.EqualTo("dev_01"));
    }

    [Test]
    public void Id_IgnoresCase()
    {
        Account account = CreateAccount();
        account.SignUpAsync("Dev_01", Password).Wait();
        AssertFails(account.SignUpAsync("dev_01", Password), ServerError.IdTaken);
        account.SignInAsync("DEV_01", Password).Wait();
        Assert.That(account.Id, Is.EqualTo("dev_01"));
    }

    [TestCase("abc")]
    [TestCase("abcdefghijklmnopqrstu")]
    [TestCase("개발자123")]
    [TestCase("dev 01")]
    [TestCase("dev@example.com")]
    public void InvalidId_IsRejectedWithoutRequest(string id)
    {
        AssertFails(CreateAccount().SignUpAsync(id, Password), ServerError.InvalidId);
        AssertFails(CreateAccount().SignInAsync(id, Password), ServerError.InvalidId);
        Assert.That(_server.Requests, Is.Empty);
    }

    [Test]
    public void Failures_TellReason()
    {
        Account account = CreateAccount();
        AssertFails(account.SignUpAsync(Id, "123"), ServerError.WeakPassword);
        account.SignUpAsync(Id, Password).Wait();
        AssertFails(account.SignUpAsync(Id, Password), ServerError.IdTaken);
        AssertFails(account.SignInAsync(Id, "wrong-password"), ServerError.InvalidCredentials);

        _server.IsOffline = true;
        AssertFails(account.SignInAsync(Id, Password), ServerError.Offline);
        Assert.That(account.Id, Is.Null);
    }

    [Test]
    public void EmptySettings_AreReportedWithoutRequest()
    {
        SupabaseClient client = new(FakeSupabase.CreateSettings(string.Empty, string.Empty), _server);
        AssertFails(new Account(client, _folder).SignInAsync(Id, Password), ServerError.NotConfigured);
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
            Assert.That(restarted.Id, Is.EqualTo(Id));
            Assert.That(restarted.GetAccessTokenAsync().Result, Is.Not.Empty);
        }
    }

    [Test]
    public void Login_DoesNotStorePassword()
    {
        SignIn();
        string stored = string.Concat(Directory.GetFiles(_path).Select(File.ReadAllText));
        Assert.That(stored, Does.Contain(Id).And.Not.Contain(Password).And.Not.Contain("access-"));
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
        Assert.That(restarted.Id, Is.Null);
        Assert.That(CreateAccount().Id, Is.Null);
    }

    [Test]
    public void Login_IsKeptWhenOffline()
    {
        SignIn();
        _server.IsOffline = true;
        Account restarted = CreateAccount();
        AssertFails(restarted.GetAccessTokenAsync(), ServerError.Offline);
        Assert.That(restarted.Id, Is.EqualTo(Id));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SignOut_ForgetsLoginEvenWhenOffline(bool isOffline)
    {
        Account account = SignIn();
        _server.IsOffline = isOffline;
        account.SignOutAsync().Wait();
        Assert.That(account.Id, Is.Null);
        Assert.That(CreateAccount().Id, Is.Null);

        // 다른 PC의 로그인까지 끊지 않도록 이 기기만 로그아웃
        int logouts = _server.Requests.Count(request => request.Url.EndsWith("/auth/v1/logout?scope=local"));
        Assert.That(logouts, Is.EqualTo(isOffline ? 0 : 1));
    }

    private Account SignIn()
    {
        Account account = CreateAccount();
        account.SignUpAsync(Id, Password).Wait();
        account.SignInAsync(Id, Password).Wait();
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
