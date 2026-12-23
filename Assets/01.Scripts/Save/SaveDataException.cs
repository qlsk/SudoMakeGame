using System;

// 저장 데이터가 깨졌거나 더 새로운 버전이라 읽을 수 없을 때의 오류
public class SaveDataException : Exception
{
    public SaveDataException(string message, Exception innerException = null) : base(message, innerException)
    {
    }
}
