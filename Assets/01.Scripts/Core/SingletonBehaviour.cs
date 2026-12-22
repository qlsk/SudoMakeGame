using UnityEngine;

// 씬에 하나만 존재하는 컴포넌트를 Instance로 접근하게 해 주는 제네릭 싱글톤 클래스
public abstract class SingletonBehaviour<T> : MonoBehaviour where T : SingletonBehaviour<T>
{
    public static T Instance { get; private set; }

    protected virtual void Awake()
    {
        // 이미 다른 인스턴스가 있으면 중복된 컴포넌트를 제거한다
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"{typeof(T).Name}이(가) 중복되어 제거합니다.", this);
            Destroy(this);
            return;
        }

        // 자신을 인스턴스로 등록한다
        Instance = (T)this;
    }

    protected virtual void OnDestroy()
    {
        // 도메인 리로드 없이 재생해도 이전 참조가 남지 않도록 등록을 해제한다
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
