using System;
using System.Collections.Generic;

// 입력 중인 단어에 맞는 명령어와 파일 이름을 찾아 자동 완성하는 클래스
public class AutoCompleter
{
    private const string ExecutablePrefix = "./";
    private const string DirectoryOnlyCommand = "cd";
    private const char PathSeparator = '/';
    private const char HiddenPrefix = '.';
    private const char WordSeparator = ' ';

    private readonly CommandShell _shell;

    public AutoCompleter(CommandShell shell)
    {
        _shell = shell;
    }

    // 캐럿 앞의 글자로 후보를 찾고(이름순) 캐럿 자리에 채울 글자를 돌려준다
    public string Complete(TerminalSession session, string textBeforeCaret, List<string> candidates)
    {
        candidates.Clear();

        // 캐럿 바로 앞의 단어와 그 앞부분으로 나눔
        int wordStart = textBeforeCaret.LastIndexOf(WordSeparator) + 1;
        string word = textBeforeCaret.Substring(wordStart);
        string commandName = GetCommandName(textBeforeCaret.Substring(0, wordStart));

        // 단어에서 이미 입력한 이름 부분(경로면 마지막 / 뒤)
        string typedName = word;
        if (commandName == null && !word.StartsWith(ExecutablePrefix, StringComparison.Ordinal))
        {
            // 첫 단어는 명령어 이름
            AddCommands(typedName, candidates);
        }
        else
        {
            // 나머지 단어와 ./로 시작하는 첫 단어는 파일 경로
            int nameStart = word.LastIndexOf(PathSeparator) + 1;
            typedName = word.Substring(nameStart);
            AddFiles(session, word.Substring(0, nameStart), typedName, commandName, candidates);
        }

        if (candidates.Count == 0)
        {
            return string.Empty;
        }

        // 후보들의 공통 부분에서 이미 입력한 만큼을 뺌
        candidates.Sort(string.CompareOrdinal);
        string completion = GetCommonPrefix(candidates).Substring(typedName.Length);

        // 후보가 하나면 다음 단어를 바로 쓰도록 띄움(폴더는 경로를 이어 쓰도록 띄우지 않음)
        if (candidates.Count == 1 && candidates[0][^1] != PathSeparator)
        {
            completion += WordSeparator;
        }

        return completion;
    }

    // 앞부분의 첫 단어를 명령어 이름으로 꺼낸다(없으면 null)
    private static string GetCommandName(string text)
    {
        string[] words = text.Split(WordSeparator, StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 0 ? words[0] : null;
    }

    // 입력한 글자로 시작하는 쓸 수 있는 명령어를 후보에 넣는다
    private void AddCommands(string typedName, List<string> candidates)
    {
        foreach (ICommand command in _shell.Commands)
        {
            if (command.Name.StartsWith(typedName, StringComparison.Ordinal) && _shell.IsAvailable(command))
            {
                candidates.Add(command.Name);
            }
        }
    }

    // 폴더 안에서 입력한 글자로 시작하는 파일을 후보에 넣는다(commandName이 null이면 실행할 파일)
    private static void AddFiles(
        TerminalSession session, string directoryPath, string typedName, string commandName, List<string> candidates)
    {
        // 경로가 없으면 현재 폴더에서 찾음
        VirtualFile directory = directoryPath.Length == 0
            ? session.CurrentDirectory
            : session.FileSystem.Resolve(session.CurrentDirectory, directoryPath);
        if (directory == null || !directory.IsDirectory)
        {
            return;
        }

        // 숨김 파일은 볼 수 있고 점을 직접 입력했을 때만 넣음
        bool includeHidden = session.FileSystem.CanSeeHidden && typedName.StartsWith(HiddenPrefix);

        foreach (VirtualFile file in directory.Children)
        {
            if (!file.Name.StartsWith(typedName, StringComparison.Ordinal) || (file.IsHidden && !includeHidden))
            {
                continue;
            }

            // 폴더는 하위 경로로 이어질 수 있어 항상 넣음
            if (file.IsDirectory)
            {
                candidates.Add(file.Name + PathSeparator);
                continue;
            }

            // cd는 폴더만, 첫 단어는 실행 파일만 받음
            bool isAllowed = commandName == null
                ? file.Type == VirtualFileType.Executable
                : commandName != DirectoryOnlyCommand;
            if (isAllowed)
            {
                candidates.Add(file.Name);
            }
        }
    }

    // 이름순으로 정렬된 후보들의 공통된 앞부분을 구한다
    private static string GetCommonPrefix(List<string> candidates)
    {
        // 정렬되어 있으므로 처음과 마지막만 비교하면 됨
        string first = candidates[0];
        string last = candidates[^1];
        int length = 0;
        while (length < first.Length && length < last.Length && first[length] == last[length])
        {
            length++;
        }

        return first.Substring(0, length);
    }
}
