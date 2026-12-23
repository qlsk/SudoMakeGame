using System;
using System.Collections.Generic;

// 모든 pane이 함께 쓰는 가상 파일 시스템
public class VirtualFileSystem
{
    private const string HomeSymbol = "~";
    private const char Separator = '/';
    private const string CurrentDirectoryName = ".";
    private const string ParentDirectoryName = "..";
    private const string ReadmeFileName = "README.txt";
    private const string BuildLogFileName = "build.log";

    // 루트 폴더(프롬프트에는 ~로 표시)
    public VirtualFile Root { get; }

    // 루트의 README.txt(읽으면 code가 열림)
    public VirtualFile Readme { get; }

    // 숨김 파일을 찾을 수 있는지 여부(ls -a를 사기 전에는 이름을 직접 입력해도 없는 파일로 처리)
    // TODO: 포맷 업그레이드 ls -a와 연결
    public bool CanSeeHidden { get; set; }

    public VirtualFileSystem()
    {
        // 처음에는 루트에 README.txt만 있고, 프로그램은 ProgramInstaller가 해금될 때 넣음
        Root = new VirtualFile(string.Empty, VirtualFileType.Directory);

        // 화면 분할 안내는 터미널 지식을 배운 뒤 ShowPaneGuide로 표시
        Readme = new VirtualFile(ReadmeFileName, VirtualFileType.File, ReadmeText.Build(false));
        Root.Add(Readme);
    }

    // README.txt에 화면 분할 안내를 넣는다
    public void ShowPaneGuide()
    {
        Readme.Content = ReadmeText.Build(true);
    }

    // build.log의 내용을 돌려준다(첫 빌드 전이면 null)
    public string GetBuildLog()
    {
        return Root.GetChild(BuildLogFileName)?.Content;
    }

    // 저장한 build.log로 바꾼다(null이면 파일이 없는 상태)
    public void RestoreBuildLog(string text)
    {
        Root.Remove(BuildLogFileName);
        if (text != null)
        {
            Root.Add(new VirtualFile(BuildLogFileName, VirtualFileType.File, text));
        }
    }

    // build.log 끝에 줄을 이어 쓴다(첫 빌드 때 루트에 파일을 만듦)
    public void AppendBuildLog(IEnumerable<string> lines)
    {
        string text = string.Join("\n", lines);
        VirtualFile log = Root.GetChild(BuildLogFileName);
        if (log == null)
        {
            Root.Add(new VirtualFile(BuildLogFileName, VirtualFileType.File, text));
            return;
        }

        log.Content += "\n" + text;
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
