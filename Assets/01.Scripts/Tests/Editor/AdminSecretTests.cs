using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 관리자 암호를 GDD 6.1대로 만들고 나누고 저장하는지 확인하는 테스트
public class AdminSecretTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private BalanceData _balance;

    [SetUp]
    public void SetUp()
    {
        _balance = AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath);
    }

    [Test]
    public void Create_MakesLowercaseAndDigitsOfEightToTwelve()
    {
        // 여러 시드로 만들어도 항상 규칙을 지킴
        for (int seed = 0; seed < 500; seed++)
        {
            string password = AdminSecret.Create(_balance, new Random(seed)).Password;
            Assert.That(password.Length, Is.InRange(8, 12), password);
            Assert.That(password.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9'), Is.True, password);
            Assert.That(password.Any(char.IsDigit), Is.True, password);
            Assert.That(password.Any(char.IsLetter), Is.True, password);
        }
    }

    [Test]
    public void Create_DiffersBySave()
    {
        // 세이브마다 다른 암호와 zip 비밀번호
        AdminSecret first = AdminSecret.Create(_balance, new Random(1));
        AdminSecret second = AdminSecret.Create(_balance, new Random(2));
        Assert.That(first.Password, Is.Not.EqualTo(second.Password));
        Assert.That(first.ZipPassword, Is.Not.EqualTo(second.ZipPassword));
        Assert.That(first.ZipPassword, Does.Match("^[a-z]+[0-9]{2}$"));
    }

    [TestCase("k7xq2mf94b", "PASS[0:3] = \"k7x\"", "PASS[3:6] = \"q2m\"", "PASS[6:10] = \"f94b\"")]
    [TestCase("ab12cd34", "PASS[0:2] = \"ab\"", "PASS[2:5] = \"12c\"", "PASS[5:8] = \"d34\"")]
    [TestCase("abc123def45", "PASS[0:3] = \"abc\"", "PASS[3:7] = \"123d\"", "PASS[7:11] = \"ef45\"")]
    [TestCase("abcd1234efgh", "PASS[0:4] = \"abcd\"", "PASS[4:8] = \"1234\"", "PASS[8:12] = \"efgh\"")]
    public void FormatPiece_SplitsEvenlyWithLongerTail(string password, string first, string middle, string last)
    {
        // 나누어떨어지지 않으면 뒤 조각이 더 김(GDD 6.1 예시 포함)
        AdminSecret secret = AdminSecret.Create(_balance, new Random(0));
        secret.Restore(password, "pixel42", false);
        Assert.That(secret.FormatPiece(0), Is.EqualTo(first));
        Assert.That(secret.FormatPiece(1), Is.EqualTo(middle));
        Assert.That(secret.FormatPiece(2), Is.EqualTo(last));
    }

    [Test]
    public void Restore_KeepsSecretThroughSaveAndFormat()
    {
        // 저장했다가 다른 게임 상태로 되살려도 같은 암호
        GameState state = new(_balance);
        state.Secret.MarkNoteExtracted();
        state.Format();
        SaveData data = SaveJson.Deserialize(SaveJson.Serialize(state.Capture()));
        GameState loaded = new(_balance);
        loaded.Restore(data);
        Assert.That(loaded.Secret.Password, Is.EqualTo(state.Secret.Password));
        Assert.That(loaded.Secret.ZipPassword, Is.EqualTo(state.Secret.ZipPassword));
        Assert.That(loaded.Secret.HasExtractedNote, Is.True);
    }

    [Test]
    public void Restore_OldSaveKeepsNewSecret()
    {
        // 암호가 없던 예전 저장을 불러오면 지금 만든 암호를 씀
        GameState state = new(_balance);
        string password = state.Secret.Password;
        state.Restore(new SaveData());
        Assert.That(state.Secret.Password, Is.EqualTo(password));
        Assert.That(state.Secret.ZipPassword, Is.Not.Empty);
    }
}
