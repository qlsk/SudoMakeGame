using DG.Tweening;
using TMPro;
using UnityEngine;

// 얻은 양을 커서 옆에 띄우고 위로 떠오르며 사라지게 하는 글자(프리팹에 만들어 둔 것을 돌려 씀)
public class GainPopup : MonoBehaviour
{
    // 떠오르는 높이와 걸리는 시간(초)
    private const float RiseDistance = 52f;
    private const float Seconds = 0.35f;

    // 크리티컬은 더 크게, 더 오래 보임(데미지를 키울수록 Strong 쪽 크기와 색에 가까워짐)
    private const float CriticalRiseDistance = 72f;
    private const float CriticalSeconds = 0.8f;
    private const float CriticalScale = 1.25f;
    private const float StrongCriticalScale = 1.8f;
    private const float CriticalStartRatio = 1.35f;
    private const float CriticalPunchSeconds = 0.15f;

    [SerializeField] private TMP_Text _text;
    [SerializeField] private Color _normalColor = new(0.494f, 0.906f, 0.529f, 1f);
    [SerializeField] private Color _criticalColor = new(0.89f, 0.702f, 0.255f, 1f);

    [SerializeField] private Color _strongCriticalColor = new(1f, 0.42f, 0.24f, 1f);

    private Sequence _sequence;

    private void OnDisable()
    {
        // pane이 닫히거나 숨겨지면 움직임도 멈춤
        _sequence?.Kill();
    }

    // 부모 안의 위치에서 글자를 띄운다(오른쪽 끝을 넘으면 안으로 당김)
    public void Show(Vector2 position, string text, bool isCritical, float strength)
    {
        // 아직 떠오르던 글자면 멈추고 새로 시작
        _sequence?.Kill();
        gameObject.SetActive(true);
        _text.SetText(text);
        _text.color = isCritical ? Color.Lerp(_criticalColor, _strongCriticalColor, strength) : _normalColor;
        float scale = isCritical ? Mathf.Lerp(CriticalScale, StrongCriticalScale, strength) : 1f;
        float right = ((RectTransform)transform.parent).rect.xMax - _text.preferredWidth * scale;
        position.x = Mathf.Min(position.x, right);
        transform.localPosition = position;
        transform.localScale = Vector3.one * (isCritical ? scale * CriticalStartRatio : 1f);

        // 떠오르면서 뒤쪽 절반 동안 흐려짐
        float seconds = isCritical ? CriticalSeconds : Seconds;
        float rise = isCritical ? CriticalRiseDistance : RiseDistance;
        _sequence = DOTween.Sequence()
            .Append(transform.DOLocalMoveY(position.y + rise, seconds).SetEase(Ease.OutCubic))
            .Insert(seconds * 0.5f, _text.DOFade(0f, seconds * 0.5f))
            .OnComplete(Hide);
        if (isCritical)
        {
            _sequence.Insert(0f, transform.DOScale(scale, CriticalPunchSeconds).SetEase(Ease.OutBack));
        }
    }

    // 떠오르던 글자를 바로 없앤다
    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
