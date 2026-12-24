using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

// 저장 데이터를 JSON으로 바꾸고 되돌리는 클래스
public static class SaveJson
{
    // 키는 camelCase, enum은 숫자 대신 이름으로 저장
    private static readonly JsonSerializerSettings Settings = new()
    {
        ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy() },
        Converters = { new StringEnumConverter() },
    };

    // 재화와 성장 방식이 달라 이어서 할 수 없는 예전 저장인지 확인한다(깨진 데이터는 Deserialize에서 알림)
    public static bool IsOutdated(string json)
    {
        try
        {
            return JObject.Parse(json).Value<int?>("version") < SaveData.CurrentVersion;
        }
        catch (Exception exception) when (exception is JsonException or FormatException or InvalidCastException)
        {
            return false;
        }
    }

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
}
