using System;
using UnityEngine;

// 재화 하나의 이름
[Serializable]
public class ResourceBalance
{
    // 재화 종류
    [SerializeField] private ResourceType _type;

    // 화면에 보일 이름
    [SerializeField] private string _displayName;

    public ResourceType Type => _type;
    public string DisplayName => _displayName;
}
