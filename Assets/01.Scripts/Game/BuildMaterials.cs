// 빌드에 넣기로 고른 재료의 개수
public readonly struct BuildMaterials
{
    public int Ideas { get; }
    public int Assets { get; }
    public int Modules { get; }

    public BuildMaterials(int ideas, int assets, int modules)
    {
        Ideas = ideas;
        Assets = assets;
        Modules = modules;
    }
}
