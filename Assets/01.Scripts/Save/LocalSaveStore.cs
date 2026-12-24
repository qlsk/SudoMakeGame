using System.Threading.Tasks;

// 계정 없이 플레이하는 진행을 이 PC의 파일 하나에 저장하는 클래스
public class LocalSaveStore : ISaveStore
{
    private const string FileName = "save.json";

    // 이어서 할 수 없는 예전 저장을 보관하는 파일
    private const string OutdatedFileName = "save-old.json";

    private readonly SaveFolder _folder;

    public bool HasOutdatedSave { get; private set; }

    public LocalSaveStore(SaveFolder folder)
    {
        _folder = folder;
    }

    public Task<SaveData> LoadAsync()
    {
        string json = _folder.Read(FileName);
        HasOutdatedSave = json != null && SaveJson.IsOutdated(json);
        if (HasOutdatedSave)
        {
            // 새 진행이 덮어쓰기 전에 따로 남김
            _folder.Write(OutdatedFileName, json);
            return Task.FromResult<SaveData>(null);
        }

        return Task.FromResult(json == null ? null : SaveJson.Deserialize(json));
    }

    public Task SaveAsync(SaveData data)
    {
        SaveToDisk(data);
        return Task.CompletedTask;
    }

    public void SaveToDisk(SaveData data)
    {
        _folder.Write(FileName, SaveJson.Serialize(data));
    }
}
