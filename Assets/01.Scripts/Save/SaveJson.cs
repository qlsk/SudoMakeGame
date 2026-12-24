using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

// 저장 데이터를 JSON으로 바꾸고 되돌리는 클래스
public static class SaveJson
{
    // 포맷을 없애면서 뺀 재화(권한 조각). 예전 저장에 남아 있으면 이 값만 건너뜀
    private const string RemovedResource = "PermissionFragment";

    // 키는 camelCase, enum은 숫자 대신 이름으로 저장
    private static readonly JsonSerializerSettings Settings = new()
    {
        ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy() },
        Converters = { new StringEnumConverter() },
        Error = SkipRemovedResource,
    };

    public static string Serialize(SaveData data)
    {
        return JsonConvert.SerializeObject(data, Settings);
    }

    // JSON을 저장 데이터로 되돌린다(읽을 수 없으면 SaveDataException)
    public static SaveData Deserialize(string json)
    {
        SaveData data;
        try
        {
            data = JsonConvert.DeserializeObject<SaveData>(json, Settings);
        }
        catch (JsonException exception)
        {
            throw new SaveDataException("저장 데이터가 깨져서 읽을 수 없습니다.", exception);
        }

        if (data == null)
        {
            throw new SaveDataException("저장 데이터가 비어 있습니다.");
        }

        // 이전 버전의 게임이 새 저장 데이터를 덮어쓰지 않게 막음
        if (data.Version > SaveData.CurrentVersion)
        {
            throw new SaveDataException("더 새로운 버전의 게임에서 저장한 데이터입니다. 게임을 업데이트하세요.");
        }

        return data;
    }

    // 없앤 재화 때문에 예전 저장 전체를 읽지 못하는 일을 막는다(다른 오류는 그대로 알림)
    private static void SkipRemovedResource(object sender, ErrorEventArgs args)
    {
        if (Equals(args.ErrorContext.Member, RemovedResource))
        {
            args.ErrorContext.Handled = true;
        }
    }
}
