using System;
using System.Collections.Generic;
using System.Text;

// 폴더 안의 파일 목록을 종류별 색으로 출력하는 명령어
public class LsCommand : ICommand
{
    private const string OptionPrefix = "-";
    private const string NameSeparator = "  ";
    private const string DirectorySuffix = "/";

    // 이름을 한 줄로 이어 붙일 때 재사용하는 버퍼
    private readonly StringBuilder _lineBuilder = new();

    // 정렬할 때 재사용하는 목록
    private readonly List<VirtualFile> _files = new();

    public string Name => "ls";
    public string Usage => "ls";
    public string Description => "현재 폴더의 파일 목록";

    public void Execute(TerminalSession session, IReadOnlyList<string> args)
    {
        // TODO: 재부팅 업그레이드 ls -a를 사면 -a로 숨김 파일까지 표시
        if (args.Count > 0 && args[0].StartsWith(OptionPrefix, StringComparison.Ordinal))
        {
            session.AppendOutput($"ls: invalid option -- '<noparse>{args[0].Substring(OptionPrefix.Length)}</noparse>'");
            return;
        }

        // 인자가 없으면 현재 폴더, 있으면 그 경로를 찾음
        VirtualFile target = session.CurrentDirectory;
        if (args.Count > 0)
        {
            target = session.FileSystem.Resolve(session.CurrentDirectory, args[0]);
            if (target == null)
            {
                session.AppendOutput($"ls: cannot access '<noparse>{args[0]}</noparse>': No such file or directory");
                return;
            }
        }

        // 파일이면 그 이름만 출력
        if (!target.IsDirectory)
        {
            session.AppendOutput(FormatName(target));
            return;
        }

        // 숨김 파일을 뺀 목록을 이름순으로 정렬
        _files.Clear();
        foreach (VirtualFile file in target.Children)
        {
            if (!file.IsHidden)
            {
                _files.Add(file);
            }
        }

        // 빈 폴더는 아무것도 출력하지 않음
        if (_files.Count == 0)
        {
            return;
        }

        _files.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

        // 이름을 한 줄로 이어 출력
        _lineBuilder.Clear();
        foreach (VirtualFile file in _files)
        {
            if (_lineBuilder.Length > 0)
            {
                _lineBuilder.Append(NameSeparator);
            }

            _lineBuilder.Append(FormatName(file));
        }

        session.AppendOutput(_lineBuilder.ToString());
    }

    // 파일 이름에 종류별 색을 입힌다(폴더는 이름 뒤에 /)
    private static string FormatName(VirtualFile file)
    {
        string name = file.IsDirectory ? file.Name + DirectorySuffix : file.Name;
        return $"<color={GetColor(file.Type)}>{name}</color>";
    }

    // 파일 종류별 색(README의 색 안내와 같음)
    private static string GetColor(VirtualFileType type)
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
