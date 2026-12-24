using System;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// 로그인한 계정의 진행을 Supabase에 저장하는 클래스
// 불러올 때 새 접속 번호를 서버에 적고, 번호가 그대로일 때만 저장해서 나중에 로그인한 쪽만 저장되게 한다
public class CloudSaveStore : ISaveStore
{
    private const string SavesPath = "/rest/v1/saves";
    private const string ReturnRow = "return=representation";

    // 동시에 로그인한 다른 PC와 번호가 엇갈렸을 때 다시 시도하는 횟수
    private const int MaxClaims = 3;

    private readonly SupabaseClient _client;
    private readonly Account _account;
    private readonly SaveFolder _folder;

    // 불러올 때 정해지는 계정과 접속 번호
    private string _userId;
    private string _sessionId;

    // 다른 PC에서 새로 진행해서, 이 PC에 남아 있던 못 올린 진행을 버렸는지 여부
    public bool HasDiscardedPending { get; private set; }

    public bool HasOutdatedSave { get; private set; }

    // 이어서 할 수 없는 예전 저장을 보관하는 파일(계정마다 하나)
    private string OutdatedFileName => $"save-old-{_userId}.json";

    // 서버에 올리지 못한 진행을 남기는 파일(계정마다 하나)
    private string PendingFileName => $"pending-{_userId}.json";

    public CloudSaveStore(SupabaseClient client, Account account, SaveFolder folder)
    {
        _client = client;
        _account = account;
        _folder = folder;
    }

    public async Task<SaveData> LoadAsync()
    {
        _userId = _account.UserId;
        HasOutdatedSave = false;
        string sessionId = Guid.NewGuid().ToString();
        for (int i = 0; i < MaxClaims; i++)
        {
            // 못 올린 진행은 그 뒤로 다른 곳에서 로그인하지 않았을 때만 이어서 씀
            JObject row = await SendAsync("GET", $"?user_id=eq.{_userId}&select=session_id");
            JObject pending = ReadPending();
            bool usesPending = pending != null && row != null
                && (string)pending["session_id"] == (string)row["session_id"];

            JObject claimed = await ClaimAsync(row, sessionId, usesPending ? pending["data"] : null);
            if (claimed == null)
            {
                continue;
            }

            _sessionId = sessionId;
            _folder.Delete(PendingFileName);
            HasDiscardedPending = pending != null && !usesPending;
            JToken data = claimed["data"];
            return data == null || data.Type == JTokenType.Null ? null : Read(data.ToString());
        }

        throw new ServerException(ServerError.Unknown, "접속 번호를 적지 못했습니다.");
    }

    public async Task SaveAsync(SaveData data)
    {
        JToken json = JToken.Parse(SaveJson.Serialize(data));
        try
        {
            // 다른 곳에서 로그인해 번호가 바뀌었으면 고칠 행이 없음
            string query = $"?user_id=eq.{_userId}&session_id=eq.{_sessionId}&select=session_id";
            JObject saved = await SendAsync("PATCH", query, new JObject { ["data"] = json }, ReturnRow);
            if (saved == null)
            {
                throw new ServerException(ServerError.SavedElsewhere);
            }
        }
        catch (ServerException exception) when (exception.Error != ServerError.SavedElsewhere)
        {
            WritePending(json);
            throw;
        }

        _folder.Delete(PendingFileName);
    }

    public void SaveToDisk(SaveData data)
    {
        WritePending(JToken.Parse(SaveJson.Serialize(data)));
    }

    // 로그인한 계정에 진행이 있는지 확인한다(접속 번호를 바꾸지 않으므로 다른 곳에서 하던 플레이는 그대로)
    public async Task<bool> HasProgressAsync()
    {
        _userId = _account.UserId;
        JObject row = await SendAsync("GET", $"?user_id=eq.{_userId}&select=data");
        return ReadPending() != null || row?["data"] is { Type: not JTokenType.Null };
    }

    // 계정의 진행을 통째로 바꾸고 이 게임에서 이어서 저장할 수 있게 한다
    public async Task ReplaceAsync(SaveData data)
    {
        _userId = _account.UserId;
        JToken json = JToken.Parse(SaveJson.Serialize(data));
        string sessionId = Guid.NewGuid().ToString();
        for (int i = 0; i < MaxClaims; i++)
        {
            // 번호와 진행을 한 번에 적으므로 도중에 실패하면 계정의 진행은 그대로 남음
            JObject row = await SendAsync("GET", $"?user_id=eq.{_userId}&select=session_id");
            if (await ClaimAsync(row, sessionId, json) != null)
            {
                _sessionId = sessionId;
                _folder.Delete(PendingFileName);
                return;
            }
        }

        throw new ServerException(ServerError.Unknown, "접속 번호를 적지 못했습니다.");
    }

    // 서버에서 받은 진행을 되돌린다(이어서 할 수 없는 예전 저장이면 PC에 남기고 null)
    private SaveData Read(string json)
    {
        HasOutdatedSave = SaveJson.IsOutdated(json);
        if (!HasOutdatedSave)
        {
            return SaveJson.Deserialize(json);
        }

        _folder.Write(OutdatedFileName, json);
        return null;
    }

    // 서버의 행에 이 게임의 번호를 적고 진행을 받는다(data를 넣으면 진행도 바꿈, 그 사이 다른 곳에서 먼저 적었으면 null)
    private Task<JObject> ClaimAsync(JObject row, string sessionId, JToken data)
    {
        JObject body = new() { ["session_id"] = sessionId };
        if (data != null)
        {
            body["data"] = data;
        }

        if (row == null)
        {
            body["user_id"] = _userId;
            return SendAsync("POST", "?select=data", body, $"resolution=ignore-duplicates,{ReturnRow}");
        }

        string query = $"?user_id=eq.{_userId}&session_id=eq.{row["session_id"]}&select=data";
        return SendAsync("PATCH", query, body, ReturnRow);
    }

    // 저장 테이블에 요청을 보내고 첫 행을 받는다(없으면 null)
    private async Task<JObject> SendAsync(string method, string query, JObject body = null, string prefer = null)
    {
        string path = SavesPath + query;
        JToken answer;
        try
        {
            string token = await _account.GetAccessTokenAsync();
            answer = await _client.SendAsync(method, path, body, token, prefer);
        }
        catch (ServerException exception) when (exception.Error == ServerError.LoginExpired && _account.UserId != null)
        {
            // PC의 시계가 틀리면 토큰이 먼저 만료될 수 있으므로 한 번만 새로 받아 다시 보냄
            string token = await _account.GetAccessTokenAsync(true);
            answer = await _client.SendAsync(method, path, body, token, prefer);
        }

        return answer is JArray { Count: > 0 } rows ? (JObject)rows[0] : null;
    }

    private void WritePending(JToken data)
    {
        JObject pending = new() { ["session_id"] = _sessionId, ["data"] = data };
        _folder.Write(PendingFileName, pending.ToString(Formatting.None));
    }

    // 못 올린 진행을 읽는다(없거나 깨졌으면 null)
    private JObject ReadPending()
    {
        try
        {
            string json = _folder.Read(PendingFileName);
            return json == null ? null : JObject.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
