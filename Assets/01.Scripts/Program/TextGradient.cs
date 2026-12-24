using System.Text;
using UnityEngine;

// 글자마다 색을 조금씩 바꿔 그라데이션으로 칠하는 클래스(밝은 색 → 기준 색 → 진한 색)
public class TextGradient
{
    private readonly Color32 _light;
    private readonly Color32 _middle;
    private readonly Color32 _dark;

    public TextGradient(Color32 light, Color32 middle, Color32 dark)
    {
        _light = light;
        _middle = middle;
        _dark = dark;
    }

    // position(0~1)에서의 색을 돌려준다
    public Color32 Evaluate(float position)
    {
        float t = Mathf.Clamp01(position) * 2f;
        return t <= 1f ? Color32.Lerp(_light, _middle, t) : Color32.Lerp(_middle, _dark, t - 1f);
    }

    // 글자 하나를 position의 색으로 칠해 붙인다(공백은 칠하지 않고 '<'는 태그로 읽지 않게 막음)
    public void Append(StringBuilder builder, char character, float position)
    {
        if (character == ' ')
        {
            builder.Append(character);
            return;
        }

        string text = character == '<' ? "<noparse><</noparse>" : character.ToString();
        builder.Append(new ColoredText(text, $"#{ColorUtility.ToHtmlStringRGB(Evaluate(position))}"));
    }
}
