using System;
using UnityEngine;

// 재화 하나의 종류와 양(비용과 보상에 씀)
[Serializable]
public struct ResourceAmount
{
    // 재화 종류
    [SerializeField] private ResourceType _type;

    // 양
    [SerializeField] private double _amount;

    public ResourceType Type => _type;
    public double Amount => _amount;

    public ResourceAmount(ResourceType type, double amount)
    {
        _type = type;
        _amount = amount;
    }
}
