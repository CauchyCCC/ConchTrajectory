using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ConchTrajectory;

internal static class MenuArt
{
    internal static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    internal static Image Block(Transform parent, string name, Color color, float x, float y, float width, float height)
    {
        var image = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal static Text Label(Transform parent, Font font, float x, float y, float width,
        int size, TextAnchor align = TextAnchor.MiddleCenter)
    {
        var text = Rect(parent, "Label", x, y, width, size * 1.85f).gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = Color.white;
        text.lineSpacing = -.33f; // Native FixVerticalAlign uses a trailing newline and this spacing.
        text.supportRichText = false;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = size * 2 / 3;
        text.resizeTextMaxSize = size;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.alignment = align;
        text.raycastTarget = false;
        return text;
    }

    internal static Animator Clone(Animator source, RectTransform parent)
    {
        var copy = Object.Instantiate(source, parent, false);
        copy.updateMode = AnimatorUpdateMode.UnscaledTime;
        var image = copy.GetComponent<Image>();
        if (image) image.raycastTarget = false;
        return copy;
    }

    internal static void Animate(Animator? decoration, bool show)
    {
        if (decoration == null || !decoration.isActiveAndEnabled) return;
        decoration.ResetTrigger(show ? "hide" : "show");
        decoration.SetTrigger(show ? "show" : "hide");
    }
}

// Let the game's own event system perform repeat, keyboard/controller navigation and focus.
internal sealed class MenuRow : Selectable, ISubmitHandler, ICancelHandler, IPointerClickHandler, IScrollHandler
{
    internal SettingsMenu Owner = null!;
    internal int Index;
    internal Text Label = null!;
    internal Text? Value;
    internal Image Highlight = null!;
    private Animator? cursorLeft, cursorRight;
    internal bool Adjustable;

    internal static MenuRow Create(RectTransform parent, SettingsMenu owner, int index, float y, Font font)
    {
        bool entry = index < 0;
        var rect = MenuArt.Rect(parent, entry ? "ConchTrajectory" : "Setting " + index, 0, y,
            entry ? 1000 : 1500, entry ? 75 : 80);
        var bg = rect.gameObject.AddComponent<Image>();
        bg.color = Color.clear;
        var row = rect.gameObject.AddComponent<MenuRow>();
        row.Owner = owner;
        row.Index = index;
        row.Highlight = bg;
        row.targetGraphic = bg;
        row.transition = Transition.None;
        row.Label = MenuArt.Label(rect, font, 0, 0, entry ? 790 : 1080, entry ? 45 : 46);
        if (!entry)
        {
            row.Value = MenuArt.Label(rect, font, 360, 0, 500, 38, TextAnchor.MiddleRight);
        }
        return row;
    }

    internal void Link(Selectable up, Selectable down)
    {
        navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down };
    }

    internal void Cursors(MenuSelectable source)
    {
        if (!source.leftCursor || !source.rightCursor) return;
        cursorLeft = MenuArt.Clone(source.leftCursor, (RectTransform)transform);
        cursorRight = MenuArt.Clone(source.rightCursor, (RectTransform)transform);
        foreach (var c in new[] {cursorLeft, cursorRight})
        {
            var rect = (RectTransform)c.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f,.5f);
        }
    }

    internal void PositionCursors(bool centered)
    {
        if (!cursorLeft || !cursorRight) return;
        float offset = centered ? Mathf.Min(610, Label.preferredWidth * .5f) + 70 : 680;
        ((RectTransform)cursorLeft!.transform).anchoredPosition = new Vector2(-offset, 0);
        ((RectTransform)cursorRight!.transform).anchoredPosition = new Vector2(offset, 0);
    }

    internal void DrawFocus(bool selected)
    {
        if (cursorLeft && cursorRight)
        {
            MenuArt.Animate(cursorLeft, selected);
            MenuArt.Animate(cursorRight, selected);
        }
        else Highlight.color = selected ? new Color(1,1,1,.12f) : Color.clear;
    }

    public override void OnSelect(BaseEventData data)
    {
        base.OnSelect(data);
        DrawFocus(true);
        Owner.Focused(this);
    }

    public override void OnDeselect(BaseEventData data)
    {
        base.OnDeselect(data);
        DrawFocus(false);
    }

    public override void OnMove(AxisEventData data)
    {
        if (Owner.Capturing) { data.Use(); return; }
        if (Index >= 0 && (data.moveDir == MoveDirection.Left || data.moveDir == MoveDirection.Right))
        {
            if (Adjustable) Owner.Adjust(Index, data.moveDir == MoveDirection.Left ? -1 : 1);
            data.Use();
            return;
        }
        base.OnMove(data);
    }

    public void OnSubmit(BaseEventData data) => Owner.Submit(Index);
    public void OnCancel(BaseEventData data) => Owner.Cancel(Index);

    public void OnPointerClick(PointerEventData data)
    {
        if (!IsInteractable() || Owner.Capturing) return;
        if (data.button == PointerEventData.InputButton.Right) { Owner.Cancel(Index); return; }
        if (data.button != PointerEventData.InputButton.Left) return;
        if (Adjustable && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,
            data.position, data.pressEventCamera, out var p))
        {
            if (p.x < -610) { Owner.Adjust(Index, -1); return; }
            if (p.x > 610) { Owner.Adjust(Index, 1); return; }
        }
        Owner.Submit(Index);
    }

    public void OnScroll(PointerEventData data)
    {
        if (IsInteractable() && Adjustable && !Owner.Capturing && data.scrollDelta.y != 0)
        {
            Owner.Adjust(Index, data.scrollDelta.y > 0 ? 1 : -1);
            data.Use();
        }
    }
}

// A small UI-only sample. Uses the real config, no scene colliders or projectile objects.
internal sealed class TrailSample : MaskableGraphic
{
    internal StrokeStyle Settings = null!;
    internal bool Compact;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (Settings == null) return;
        Color32 tint = Settings.Tint;
        byte alpha = tint.a;
        float strength = Settings.Fade;
        // Four equal legs represent the full distance range of the in-game fade.
        const float legDistance = Core.PathFade.Far * .25f;
        // Keep dots and dashes readable at half size on the overview page.
        float scale = Compact ? 116 : 82;
        float width = Settings.Width.Value * scale, radius = Settings.DotRadius.Value * scale;
        float dash = Settings.Dash.Value * scale, gap = Settings.Gap.Value * scale;
        Vector2 start = new Vector2(-380, -32);
        for (int i = 1; i <= 4; i++)
        {
            var end = new Vector2(-380 + i * 190, i % 2 == 1 ? 32 : -32);
            var dir = (end - start).normalized;
            float len = (end - start).magnitude;
            var edge = new Vector2(-dir.y, dir.x) * (.5f * width);
            for (float t = 0; t < len; t += Mathf.Max(1f, dash + gap))
            {
                int n = vh.currentVertCount;
                float last = Mathf.Min(t + dash, len);
                Vector2 a = start + dir * t, b = start + dir * last;
                tint.a = Core.PathFade.Alpha(alpha, (i - 1 + t / len) * legDistance, strength);
                Add(a - edge); Add(a + edge);
                tint.a = Core.PathFade.Alpha(alpha, (i - 1 + last / len) * legDistance, strength);
                Add(b + edge); Add(b - edge);
                vh.AddTriangle(n, n+1, n+2); vh.AddTriangle(n, n+2, n+3);
            }
            if (i < 4 && radius > 0)
            {
                tint.a = Core.PathFade.Alpha((byte)Mathf.Min(255, (int)(alpha * 1.27f)), i * legDistance, strength);
                int n = vh.currentVertCount;
                Add(end);
                for (int j = 0; j <= 32; j++)
                {
                    float angle = -j * Mathf.PI / 16;
                    Add(end + radius * new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)));
                    if (j > 0) vh.AddTriangle(n,n+j,n+j+1);
                }
            }
            start = end;
        }
        void Add(Vector2 position) => vh.AddVert(position, tint, Vector2.zero);
    }
}
