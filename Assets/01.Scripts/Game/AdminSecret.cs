using System;
using System.Globalization;

// 세이브마다 무작위로 만드는 관리자 암호와 zip 비밀번호, 단서를 찾은 상태를 보관하는 클래스(규칙은 GDD 6장)
public class AdminSecret
{
    // 암호를 나누는 조각 수(ls -a, unzip, grep)
    public const int PieceCount = 3;

    private const string Letters = "abcdefghijklmnopqrstuvwxyz";
    private const string Digits = "0123456789";

    // zip 비밀번호 뒤에 붙이는 두 자리 숫자의 범위
    private const int ZipNumberMin = 10;
    private const int ZipNumberMax = 100;

    // zip 비밀번호 앞부분에 쓰는 개발 용어
    private static readonly string[] ZipWords =
    {
        "pixel", "sprite", "shader", "kernel", "vertex", "daemon", "socket", "buffer", "bitmap", "render",
    };

    // 관리자 암호(영문 소문자와 숫자)
    public string Password { get; private set; }

    // .secret.zip의 비밀번호
    public string ZipPassword { get; private set; }

    // .secret.zip을 풀어 design_note.txt를 꺼냈는지 여부
    public bool HasExtractedNote { get; private set; }

    private AdminSecret(string password, string zipPassword)
    {
        Password = password;
        ZipPassword = zipPassword;
    }

    // 밸런스의 자릿수 범위로 새 암호와 zip 비밀번호를 만든다
    public static AdminSecret Create(BalanceData balance, Random random)
    {
        // 자릿수를 고르고 영문 소문자와 숫자를 섞어 채움
        int length = random.Next(balance.PasswordMinLength, balance.PasswordMaxLength + 1);
        char[] password = new char[length];
        const string characters = Letters + Digits;
        for (int i = 0; i < length; i++)
        {
            password[i] = characters[random.Next(characters.Length)];
        }

        // 문자와 숫자가 각각 1개 이상 들어가도록 한 자리를 바꿈
        string text = new(password);
        if (text.IndexOfAny(Digits.ToCharArray()) < 0)
        {
            password[random.Next(length)] = Digits[random.Next(Digits.Length)];
        }
        else if (text.IndexOfAny(Letters.ToCharArray()) < 0)
        {
            password[random.Next(length)] = Letters[random.Next(Letters.Length)];
        }

        // zip 비밀번호는 개발 용어와 두 자리 숫자
        string zipPassword = ZipWords[random.Next(ZipWords.Length)]
            + random.Next(ZipNumberMin, ZipNumberMax).ToString(CultureInfo.InvariantCulture);
        return new AdminSecret(new string(password), zipPassword);
    }

    // 조각이 암호에서 시작하는 자리를 구한다(index가 PieceCount면 암호 길이)
    public int GetPieceStart(int index)
    {
        // 고르게 나누고 남는 글자는 뒤 조각부터 하나씩 더 받음
        int baseLength = Password.Length / PieceCount;
        int longPieces = Password.Length % PieceCount;
        int shortPieces = PieceCount - longPieces;
        return index * baseLength + Math.Max(0, index - shortPieces);
    }

    // 조각 하나를 슬라이스 표기로 돌려준다(예: PASS[0:3] = "k7x")
    public string FormatPiece(int index)
    {
        int start = GetPieceStart(index);
        int end = GetPieceStart(index + 1);
        return $"PASS[{start}:{end}] = \"{Password.Substring(start, end - start)}\"";
    }

    // design_note.txt를 꺼냈다고 기록한다
    public void MarkNoteExtracted()
    {
        HasExtractedNote = true;
    }

    // 저장한 값으로 바꾼다(암호가 없던 예전 저장이면 지금 만든 암호를 그대로 씀)
    public void Restore(string password, string zipPassword, bool hasExtractedNote)
    {
        if (!string.IsNullOrEmpty(password) && !string.IsNullOrEmpty(zipPassword))
        {
            Password = password;
            ZipPassword = zipPassword;
        }

        HasExtractedNote = hasExtractedNote;
    }
}
