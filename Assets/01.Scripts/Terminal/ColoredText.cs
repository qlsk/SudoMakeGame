// 줄을 바꿀 때 나누지 않는 글자 조각(색이 비어 있으면 기본 색)
public readonly struct ColoredText
{
    public string Text { get; }
    public string Color { get; }

    public ColoredText(string text, string color = "")
    {
        Text = text;
        Color = color;
    }

    // 색 태그를 붙인 글자를 돌려준다
    public override string ToString()
    {
        return Color.Length > 0 ? $"<color={Color}>{Text}</color>" : Text;
    }
}
