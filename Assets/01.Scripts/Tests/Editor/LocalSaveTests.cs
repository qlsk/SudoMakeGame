using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;

// 로컬 저장 파일을 쓰고 읽는 동작을 확인하는 테스트
public class LocalSaveTests
{
    private string _path;
    private LocalSaveStore _store;

    [SetUp]
    public void SetUp()
    {
        _path = FileUtil.GetUniqueTempPathInProject();
        _store = new LocalSaveStore(new SaveFolder(_path));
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
    public void Load_ReturnsNullBeforeFirstSave()
    {
        Assert.That(_store.LoadAsync().Result, Is.Null);
    }

    [Test]
    public void Save_ReplacesPreviousFile()
    {
        _store.SaveAsync(new SaveData { BuildCount = 1 }).Wait();
        _store.SaveAsync(new SaveData { BuildCount = 2 }).Wait();

        // 게임을 다시 켠 것처럼 새로 만든 저장소로 읽음
        ISaveStore reopened = new LocalSaveStore(new SaveFolder(_path));
        Assert.That(reopened.LoadAsync().Result.BuildCount, Is.EqualTo(2));
        Assert.That(Directory.GetFiles(_path), Has.Length.EqualTo(1));
    }

    [Test]
    public void Save_WaitsForBrieflyLockedFile()
    {
        // 백신처럼 다른 프로그램이 저장 파일을 잠깐 잡고 있는 상황
        _store.SaveToDisk(new SaveData { BuildCount = 1 });
        FileStream locked = Lock();
        Task unlocking = Task.Run(() =>
        {
            Thread.Sleep(50);
            locked.Dispose();
        });
        _store.SaveToDisk(new SaveData { BuildCount = 2 });
        unlocking.Wait();
        Assert.That(_store.LoadAsync().Result.BuildCount, Is.EqualTo(2));
    }

    [Test]
    public void Save_KeepsPreviousFileWhenLockedForLong()
    {
        // 계속 잠겨 있으면 멈추지 않고 오류를 내며, 이전 파일은 그대로 남음
        _store.SaveToDisk(new SaveData { BuildCount = 1 });
        using (Lock())
        {
            Assert.That(
                () => _store.SaveToDisk(new SaveData { BuildCount = 2 }),
                Throws.InstanceOf<IOException>().Or.InstanceOf<System.UnauthorizedAccessException>());
        }

        Assert.That(_store.LoadAsync().Result.BuildCount, Is.EqualTo(1));
    }

    [Test]
    public void Load_RejectsBrokenFile()
    {
        new SaveFolder(_path).Write("save.json", "{\"version\":");
        Assert.Throws<SaveDataException>(() => _store.LoadAsync().GetAwaiter().GetResult());
    }

    [Test]
    public void Load_KeepsOutdatedFileAndStartsNew()
    {
        // 이어서 할 수 없는 예전 저장은 따로 남기고 처음부터 시작함
        const string old = "{\"version\":1,\"amounts\":{\"KnowHow\":5.0}}";
        SaveFolder folder = new(_path);
        folder.Write("save.json", old);
        Assert.That(_store.LoadAsync().Result, Is.Null);
        Assert.That(_store.HasOutdatedSave, Is.True);

        _store.SaveToDisk(new SaveData { BuildCount = 1 });
        Assert.That(folder.Read("save-old.json"), Is.EqualTo(old));
        Assert.That(_store.LoadAsync().Result.BuildCount, Is.EqualTo(1));
        Assert.That(_store.HasOutdatedSave, Is.False);
    }

    private FileStream Lock()
    {
        return new FileStream(Path.Combine(_path, "save.json"), FileMode.Open, FileAccess.Read, FileShare.None);
    }
}
