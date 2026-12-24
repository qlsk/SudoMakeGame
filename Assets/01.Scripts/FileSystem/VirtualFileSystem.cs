using System;
using System.Collections.Generic;

// 모든 pane이 함께 쓰는 가상 파일 시스템
public class VirtualFileSystem
{
    private const string HomeSymbol = "~";
    private const char Separator = '/';
    private const string CurrentDirectoryName = ".";
    private const string ParentDirectoryName = "..";
    private const string DocsDirectoryName = "docs";
    private const string BinDirectoryName = "bin";
    private const string LogsDirectoryName = "logs";
    private const string ReadmeFileName = "README.txt";
    private const string GuideFileName = "GUIDE.txt";
    private const string BuildLogFileName = "build.log";
    private const string BashHistoryFileName = ".bash_history";
    private const string SecretZipFileName = ".secret.zip";
    private const string DesignNoteFileName = "design_note.txt";

    // build.log를 처음 만들 때 맨 앞에 남기는 줄(단서를 넣기 전이면 null)
    private string _buildIdLine;

    // 루트 폴더(프롬프트에는 ~로 표시)
    public VirtualFile Root { get; }

    // 해금된 프로그램이 생기는 폴더(option만 루트에 두며, 첫 프로그램이 생길 때 루트에 나타남)
    public VirtualFile Bin { get; }

    // docs/의 README.txt와 GUIDE.txt(둘 다 읽으면 code가 열림)
    public VirtualFile Readme { get; }
    public VirtualFile Guide { get; }

    // 루트의 .secret.zip(unzip으로 design_note.txt를 꺼냄, 단서를 넣기 전이면 null)
    public VirtualFile SecretZip { get; private set; }

    // 숨김 파일을 찾을 수 있는지 여부(이정표 파일 시스템을 달성하기 전에는 이름을 직접 입력해도 없는 파일로 처리)
    public bool CanSeeHidden { get; set; }

    public VirtualFileSystem()
    {
        // 처음에는 루트에 docs/만 있고, 프로그램은 ProgramInstaller가 해금될 때 AddProgram으로 넣음
        Root = new VirtualFile(string.Empty, VirtualFileType.Directory);
        Bin = new VirtualFile(BinDirectoryName, VirtualFileType.Directory);
        VirtualFile docs = new(DocsDirectoryName, VirtualFileType.Directory);
        Root.Add(docs);

        // docs/에 조작법과 게임 설명을 둠(화면 분할 안내는 화면을 나눌 수 있게 된 뒤 ShowPaneGuide로 표시)
        Readme = new VirtualFile(ReadmeFileName, VirtualFileType.File, ReadmeText.Build(false));
        docs.Add(Readme);
        Guide = new VirtualFile(GuideFileName, VirtualFileType.File, GuideText.Content);
        docs.Add(Guide);
    }

    // 프로그램의 실행 파일을 만든다(bin/에 처음 넣을 때 폴더도 루트에 만듦)
    public void AddProgram(string name)
    {
        VirtualFile directory = GetProgramDirectory(name);
        if (directory == Bin && Bin.Parent == null)
        {
            Root.Add(Bin);
        }

        directory.Add(new VirtualFile(name, VirtualFileType.Executable));
    }

    // 프로그램의 실행 파일을 찾는다(아직 해금되지 않았으면 null)
    public VirtualFile FindProgram(string name)
    {
        VirtualFile file = GetProgramDirectory(name).GetChild(name);
        return file?.Type == VirtualFileType.Executable ? file : null;
    }

    // README.txt에 화면 분할 안내를 넣는다
    public void ShowPaneGuide()
    {
        Readme.Content = ReadmeText.Build(true);
    }

    // 관리자 암호의 단서를 루트에 넣는다(암호가 바뀌는 불러오기 뒤에 다시 부름)
    public void InstallSecrets(AdminSecret secret)
    {
        // 숨김 파일을 지금 암호로 다시 만듦
        ReplaceFile(new VirtualFile(BashHistoryFileName, VirtualFileType.File, SecretText.BuildBashHistory(secret)));
        SecretZip = new VirtualFile(SecretZipFileName, VirtualFileType.Archive, SecretText.ZipContent);
        ReplaceFile(SecretZip);

        // 이미 꺼낸 기획 메모는 그대로 남김
        Root.Remove(DesignNoteFileName);
        if (secret.HasExtractedNote)
        {
            ExtractDesignNote(secret);
        }

        // 뒷 조각이 없는 예전 build.log는 맨 앞에 넣음
        _buildIdLine = SecretText.BuildBuildIdLine(secret);
        VirtualFile log = FindBuildLog();
        if (log != null && !log.Content.Contains(SecretText.BuildIdKeyword, StringComparison.Ordinal))
        {
            log.Content = _buildIdLine + "\n" + log.Content;
        }
    }

    // .secret.zip에서 꺼낸 design_note.txt를 루트에 만든다
    public void ExtractDesignNote(AdminSecret secret)
    {
        ReplaceFile(new VirtualFile(DesignNoteFileName, VirtualFileType.File, SecretText.BuildDesignNote(secret)));
    }

    // build.log의 내용을 돌려준다(첫 빌드 전이면 null)
    public string GetBuildLog()
    {
        return FindBuildLog()?.Content;
    }

    // 저장한 build.log로 바꾼다(null이면 logs/ 폴더도 없는 상태)
    public void RestoreBuildLog(string text)
    {
        Root.Remove(LogsDirectoryName);
        if (text != null)
        {
            CreateBuildLog(text);
        }
    }

    // build.log 끝에 줄을 이어 쓴다(첫 빌드 때 logs/에 파일을 만들고 뒷 조각 줄을 한 번 남김)
    public void AppendBuildLog(IEnumerable<string> lines)
    {
        string text = string.Join("\n", lines);
        VirtualFile log = FindBuildLog();
        if (log == null)
        {
            if (_buildIdLine != null)
            {
                text = _buildIdLine + "\n" + text;
            }

            CreateBuildLog(text);
            return;
        }

        log.Content += "\n" + text;
    }

    // 프로그램이 있을 폴더를 고른다(설정은 게임 진행과 상관없으므로 루트)
    private VirtualFile GetProgramDirectory(string name)
    {
        return name == ProgramNames.Option ? Root : Bin;
    }

    // logs/의 build.log를 찾는다(첫 빌드 전이면 null)
    private VirtualFile FindBuildLog()
    {
        return Root.GetChild(LogsDirectoryName)?.GetChild(BuildLogFileName);
    }

    // 루트에 logs/를 만들고 build.log를 넣는다
    private void CreateBuildLog(string text)
    {
        VirtualFile logs = new(LogsDirectoryName, VirtualFileType.Directory);
        logs.Add(new VirtualFile(BuildLogFileName, VirtualFileType.File, text));
        Root.Add(logs);
    }

    // 경로로 파일을 찾는다(없거나 숨김 파일을 볼 수 없으면 null)
    public VirtualFile Resolve(VirtualFile current, string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        // ~나 /로 시작하면 루트에서, 아니면 현재 폴더에서 출발
        VirtualFile node = current;
        if (path[0] == Separator)
        {
            node = Root;
        }
        else if (path == HomeSymbol || path.StartsWith(HomeSymbol + Separator, StringComparison.Ordinal))
        {
            node = Root;
            path = path.Substring(HomeSymbol.Length);
        }

        // 경로를 한 단계씩 따라감
        foreach (string part in path.Split(Separator, StringSplitOptions.RemoveEmptyEntries))
        {
            // 파일 아래로는 더 내려갈 수 없음
            if (!node.IsDirectory)
            {
                return null;
            }

            // .은 제자리, ..은 상위 폴더(루트의 상위는 루트)
            if (part == CurrentDirectoryName)
            {
                continue;
            }

            if (part == ParentDirectoryName)
            {
                node = node.Parent ?? Root;
                continue;
            }

            // 하위 파일로 이동, 숨김 파일은 볼 수 있을 때만 찾음
            VirtualFile child = node.GetChild(part);
            if (child == null || (child.IsHidden && !CanSeeHidden))
            {
                return null;
            }

            node = child;
        }

        return node;
    }

    // 루트에 같은 이름의 파일이 있으면 지우고 넣는다
    private void ReplaceFile(VirtualFile file)
    {
        Root.Remove(file.Name);
        Root.Add(file);
    }

    // 파일의 전체 경로를 만든다(예: ~/docs/note.txt)
    public string GetPath(VirtualFile file)
    {
        // 루트까지 올라가며 이름을 모음
        List<string> names = new();
        for (VirtualFile node = file; node != Root; node = node.Parent)
        {
            names.Add(node.Name);
        }

        // 루트부터 순서대로 이어 붙임
        names.Add(HomeSymbol);
        names.Reverse();
        return string.Join(Separator, names);
    }
}
