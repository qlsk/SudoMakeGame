using System.IO;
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
        _store.SaveAsync(new SaveData { FormatCount = 1 }).Wait();
        _store.SaveAsync(new SaveData { FormatCount = 2 }).Wait();

        // 게임을 다시 켠 것처럼 새로 만든 저장소로 읽음
        ISaveStore reopened = new LocalSaveStore(new SaveFolder(_path));
        Assert.That(reopened.LoadAsync().Result.FormatCount, Is.EqualTo(2));
        Assert.That(Directory.GetFiles(_path), Has.Length.EqualTo(1));
    }

    [Test]
    public void Load_RejectsBrokenFile()
    {
        new SaveFolder(_path).Write("save.json", "{\"version\":");
        Assert.Throws<SaveDataException>(() => _store.LoadAsync().GetAwaiter().GetResult());
    }
}
