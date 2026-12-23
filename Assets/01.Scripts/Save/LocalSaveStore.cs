using System.Threading.Tasks;

// 계정 없이 플레이하는 진행을 이 PC의 파일 하나에 저장하는 클래스
public class LocalSaveStore : ISaveStore
{
    private const string FileName = "save.json";

    private readonly SaveFolder _folder;

    public LocalSaveStore(SaveFolder folder)
    {
        _folder = folder;
    }

    public Task<SaveData> LoadAsync()
    {
        string json = _folder.Read(FileName);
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
