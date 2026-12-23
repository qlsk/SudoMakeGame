using System;
using System.IO;
using System.IO.Compression;
using System.Text;

// 같은 줄이 많이 반복되는 긴 글(build.log)을 압축해 저장 크기를 줄이는 클래스
public static class TextCompressor
{
    // 글을 gzip으로 압축해 base64 문자열로 바꾼다(null이면 null)
    public static string Compress(string text)
    {
        if (text == null)
        {
            return null;
        }

        using MemoryStream output = new();
        using (GZipStream gzip = new(output, CompressionLevel.Fastest))
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            gzip.Write(bytes, 0, bytes.Length);
        }

        return Convert.ToBase64String(output.ToArray());
    }

    // 압축한 문자열을 원래 글로 되돌린다(null이면 null, 깨졌으면 SaveDataException)
    public static string Decompress(string compressed)
    {
        if (compressed == null)
        {
            return null;
        }

        try
        {
            using MemoryStream input = new(Convert.FromBase64String(compressed));
            using GZipStream gzip = new(input, CompressionMode.Decompress);
            using StreamReader reader = new(gzip, Encoding.UTF8);
            return reader.ReadToEnd();
        }
        catch (Exception exception) when (exception is FormatException or IOException or InvalidDataException)
        {
            throw new SaveDataException("저장 데이터가 깨져서 읽을 수 없습니다.", exception);
        }
    }
}
