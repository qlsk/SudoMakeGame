// code에서 키 1번으로 얻은 코드
public readonly struct CodeGain
{
    // 크리티컬까지 곱해서 얻은 코드
    public double Amount { get; }

    // 크리티컬이 터졌는지 여부
    public bool IsCritical { get; }

    // 자동 완성으로 더 얻은 코드(자동 완성이 되지 않은 키는 0)
    public double Bonus { get; }

    public CodeGain(double amount, bool isCritical, double bonus)
    {
        Amount = amount;
        IsCritical = isCritical;
        Bonus = bonus;
    }
}
