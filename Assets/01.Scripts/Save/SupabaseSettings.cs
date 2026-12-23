using UnityEngine;

// 접속할 Supabase 프로젝트의 주소와 공개 키
// 게임에 그대로 들어가므로 publishable(anon) 키만 넣고 secret(service_role) 키는 절대 넣지 않는다
[CreateAssetMenu(fileName = "SupabaseSettings", menuName = "SudoMakeGame/Supabase Settings")]
public class SupabaseSettings : ScriptableObject
{
    // 프로젝트 주소(예: https://xxxx.supabase.co)
    [SerializeField] private string _url = string.Empty;

    // publishable 키(sb_publishable_...) 또는 이전 방식의 anon 키
    [SerializeField] private string _publishableKey = string.Empty;

    public string Url => _url.Trim().TrimEnd('/');
    public string PublishableKey => _publishableKey.Trim();
}
