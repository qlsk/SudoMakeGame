using System;
using System.Collections.Generic;
using System.Text;

// 폴더 안의 파일 목록을 종류별 색으로 출력하는 명령어(ls -a를 사면 숨김 파일까지 표시)
public class LsCommand : ICommand
{
    private const string OptionPrefix = "-";
    private const char AllOption = 'a';
    private const string NameSeparator = "  ";
    private const string DirectorySuffix = "/";
    private const string CurrentDirectoryName = ".";
    private const string ParentDirectoryName = "..";

    // 이름을 한 줄로 이어 붙일 때 재사용하는 버퍼
    private readonly StringBuilder _lineBuilder = new();

    // 정렬할 때 재사용하는 목록
    private readonly List<VirtualFile> _files = new();

    public string Name => "ls";
    public string Usage => "ls";
    public string Description => "현재 폴더의 파일 목록";

    public void Execute(TerminalSession session, IReadOnlyList<string> args)
    {
        // 옵션과 경로를 나눔(-a는 숨김 파일을 볼 수 있을 때만 받음)
        bool showsAll = false;
        string path = null;
        foreach (string arg in args)
        {
            if (!arg.StartsWith(OptionPrefix, StringComparison.Ordinal) || arg == OptionPrefix)
            {
                path ??= arg;
                continue;
            }

            for (int i = OptionPrefix.Length; i < arg.Length; i++)
            {
                if (arg[i] != AllOption || !session.FileSystem.CanSeeHidden)
                {
                    session.AppendOutput($"ls: invalid option -- '<noparse>{arg[i]}</noparse>'");
                    return;
                }

                showsAll = true;
            }
        }

        // 경로가 없으면 현재 폴더, 있으면 그 경로를 찾음
        VirtualFile target = session.CurrentDirectory;
        if (path != null)
        {
            target = session.FileSystem.Resolve(session.CurrentDirectory, path);
            if (target == null)
            {
                session.AppendOutput($"ls: cannot access '<noparse>{path}</noparse>': No such file or directory");
                return;
            }
        }

        // 파일이면 그 이름만 출력
        if (!target.IsDirectory)
        {
            session.AppendOutput(FormatName(target));
            return;
        }

        // 숨김 파일은 -a일 때만 넣고 이름순으로 정렬
        _files.Clear();
        foreach (VirtualFile file in target.Children)
        {
            if (!file.IsHidden || showsAll)
            {
                _files.Add(file);
            }
        }

        _files.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

        // -a는 현재 폴더와 상위 폴더를 맨 앞에 보임
        _lineBuilder.Clear();
        if (showsAll)
        {
            AppendName(FormatDirectoryLink(CurrentDirectoryName));
            AppendName(FormatDirectoryLink(ParentDirectoryName));
        }

        // 이름을 한 줄로 이어 출력(빈 폴더는 아무것도 출력하지 않음)
        foreach (VirtualFile file in _files)
        {
            AppendName(FormatName(file));
        }

        if (_lineBuilder.Length > 0)
        {
            session.AppendOutput(_lineBuilder.ToString());
        }
    }

    // 줄에 이름 하나를 띄워서 붙인다
    private void AppendName(string name)
    {
        if (_lineBuilder.Length > 0)
        {
            _lineBuilder.Append(NameSeparator);
        }

        _lineBuilder.Append(name);
    }

    // 파일 이름에 종류별 색을 입힌다(폴더는 이름 뒤에 /)
    private static string FormatName(VirtualFile file)
    {
        string name = file.IsDirectory ? file.Name + DirectorySuffix : file.Name;
        return $"<color={GetColor(file.Type)}>{name}</color>";
    }

    // .과 ..은 폴더 색으로 이름만 보인다
    private static string FormatDirectoryLink(string name)
    {
        return $"<color={GetColor(VirtualFileType.Directory)}>{name}</color>";
    }

    // 파일 종류별 색(help의 파일 색 안내도 함께 씀)
    public static string GetColor(VirtualFileType type)
    {
        return type switch
        {
            VirtualFileType.Directory => "#58A6FF",
            VirtualFileType.Executable => "#3FB950",
            VirtualFileType.Shortcut => "#39C5CF",
            VirtualFileType.Archive => "#F85149",
            VirtualFileType.Media => "#BC8CFF",
            _ => "#E6EDF3",
        };
    }
}
