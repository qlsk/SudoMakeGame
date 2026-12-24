using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;

// Supabase 저장, 연결 끊김, 두 PC에서의 동시 플레이를 가짜 서버로 확인하는 테스트
public class CloudSaveTests
{
    private const string Id = "dev_01";
    private const string Password = "hunter22";

    private static readonly string UserId = FakeSupabase.GetUserId(Id);

    private string _firstPath;
    private string _secondPath;
    private FakeSupabase _server;

    [SetUp]
    public void SetUp()
    {
        // PC 두 대를 흉내 내는 저장 폴더
        _firstPath = FileUtil.GetUniqueTempPathInProject();
        _secondPath = FileUtil.GetUniqueTempPathInProject();
        _server = new FakeSupabase();
        CreateAccount(_firstPath).SignUpAsync(Id, Password).Wait();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (string path in new[] { _firstPath, _secondPath }.Where(Directory.Exists))
        {
            Directory.Delete(path, true);
        }
    }

    [Test]
    public void Save_IsLoadedOnAnotherPc()
    {
        CloudSaveStore first = Login(_firstPath, out SaveData empty);
        Assert.That(empty, Is.Null);
        SaveData data = new() { BuildCount = 2, TotalCode = 0.1d + 0.2d };
        data.Amounts[ResourceType.Money] = 1e20;
        first.SaveAsync(data).Wait();

        Login(_secondPath, out SaveData loaded);
        Assert.That(loaded.BuildCount, Is.EqualTo(2));
        Assert.That(loaded.TotalCode, Is.EqualTo(0.1d + 0.2d));
        Assert.That(loaded.Amounts[ResourceType.Money], Is.EqualTo(1e20));
    }

    [Test]
    public void Save_StopsAfterLoginElsewhere()
    {
        CloudSaveStore first = Login(_firstPath, out _);
        Save(first, 1);
        CloudSaveStore second = Login(_secondPath, out _);

        // 먼저 켜 둔 쪽은 새 진행을 덮어쓰지 못하고 PC에도 남기지 않음
        AssertFails(first.SaveAsync(CreateData(9)), ServerError.SavedElsewhere);
        Assert.That(GetPendingFiles(_firstPath), Is.Empty);
        Save(second, 2);
        Assert.That(GetServerBuildCount(), Is.EqualTo(2));
    }

    [Test]
    public void OfflineProgress_IsUploadedAtNextLogin()
    {
        CloudSaveStore store = Login(_firstPath, out _);
        Save(store, 1);
        _server.IsOffline = true;
        AssertFails(store.SaveAsync(CreateData(5)), ServerError.Offline);
        Assert.That(GetPendingFiles(_firstPath), Has.Length.EqualTo(1));

        _server.IsOffline = false;
        CloudSaveStore restarted = Login(_firstPath, out SaveData loaded);
        Assert.That(loaded.BuildCount, Is.EqualTo(5));
        Assert.That(restarted.HasDiscardedPending, Is.False);
        Assert.That(GetServerBuildCount(), Is.EqualTo(5));
        Assert.That(GetPendingFiles(_firstPath), Is.Empty);
    }

    [Test]
    public void OfflineProgress_IsClearedWhenSavingWorksAgain()
    {
        CloudSaveStore store = Login(_firstPath, out _);
        _server.IsOffline = true;
        AssertFails(store.SaveAsync(CreateData(1)), ServerError.Offline);
        _server.IsOffline = false;
        Save(store, 2);
        Assert.That(GetPendingFiles(_firstPath), Is.Empty);
        Login(_firstPath, out SaveData loaded);
        Assert.That(loaded.BuildCount, Is.EqualTo(2));
    }

    [Test]
    public void OfflineProgress_DoesNotOverwriteNewerPc()
    {
        // 첫 번째 PC가 못 올린 진행을 남긴 뒤 두 번째 PC에서 플레이
        CloudSaveStore first = Login(_firstPath, out _);
        first.SaveToDisk(CreateData(9));
        Save(Login(_secondPath, out _), 2);

        CloudSaveStore restarted = Login(_firstPath, out SaveData loaded);
        Assert.That(loaded.BuildCount, Is.EqualTo(2));
        Assert.That(restarted.HasDiscardedPending, Is.True);
        Assert.That(GetPendingFiles(_firstPath), Is.Empty);
    }

    [Test]
    public void ExpiredToken_IsRefreshedAndRetried()
    {
        CloudSaveStore store = Login(_firstPath, out _);
        _server.ExpireAccessTokens();
        Save(store, 3);
        Assert.That(GetServerBuildCount(), Is.EqualTo(3));
    }

    [Test]
    public void ExpiredLogin_KeepsProgressOnDisk()
    {
        CloudSaveStore store = Login(_firstPath, out _);
        _server.ExpireAccessTokens();
        _server.RevokeRefreshTokens();
        AssertFails(store.SaveAsync(CreateData(4)), ServerError.LoginExpired);
        AssertFails(store.SaveAsync(CreateData(5)), ServerError.LoginExpired);

        // 다시 로그인하면 마지막 진행이 올라감
        Login(_firstPath, out SaveData loaded);
        Assert.That(loaded.BuildCount, Is.EqualTo(5));
    }

    [Test]
    public void BrokenServerData_IsNotOverwritten()
    {
        Save(Login(_firstPath, out _), 1);
        _server.Rows[UserId]["data"] = new JObject { ["version"] = SaveData.CurrentVersion + 1 };
        Assert.Throws<SaveDataException>(() => Login(_firstPath, out _));
        Assert.That((int)_server.Rows[UserId]["data"]["version"], Is.EqualTo(SaveData.CurrentVersion + 1));
    }

    [Test]
    public void OutdatedServerData_IsKeptOnPcAndStartsNew()
    {
        // 이어서 할 수 없는 예전 저장은 이 PC에 남기고 처음부터 시작함
        Save(Login(_firstPath, out _), 1);
        _server.Rows[UserId]["data"] = JObject.Parse("{\"version\":1,\"amounts\":{\"KnowHow\":5.0}}");
        CloudSaveStore store = Login(_firstPath, out SaveData data);
        Assert.That(data, Is.Null);
        Assert.That(store.HasOutdatedSave, Is.True);
        string backup = Directory.GetFiles(_firstPath, "save-old-*").Single();
        Assert.That(File.ReadAllText(backup), Does.Contain("KnowHow"));

        Save(store, 3);
        Login(_firstPath, out data);
        Assert.That(data.BuildCount, Is.EqualTo(3));
    }

    [Test]
    public void Replace_FillsEmptyAccountAndKeepsSaving()
    {
        CloudSaveStore store = SignIn(_firstPath);
        Assert.That(store.HasProgressAsync().GetAwaiter().GetResult(), Is.False);
        store.ReplaceAsync(CreateData(7)).GetAwaiter().GetResult();
        Assert.That(GetServerBuildCount(), Is.EqualTo(7));
        Save(store, 8);
        Assert.That(GetServerBuildCount(), Is.EqualTo(8));
    }

    [Test]
    public void Replace_OverwritesProgressAndStopsOtherPc()
    {
        CloudSaveStore other = Login(_secondPath, out _);
        Save(other, 1);

        // 확인만 할 때는 다른 PC에서 계속 저장할 수 있음
        CloudSaveStore store = SignIn(_firstPath);
        Assert.That(store.HasProgressAsync().GetAwaiter().GetResult(), Is.True);
        Save(other, 2);

        store.ReplaceAsync(CreateData(7)).GetAwaiter().GetResult();
        AssertFails(other.SaveAsync(CreateData(3)), ServerError.SavedElsewhere);
        Login(_firstPath, out SaveData loaded);
        Assert.That(loaded.BuildCount, Is.EqualTo(7));
    }

    [Test]
    public void Replace_LeavesAccountUntouchedWhenOffline()
    {
        Save(Login(_secondPath, out _), 1);
        CloudSaveStore store = SignIn(_firstPath);
        _server.IsOffline = true;
        AssertFails(store.ReplaceAsync(CreateData(7)), ServerError.Offline);
        _server.IsOffline = false;
        Assert.That(GetPendingFiles(_firstPath), Is.Empty);
        Login(_firstPath, out SaveData loaded);
        Assert.That(loaded.BuildCount, Is.EqualTo(1));
    }

    // 진행을 불러오지 않고 로그인만 한다
    private CloudSaveStore SignIn(string path)
    {
        Account account = CreateAccount(path);
        account.SignInAsync(Id, Password).Wait();
        return new CloudSaveStore(CreateClient(), account, new SaveFolder(path));
    }

    private CloudSaveStore Login(string path, out SaveData data)
    {
        CloudSaveStore store = SignIn(path);
        data = store.LoadAsync().GetAwaiter().GetResult();
        return store;
    }

    private Account CreateAccount(string path)
    {
        return new Account(CreateClient(), new SaveFolder(path));
    }

    private SupabaseClient CreateClient()
    {
        return new SupabaseClient(FakeSupabase.CreateSettings(), _server);
    }

    private int GetServerBuildCount()
    {
        return (int)_server.Rows[UserId]["data"]["buildCount"];
    }

    private static string[] GetPendingFiles(string path)
    {
        return Directory.GetFiles(path, "pending-*");
    }

    private static void Save(CloudSaveStore store, int buildCount)
    {
        store.SaveAsync(CreateData(buildCount)).GetAwaiter().GetResult();
    }

    private static SaveData CreateData(int buildCount)
    {
        return new SaveData { BuildCount = buildCount };
    }

    private static void AssertFails(Task task, ServerError expected)
    {
        ServerException exception = Assert.Throws<ServerException>(() => task.GetAwaiter().GetResult());
        Assert.That(exception.Error, Is.EqualTo(expected));
    }
}
