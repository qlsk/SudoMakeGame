using System;
using System.Collections.Generic;

// 가상 파일 시스템의 파일 또는 폴더 하나
public class VirtualFile
{
    // 폴더 안의 파일(이름으로 찾음, 대소문자 구분)
    private readonly Dictionary<string, VirtualFile> _children = new();

    // 파일 이름(루트는 빈 문자열)
    public string Name { get; }

    // 파일 종류
    public VirtualFileType Type { get; }

    // 파일 내용(cat으로 읽음)
    public string Content { get; set; }

    // 상위 폴더(루트는 null)
    public VirtualFile Parent { get; private set; }

    public bool IsDirectory => Type == VirtualFileType.Directory;

    // 점으로 시작하는 파일은 숨김 파일
    public bool IsHidden => Name.StartsWith('.');

    // 폴더 안의 파일 목록(순서 없음)
    public IReadOnlyCollection<VirtualFile> Children => _children.Values;

    public VirtualFile(string name, VirtualFileType type, string content = "")
    {
        Name = name;
        Type = type;
        Content = content;
    }

    // 이 폴더 안에 파일이나 폴더를 넣는다
    public void Add(VirtualFile child)
    {
        // 이 파일이 폴더일 때만 안에 넣을 수 있음(넣는 파일은 어떤 종류든 가능)
        if (!IsDirectory)
        {
            throw new InvalidOperationException($"{Name}은 폴더가 아닙니다.");
        }

        child.Parent = this;
        _children.Add(child.Name, child);
    }

    // 이름으로 폴더 안의 파일을 지운다(없으면 아무것도 하지 않음)
    public void Remove(string name)
    {
        _children.Remove(name);
    }

    // 이름으로 폴더 안의 파일을 찾는다(없으면 null)
    public VirtualFile GetChild(string name)
    {
        return _children.TryGetValue(name, out VirtualFile child) ? child : null;
    }
}
