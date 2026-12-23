using System;
using System.Collections.Generic;

// 입력한 줄을 명령어와 인자로 나누고 맞는 명령어를 실행하는 클래스
public class CommandShell
{
    private const char PathSeparator = '/';

    // 계정 없이 로컬로 할 때의 이름
    private const string LocalUserName = "user";

    private static readonly char[] Separators = { ' ', '\t' };

    // 이름으로 명령어를 찾는 표
    private readonly Dictionary<string, ICommand> _commands = new();

    // 등록한 순서대로 보관(help 출력 순서)
    private readonly List<ICommand> _commandList = new();

    // 해금해야 쓸 수 있는 명령어와 그 조건(없으면 항상 사용 가능)
    private readonly Dictionary<ICommand, Func<bool>> _conditions = new();

    // 실행 파일 이름으로 프로그램을 만드는 표
    private readonly Dictionary<string, Func<IProgram>> _programs = new();

    // 입력 중인 단어를 채우는 자동 완성
    private readonly AutoCompleter _autoCompleter;

    // 로그인한 아이디를 돌려주는 함수(로컬이면 null을 돌려줌)
    private readonly Func<string> _getLoginId;

    // 프롬프트와 sudo에 보일 이름(로그인했으면 아이디)
    public string UserName => _getLoginId?.Invoke() ?? LocalUserName;

    // 등록된 명령어 목록(등록 순서, 잠긴 명령어 포함)
    public IReadOnlyList<ICommand> Commands => _commandList;

    // hasPaneRoom은 pane을 하나 더 띄울 수 있는지 알려 준다(넣지 않으면 항상 가능)
    // createOption은 option을 만든다(넣지 않으면 option을 실행할 수 없음)
    // getLoginId는 로그인한 아이디를 돌려준다(넣지 않으면 로컬)
    public CommandShell(
        GameState state,
        Func<bool> hasPaneRoom = null,
        Func<IProgram> createOption = null,
        Func<string> getLoginId = null)
    {
        _getLoginId = getLoginId;
        _autoCompleter = new AutoCompleter(this);

        // 기본 명령어 등록(README의 기본 명령어 순서)
        Register(new HelpCommand(this));
        Register(new LsCommand());
        Register(new CdCommand());
        Register(new CatCommand(state));
        Register(new ClearCommand());

        // 암호 탐색 명령어는 포맷 업그레이드를 사야 쓸 수 있음
        Register(new UnzipCommand(state), () => state.HasFormatUpgrade(FormatUpgradeType.Unzip));
        Register(new GrepCommand(), () => state.HasFormatUpgrade(FormatUpgradeType.Grep));

        // 최종 명령어는 처음부터 쓸 수 있고 암호를 맞혀야 엔딩
        Register(new SudoCommand(state));

        // 게임 프로그램 등록(실행할 때마다 새로 만듦)
        _programs.Add(ProgramNames.Code, () => new CodeProgram(state));
        _programs.Add(ProgramNames.Stats, () => new StatsProgram(state));
        _programs.Add(ProgramNames.Build, () => new BuildProgram(state));
        _programs.Add(ProgramNames.Release, () => new ReleaseProgram(state));
        _programs.Add(ProgramNames.Learn, () => new LearnProgram(state));
        _programs.Add(ProgramNames.Upgrade, () => new UpgradeProgram(state));
        _programs.Add(ProgramNames.Debug, () => new DebugProgram(state));
        _programs.Add(ProgramNames.Ai, () => new AiProgram(state, hasPaneRoom ?? (() => true)));
        _programs.Add(ProgramNames.Format, () => new FormatProgram(state));
        if (createOption != null)
        {
            _programs.Add(ProgramNames.Option, createOption);
        }
    }

    // 명령어 한 줄을 해석해 실행한다
    public void Execute(TerminalSession session, string commandLine)
    {
        // 공백으로 나눠 첫 단어는 명령어, 나머지는 인자로 씀
        string[] tokens = commandLine.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return;
        }

        string name = tokens[0];
        string[] args = tokens[1..];

        // 프로그램은 /가 들어간 경로로만 실행하고 맨 이름은 기본 명령어로만 찾음
        if (name.Contains(PathSeparator))
        {
            RunExecutable(session, name);
            return;
        }

        // 이름에 맞는 명령어 실행(잠긴 명령어는 없는 명령어로 처리)
        if (_commands.TryGetValue(name, out ICommand command) && IsAvailable(command))
        {
            command.Execute(session, args);
            return;
        }

        // 없는 명령어 안내(이미 생긴 프로그램의 이름이면 실행하는 방법도 알려 줌)
        session.AppendOutput($"bash: <noparse>{name}</noparse>: command not found");
        if (session.FileSystem.Bin.GetChild(name) != null)
        {
            session.ShowNotice($"프로그램은 ./이름 으로 실행하세요: {GetRunPath(session, name)}");
        }
    }

    // 지금 폴더에서 프로그램을 실행할 때 입력할 경로를 만든다
    private static string GetRunPath(TerminalSession session, string name)
    {
        VirtualFileSystem fileSystem = session.FileSystem;
        if (session.CurrentDirectory == fileSystem.Bin)
        {
            return $"./{name}";
        }

        // 루트에서는 ./bin/이름, 다른 폴더에서는 어디서나 통하는 ~/bin/이름
        return session.CurrentDirectory == fileSystem.Root
            ? $"./{fileSystem.Bin.Name}/{name}"
            : $"{fileSystem.GetPath(fileSystem.Bin)}/{name}";
    }

    // 명령어를 지금 쓸 수 있는지 확인한다
    public bool IsAvailable(ICommand command)
    {
        return !_conditions.TryGetValue(command, out Func<bool> isUnlocked) || isUnlocked();
    }

    // 캐럿 앞의 글자를 자동 완성해 채울 글자를 돌려주고 후보를 목록에 담는다
    public string Complete(TerminalSession session, string textBeforeCaret, List<string> candidates)
    {
        return _autoCompleter.Complete(session, textBeforeCaret, candidates);
    }

    // 경로로 실행 파일을 찾아 실행한다(예: ./bin/code, ~/bin/code)
    private void RunExecutable(TerminalSession session, string path)
    {
        // 파일을 찾고 종류에 맞게 안내
        VirtualFile file = session.FileSystem.Resolve(session.CurrentDirectory, path);
        if (file == null)
        {
            session.AppendOutput($"bash: <noparse>{path}</noparse>: No such file or directory");
            return;
        }

        if (file.IsDirectory)
        {
            session.AppendOutput($"bash: <noparse>{path}</noparse>: Is a directory");
            return;
        }

        if (file.Type != VirtualFileType.Executable)
        {
            session.AppendOutput($"bash: <noparse>{path}</noparse>: Permission denied");
            return;
        }

        // 실행 파일에 맞는 프로그램을 만들어 실행
        if (!_programs.TryGetValue(file.Name, out Func<IProgram> createProgram))
        {
            session.AppendOutput($"bash: <noparse>{path}</noparse>: cannot execute binary file");
            return;
        }

        session.StartProgram(createProgram());
    }

    // 명령어를 이름으로 찾을 수 있게 등록한다(isUnlocked를 넣으면 그 조건을 채울 때만 쓸 수 있음)
    private void Register(ICommand command, Func<bool> isUnlocked = null)
    {
        _commands.Add(command.Name, command);
        _commandList.Add(command);
        if (isUnlocked != null)
        {
            _conditions.Add(command, isUnlocked);
        }
    }
}
