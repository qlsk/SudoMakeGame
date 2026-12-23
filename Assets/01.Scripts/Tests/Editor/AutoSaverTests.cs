using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;

// 자동 저장이 GDD에 적힌 때마다 일어나는지 확인하는 테스트
public class AutoSaverTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private FakeStore _store;
    private AutoSaver _saver;
    private int _progress;

    [SetUp]
    public void SetUp()
    {
        _store = new FakeStore();
        _progress = 0;
        _saver = new AutoSaver(_store, () => new SaveData { FormatCount = _progress });
    }

    [Test]
    public void Saves_EveryThirtySeconds()
    {
        _saver.Tick(29.9d);
        Assert.That(_store.Saved, Is.Empty);
        _saver.Tick(0.1d);
        Assert.That(_store.Saved, Has.Count.EqualTo(1));
        _saver.Tick(29.9d);
        Assert.That(_store.Saved, Has.Count.EqualTo(1));
        _saver.Tick(0.1d);
        Assert.That(_store.Saved, Has.Count.EqualTo(2));
    }

    [Test]
    public void Request_SavesSoonButGroupsRepeats()
    {
        // 저장한 지 오래됐으면 바로, 연달아 요청하면 2초에 한 번만 저장
        _saver.Tick(5d);
        _saver.Request();
        _saver.Tick(0.01d);
        Assert.That(_store.Saved, Has.Count.EqualTo(1));
        for (int i = 0; i < 10; i++)
        {
            _progress++;
            _saver.Request();
            _saver.Tick(0.1d);
        }

        Assert.That(_store.Saved, Has.Count.EqualTo(1));
        _saver.Tick(1d);
        Assert.That(_store.Saved, Is.EqualTo(new[] { 0, 10 }));
    }

    [Test]
    public void Tick_WaitsForRunningSave()
    {
        _store.Waiting = new TaskCompletionSource<bool>();
        _saver.Tick(30d);
        _saver.Tick(30d);
        Assert.That(_store.Saved, Has.Count.EqualTo(1));
        _store.Waiting.SetResult(true);
        _saver.Tick(0.1d);
        Assert.That(_store.Saved, Has.Count.EqualTo(2));
    }

    [Test]
    public void Failure_IsReportedAndRetried()
    {
        int changes = 0;
        _saver.ErrorChanged += () => changes++;
        _store.Error = new ServerException(ServerError.Offline);
        _saver.Tick(30d);
        _saver.Tick(30d);
        Assert.That(_saver.Error, Is.SameAs(_store.Error));
        Assert.That(changes, Is.EqualTo(1));

        _store.Error = null;
        _saver.Tick(30d);
        Assert.That(_saver.Error, Is.Null);
        Assert.That(changes, Is.EqualTo(2));
        Assert.That(_store.Saved, Has.Count.EqualTo(3));
    }

    [Test]
    public void DiskFailure_DoesNotBreakGame()
    {
        _store.Error = new IOException("디스크가 가득 참");
        Assert.DoesNotThrow(() => _saver.Tick(30d));
        Assert.That(_saver.Error, Is.InstanceOf<IOException>());
    }

    [Test]
    public void LoginElsewhere_StopsSaving()
    {
        _store.Error = new ServerException(ServerError.SavedElsewhere);
        _saver.Tick(30d);
        Assert.That(_saver.IsStopped, Is.True);
        _saver.Request();
        _saver.Tick(30d);
        _saver.FinishAsync().Wait();
        Assert.That(_store.Saved, Has.Count.EqualTo(1));
        Assert.That(_store.Disk, Is.Empty);
    }

    [Test]
    public void Finish_KeepsLatestProgressOnDiskFirst()
    {
        // 저장이 끝나지 않은 채 꺼도 마지막 진행이 PC에 남음
        _store.Waiting = new TaskCompletionSource<bool>();
        _saver.Tick(30d);
        _progress = 7;
        Task finishing = _saver.FinishAsync();
        Assert.That(finishing.IsCompleted, Is.False);
        Assert.That(_store.Disk, Is.EqualTo(new[] { 7 }));

        // 기다리던 저장이 끝나면 마지막 진행도 저장
        _store.Waiting.SetResult(true);
        Assert.That(finishing.IsCompleted, Is.True);
        Assert.That(_store.Saved, Is.EqualTo(new[] { 0, 7 }));
        Assert.That(_store.Disk, Is.EqualTo(new[] { 7, 7 }));
    }

    [Test]
    public void GameState_AsksToSaveAfterPurchaseReleaseAndFormat()
    {
        GameState state = new(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        int requests = 0;
        state.CheckpointReached += () => requests++;

        state.AddKnowledge(KnowledgeType.Terminal);
        Assert.That(requests, Is.EqualTo(1));
        state.AddUpgradeLevel(UpgradeType.Hdd);
        Assert.That(requests, Is.EqualTo(2));
        state.AddFormatUpgrade(FormatUpgradeType.ListAll);
        Assert.That(requests, Is.EqualTo(3));
        foreach (ResourceAmount cost in state.Agents.GetCosts())
        {
            state.Add(cost.Type, cost.Amount);
        }

        Assert.That(state.Agents.TryBuy(), Is.True);
        Assert.That(requests, Is.EqualTo(4));
        state.Add(ResourceType.Package, 1d);
        Assert.That(ReleaseResult.TryRelease(state, out _), Is.True);
        Assert.That(requests, Is.EqualTo(5));
        state.Format();
        Assert.That(requests, Is.EqualTo(6));

        // 타이핑처럼 자주 일어나는 일은 30초마다 하는 저장에 맡김
        state.WriteCode();
        state.Tick(1d);
        Assert.That(requests, Is.EqualTo(6));
    }

    // 저장한 값을 기록하고 실패와 기다림을 흉내 내는 저장소
    private class FakeStore : ISaveStore
    {
        public List<int> Saved { get; } = new();
        public List<int> Disk { get; } = new();
        public Exception Error { get; set; }
        public TaskCompletionSource<bool> Waiting { get; set; }

        public Task<SaveData> LoadAsync()
        {
            return Task.FromResult<SaveData>(null);
        }

        public Task SaveAsync(SaveData data)
        {
            Saved.Add(data.FormatCount);
            return Error != null ? Task.FromException(Error) : Waiting?.Task ?? Task.CompletedTask;
        }

        public void SaveToDisk(SaveData data)
        {
            Disk.Add(data.FormatCount);
        }
    }
}
