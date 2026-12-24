using System.Threading.Tasks;

// 진행 데이터를 불러오고 저장하는 곳(로컬 또는 Supabase)
public interface ISaveStore
{
    // 마지막으로 불러올 때 이어서 할 수 없는 예전 저장이 있었는지 여부(따로 보관하고 새로 시작함)
    bool HasOutdatedSave { get; }

    // 저장된 진행을 불러온다(없거나 이어서 할 수 없는 예전 저장이면 null, 읽을 수 없으면 SaveDataException)
    Task<SaveData> LoadAsync();

    // 진행을 저장한다(서버에 저장하지 못하면 PC에 남긴 뒤 ServerException)
    Task SaveAsync(SaveData data);

    // 서버를 기다리지 않고 PC에 바로 남긴다(게임이 꺼질 때 씀)
    void SaveToDisk(SaveData data);
}
