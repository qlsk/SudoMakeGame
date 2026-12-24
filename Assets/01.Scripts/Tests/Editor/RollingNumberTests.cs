using NUnit.Framework;

// 숫자가 늘 때만 올라가며 보이고 줄 때는 바로 바뀌는지 확인하는 테스트
public class RollingNumberTests
{
    [Test]
    public void Increase_RollsUpToExactTarget()
    {
        RollingNumber number = new(100d);
        number.SetTarget(400d);
        Assert.That(number.Value, Is.EqualTo(100d));

        // 0.3초의 1/3이 지나면 1/3만큼 올라감
        number.Tick(0.1f);
        Assert.That(number.Value, Is.EqualTo(200d).Within(0.01d));
        Assert.That(number.IsRolling, Is.True);
        number.Tick(0.3f);
        Assert.That(number.Value, Is.EqualTo(400d));
        Assert.That(number.IsRolling, Is.False);
    }

    [Test]
    public void Decrease_ChangesAtOnce()
    {
        // 올라가는 중에 써서 보이던 값보다 적어져도 바로 바뀜
        RollingNumber number = new(100d);
        number.SetTarget(1000d);
        number.Tick(0.1f);
        number.SetTarget(50d);
        Assert.That(number.Value, Is.EqualTo(50d));
        Assert.That(number.IsRolling, Is.False);
    }

    [Test]
    public void SmallIncrease_ChangesAtOnce()
    {
        RollingNumber number = new(0d);
        number.SetTarget(9d);
        Assert.That(number.Value, Is.EqualTo(9d));
        number.SetTarget(19d);
        Assert.That(number.Value, Is.EqualTo(9d));
    }

    [Test]
    public void ContinuousIncrease_NeverExceedsTarget()
    {
        RollingNumber number = new(0d);
        double target = 0d;
        for (int i = 0; i < 100; i++)
        {
            double before = number.Value;
            target += 50d;
            number.SetTarget(target);
            number.Tick(0.016f);
            Assert.That(number.Value, Is.GreaterThan(before).And.LessThanOrEqualTo(target));
        }
    }
}
