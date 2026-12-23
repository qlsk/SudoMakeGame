using System.IO;

// PC의 저장 폴더에 글 파일을 읽고 쓰는 클래스
public class SaveFolder
{
    private const string TemporaryExtension = ".tmp";

    private readonly string _path;

    public SaveFolder(string path)
    {
        _path = path;
    }

    // 파일의 내용을 읽는다(없으면 null)
    public string Read(string fileName)
    {
        string path = GetPath(fileName);
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    // 파일을 통째로 바꾼다(쓰는 도중에 꺼져도 이전 파일이 깨지지 않게 임시 파일에 쓴 뒤 바꿈)
    public void Write(string fileName, string text)
    {
        Directory.CreateDirectory(_path);
        string path = GetPath(fileName);
        string temporaryPath = path + TemporaryExtension;
        File.WriteAllText(temporaryPath, text);
        if (File.Exists(path))
        {
            File.Replace(temporaryPath, path, null);
        }
        else
        {
            File.Move(temporaryPath, path);
        }
    }

    // 파일을 지운다(없으면 아무것도 하지 않음)
    public void Delete(string fileName)
    {
        string path = GetPath(fileName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private string GetPath(string fileName)
    {
        return Path.Combine(_path, fileName);
    }
}
