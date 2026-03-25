using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class PaperPrototypeVirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    private const float MaxRadius = 70f;

    private RectTransform _baseRect;
    private RectTransform _knobRect;
    private Canvas _canvas;
    private Sprite _uiSprite;

    public Vector2 Value { get; private set; }

    public static PaperPrototypeVirtualJoystick Create(Transform parent)
    {
        var root = new GameObject("Virtual Joystick");
        root.transform.SetParent(parent, false);

        var joystick = root.AddComponent<PaperPrototypeVirtualJoystick>();
        joystick.BuildUi();
        return joystick;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        UpdateValue(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        UpdateValue(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        Value = Vector2.zero;
        _knobRect.anchoredPosition = Vector2.zero;
    }

    private void BuildUi()
    {
        _canvas = GetComponentInParent<Canvas>();
        _uiSprite = CreateSprite();
        _baseRect = gameObject.AddComponent<RectTransform>();
        _baseRect.anchorMin = new Vector2(0f, 0f);
        _baseRect.anchorMax = new Vector2(0f, 0f);
        _baseRect.pivot = new Vector2(0.5f, 0.5f);
        _baseRect.sizeDelta = new Vector2(180f, 180f);
        _baseRect.anchoredPosition = new Vector2(120f, 120f);

        var baseImage = gameObject.AddComponent<Image>();
        baseImage.sprite = _uiSprite;
        baseImage.color = new Color(1f, 1f, 1f, 0.12f);
        baseImage.raycastTarget = true;

        var knobObject = new GameObject("Knob");
        knobObject.transform.SetParent(transform, false);

        _knobRect = knobObject.AddComponent<RectTransform>();
        _knobRect.anchorMin = new Vector2(0.5f, 0.5f);
        _knobRect.anchorMax = new Vector2(0.5f, 0.5f);
        _knobRect.pivot = new Vector2(0.5f, 0.5f);
        _knobRect.sizeDelta = new Vector2(84f, 84f);
        _knobRect.anchoredPosition = Vector2.zero;

        var knobImage = knobObject.AddComponent<Image>();
        knobImage.sprite = _uiSprite;
        knobImage.color = new Color(1f, 1f, 1f, 0.32f);
        knobImage.raycastTarget = false;
    }

    private void UpdateValue(PointerEventData eventData)
    {
        if (_canvas == null)
        {
            return;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _baseRect,
                eventData.position,
                eventData.pressEventCamera,
                out var localPoint))
        {
            return;
        }

        var clamped = Vector2.ClampMagnitude(localPoint, MaxRadius);
        Value = clamped / MaxRadius;
        _knobRect.anchoredPosition = clamped;
    }

    private static Sprite CreateSprite()
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        return Sprite.Create(
            texture,
            new Rect(0f, 0f, 1f, 1f),
            new Vector2(0.5f, 0.5f),
            1f,
            0u,
            SpriteMeshType.FullRect);
    }
}
