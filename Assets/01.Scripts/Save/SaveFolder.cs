using System;
using System.IO;
using System.Threading;

// PC의 저장 폴더에 글 파일을 읽고 쓰는 클래스
public class SaveFolder
{
    private const string TemporaryExtension = ".tmp";

    // 백신이나 동기화 프로그램이 파일을 잠깐 잡고 있을 때 다시 시도하는 횟수와 간격(밀리초)
    private const int MaxAttempts = 10;
    private const int RetryMilliseconds = 20;

    private readonly string _path;

    public SaveFolder(string path)
    {
        _path = path;
    }

    // 파일의 내용을 읽는다(없으면 null)
    public string Read(string fileName)
    {
        string path = GetPath(fileName);
        string text = null;
        Retry(() => text = File.Exists(path) ? File.ReadAllText(path) : null);
        return text;
    }

    // 파일을 통째로 바꾼다(쓰는 도중에 꺼져도 이전 파일이 깨지지 않게 임시 파일에 쓴 뒤 바꿈)
    public void Write(string fileName, string text)
    {
        Directory.CreateDirectory(_path);
        string path = GetPath(fileName);
        string temporaryPath = path + TemporaryExtension;
        Retry(() => File.WriteAllText(temporaryPath, text));
        Retry(() => Replace(temporaryPath, path));
    }

    // 파일을 지운다(없으면 아무것도 하지 않음)
    public void Delete(string fileName)
    {
        // 없는 파일을 지워도 오류가 나지 않지만 폴더는 있어야 함
        if (Directory.Exists(_path))
        {
            Retry(() => File.Delete(GetPath(fileName)));
        }
    }

    // 임시 파일을 진짜 파일로 바꾼다
    private static void Replace(string temporaryPath, string path)
    {
        if (File.Exists(path))
        {
            File.Replace(temporaryPath, path, null);
        }
        else
        {
            File.Move(temporaryPath, path);
        }
    }

    // 파일이 잠겨 있으면 잠깐씩 기다리며 다시 시도한다(끝까지 안 되면 마지막 오류를 냄)
    private static void Retry(Action action)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception exception) when (
                attempt < MaxAttempts && (exception is IOException or UnauthorizedAccessException))
            {
                Thread.Sleep(RetryMilliseconds);
            }
        }
    }

    private string GetPath(string fileName)
    {
        return Path.Combine(_path, fileName);
    }
}
