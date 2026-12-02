using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// A two-page journal spread with bookmarks, writing tools and the sticker satchel. The giant
/// slab shows it on a world-space canvas, and the Tab journal on a screen overlay. Both edit
/// the same <see cref="JournalBook"/>.
/// </summary>
public sealed class JournalSpreadView : MonoBehaviour
{
    internal static readonly Color Paper = new(0.96f, 0.92f, 0.82f);
    internal static readonly Color Stone = new(0.20f, 0.19f, 0.18f);
    internal static readonly Color Brass = new(0.52f, 0.36f, 0.20f);
    internal static readonly string[] CheckLabels =
        { "Can be picked up", "Left-click interaction", "Hold interaction", "Special throw", "Acts differently when held" };
    private const float BrushUnits = 4.4f, EraserUnits = 19f, StickerSize = 88f;
    private const float TabWidth = 46f, TabHeight = 46f, NotesTabWidth = 92f, TabPeek = 34f;
    private static readonly Color TabStone = new(0.27f, 0.25f, 0.23f);
    // Stone slips: width, how high they sit at rest, on the current spread and under the pointer
    // (spread units), and how they stack front to back inside the slab (metres).
    private const float SlipWidth = 96f, NotesSlipWidth = 132f, SlipRest = -10f, SlipActive = 6f, SlipHover = 40f;
    private const float SlipStack = 0.3f, SlipLayer = 0.012f, SlipFront = 0.2f;

    private sealed class PageView
    {
        internal RectTransform root, stickerLayer, placement, creatureGroup;
        internal Image background;
        internal RawImage inkImage, portrait;
        internal JournalInk ink;
        internal InputField noteField, nameField;
        internal Text notePlaceholder;
        internal readonly List<Button> checks = new();
        internal readonly List<RawImage> marks = new();
        internal int index = -1;
        internal SlabJournalData.Page page;
        internal readonly List<GameObject> placed = new();
        /// <summary>True on the right of a creature spread: the creature's free notes.</summary>
        internal bool notesSide;
        /// <summary>The left of a creature spread: sticker, name and checks.</summary>
        internal bool IsDetails => page != null && page.IsCreature && !notesSide;
        internal int Side => notesSide ? 1 : 0;
    }

    private sealed class Bookmark
    {
        internal RectTransform rect;
        internal Image strip;
        internal int page;
        internal bool hovered;
        internal float restY;
        internal Transform body;
        internal float bodyDepth, depthNow;
        // How far the tab has risen above its resting place (spread units).
        internal float lift;
        internal int order;
    }

    private SlabJournalData Data => JournalBook.Data;
    private Canvas canvas;
    private GraphicRaycaster raycaster;
    private Camera view;
    private Color inkColor;
    private RectTransform spread, bookmarkRow, satchelPanel, satchelContent;
    private readonly PageView[] pages = { new(), new() };
    private readonly List<Bookmark> bookmarks = new();
    private readonly List<(RectTransform rect, SlabJournalButton.Action action)> controls = new();
    private Button previous, next, type, draw, erase;
    private Text spreadLabel, message, bookmarkTip;
    private RawImage heldPreview;
    private Canvas satchel;
    private SlabStickerCatalog catalog;
    private readonly List<Texture2D> icons = new();
    private Texture2D checkIcon, crossIcon, boxIcon;
    private bool editing, dirty, hasLastUv, suppressRightInk;
    private SlabJournalButton.Action tool;
    private float saveAt, messageUntil;
    private SlabStickerCatalog.Entry held;
    private SlabJournalData.Sticker moved;
    private PageView movedFrom, lastInkPage;
    private Vector2 lastUv, lastMouse;
    private int shownSpread = -1, bookmarkCount = -1;

    internal bool Editing => editing;

    /// <summary>
    /// Set before Setup to give each bookmark a physical body (the slab's stone slips). The view then
    /// keeps only an invisible hover and click area for each tab and moves the body with it. The
    /// function receives the tab area, the family sticker (or null) and the label (or null), and
    /// returns a transform whose origin is the top centre of the body.
    /// </summary>
    internal System.Func<RectTransform, Texture2D, string, Transform> BookmarkBody;
    /// <summary>Set before Setup to move the bookmark row (spread units from the centre); NaN keeps it on the page tops.</summary>
    internal float BookmarkRowY = float.NaN;
    /// <summary>Set before Setup to let the bookmark row run wider than the spread (spread units).</summary>
    internal float BookmarkRowWidth = float.NaN;
    /// <summary>Set before Setup when the host gives the controls real stone bodies.</summary>
    internal bool PhysicalControls;
    // The warm light of the reflection space's light switches.
    private static readonly Color LitSymbol = new(0.95f, 0.75f, 0.40f);
    internal IReadOnlyList<(RectTransform rect, SlabJournalButton.Action action)> Controls => controls;
    internal static float TotalHeight => JournalLayout.PageSize.y + TabPeek + 110f;
    private Camera EventCamera => canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : view;
    private bool CanEdit => editing && held == null && !Data.ReadOnly;

    /// <summary>Builds the spread centred on <paramref name="parent"/>, in page units.</summary>
    internal void Setup(RectTransform parent, Canvas host, GraphicRaycaster hostRaycaster, Color pageColor,
        Color ink, Color outline, int satchelOrder)
    {
        canvas = host;
        raycaster = hostRaycaster;
        inkColor = ink;
        view = Camera.main;
        catalog = Resources.Load<SlabStickerCatalog>("SlabStickerCatalog");
        checkIcon = Icon(SlabControlIcons.Check);
        crossIcon = Icon(SlabControlIcons.Cross);
        boxIcon = Icon(SlabControlIcons.Box);

        spread = MakeRect("Journal Spread", parent, new Vector2(JournalLayout.SpreadWidth, TotalHeight), Vector2.zero);
        float pageY = (TotalHeight * 0.5f) - TabPeek - JournalLayout.PageSize.y * 0.5f;
        // Bookmarks sit behind the pages so only their tops show above the edge.
        bookmarkRow = MakeRect("Bookmarks", spread, new Vector2(JournalLayout.SpreadWidth, TabHeight),
            new Vector2(0, pageY + JournalLayout.PageSize.y * 0.5f));
        bookmarkRow.pivot = new Vector2(0.5f, 0f);
        bool rowMoved = !float.IsNaN(BookmarkRowY);
        if (rowMoved) bookmarkRow.anchoredPosition = new Vector2(0f, BookmarkRowY);
        float pageX = (JournalLayout.PageSize.x + JournalLayout.Gutter) * 0.5f;
        BuildPage(pages[0], new Vector2(-pageX, pageY), pageColor, outline);
        BuildPage(pages[1], new Vector2(pageX, pageY), pageColor, outline);

        float controlsY = pageY - JournalLayout.PageSize.y * 0.5f - 38f;
        previous = Control("Previous", -150, controlsY, SlabJournalButton.Action.Previous);
        next = Control("Next", 150, controlsY, SlabJournalButton.Action.Next);
        type = Control("Type", -600, controlsY, SlabJournalButton.Action.Type);
        draw = Control("Draw", 530, controlsY, SlabJournalButton.Action.Draw);
        erase = Control("Erase", 600, controlsY, SlabJournalButton.Action.Erase);
        spreadLabel = Label("Spread", spread, new Vector2(230, 40), new Vector2(0, controlsY), "", 24);
        message = Label("Journal Status", spread, new Vector2(560, 34), new Vector2(0, controlsY - 40), "", 22);
        message.enabled = false;
        bookmarkTip = Label("Bookmark Name", spread, new Vector2(420, 32),
            rowMoved ? new Vector2(0, BookmarkRowY + TabPeek + 30f)
                     : new Vector2(0, pageY + JournalLayout.PageSize.y * 0.5f + TabPeek + 22f), "", 22);
        bookmarkTip.enabled = false;

        BuildSatchel(satchelOrder);
        JournalBook.PageUnlocked += OnPageUnlocked;
        JournalBook.Edited += OnEdited;
        Display();
    }

    internal void BeginEditing(SlabJournalButton.Action initialTool, Camera camera)
    {
        view = camera;
        if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) canvas.worldCamera = camera;
        editing = true;
        if (raycaster != null) raycaster.enabled = true;
        satchel.gameObject.SetActive(true);
        Display();
        ApplyTool(initialTool);
        if (Data.ReadOnly) Hint("Journal save could not be opened");
    }

    internal void EndEditing()
    {
        if (!editing) return;
        CancelSticker();
        editing = false;
        foreach (var page in pages) DeactivateFields(page);
        RefreshInput();
        RefreshBookmarks();
        satchel.gameObject.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        Save();
        JournalBook.NotifyEdited(this);
    }

    internal bool CancelSticker()
    {
        if (held == null) return false;
        held = null;
        moved = null;
        movedFrom = null;
        heldPreview.enabled = false;
        RefreshStickers();
        RefreshInput();
        return true;
    }

    internal void Turn(int step) => ShowSpread(Data.SpreadOf(Data.viewedPage) + step);

    internal void ShowSpread(int target)
    {
        if (target < 0 || target == shownSpread) return;
        if (!Save()) { Hint("Could not save this page"); return; }
        if (target >= Data.SpreadCount)
        {
            if (Data.ReadOnly) return;
            Data.AddNotePair();
            target = Data.SpreadCount - 1;
        }
        CancelSticker();
        foreach (var page in pages) DeactivateFields(page);
        Data.SpreadPages(target, out int left, out _);
        Data.viewedPage = left;
        dirty = true;
        Display();
        Save();
    }

    /// <summary>Opens the spread holding this family's page, if it has one.</summary>
    internal bool ShowFamily(string familyId)
    {
        int page = familyId == null ? -1 : Data.FindFamily(familyId);
        if (page < 0) return false;
        ShowSpread(Data.SpreadOf(page));
        return true;
    }

    internal bool Save()
    {
        bool saved = true;
        foreach (var page in pages)
            if (page.ink != null && !page.ink.Save()) saved = false;
        if (!saved) return false;
        if (!dirty) return true;
        if (!Data.Save()) return false;
        dirty = false;
        return true;
    }

    internal void RefreshSatchel(IReadOnlyList<string> unlocked)
    {
        for (int i = satchelContent.childCount - 1; i >= 0; i--) Destroy(satchelContent.GetChild(i).gameObject);
        if (catalog == null || unlocked == null) return;
        foreach (string family in unlocked)
        foreach (var item in catalog.Stickers)
            if (item != null && item.familyId == family && item.image != null) AddThumbnail(item);
    }

    internal bool DiscardHeldSticker()
    {
        if (held == null) return false;
        DropInSatchel();
        return true;
    }

    private void Update()
    {
        if (spread == null) return;
        foreach (var page in pages) page.ink?.Apply();
        if ((dirty || pages[0].ink.Unsaved || pages[1].ink.Unsaved) && Time.unscaledTime >= saveAt && !Save())
            saveAt = Time.unscaledTime + 4f;
        if (message.enabled && Time.unscaledTime >= messageUntil) message.enabled = false;
        AnimateBookmarks();
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        if (held != null) heldPreview.rectTransform.position = mouse.position.ReadValue();
        if (editing) UpdateInk(mouse);
    }

    private void UpdateInk(Mouse mouse)
    {
        if (!mouse.rightButton.isPressed) suppressRightInk = false;
        if (mouse.rightButton.wasPressedThisFrame && DiscardHeldSticker())
        {
            suppressRightInk = true;
            hasLastUv = false;
            return;
        }
        bool pen = tool == SlabJournalButton.Action.Draw || tool == SlabJournalButton.Action.Erase;
        Vector2 cursor = mouse.position.ReadValue();
        bool left = mouse.leftButton.isPressed;
        bool erasing = (!suppressRightInk && mouse.rightButton.isPressed) || (left && tool == SlabJournalButton.Action.Erase);
        PageView page = pen && CanEdit && (left || erasing) ? InkPageAt(cursor) : null;
        if (page == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(page.root, cursor, EventCamera, out Vector2 local))
        {
            hasLastUv = false;
            lastMouse = cursor;
            return;
        }
        Vector2 uv = new(local.x / JournalLayout.PageSize.x + 0.5f, local.y / JournalLayout.PageSize.y + 0.5f);
        if (lastInkPage != page) hasLastUv = false;
        float speed = (cursor - lastMouse).magnitude / Mathf.Max(Time.unscaledDeltaTime, 0.001f);
        float units = erasing ? EraserUnits : BrushUnits * Mathf.Lerp(1.25f, 0.55f, Mathf.Clamp01(speed / 2500f));
        page.ink.Stroke(hasLastUv ? lastUv : uv, uv, units * JournalLayout.InkPixelsPerUnit, erasing);
        saveAt = Time.unscaledTime + 0.8f;
        lastUv = uv;
        lastInkPage = page;
        hasLastUv = true;
        lastMouse = cursor;
    }

    private PageView InkPageAt(Vector2 cursor)
    {
        Camera camera = EventCamera;
        if (satchel.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(satchelPanel, cursor)) return null;
        foreach (var page in pages)
        {
            if (page.page == null || !RectTransformUtility.RectangleContainsScreenPoint(page.root, cursor, camera)) continue;
            foreach (GameObject sticker in page.placed)
                if (sticker.activeSelf && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)sticker.transform, cursor, camera))
                    return null;
            if (page.IsDetails)
                foreach (Button check in page.checks)
                    if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)check.transform, cursor, camera))
                        return null;
            return page;
        }
        return null;
    }

    private void Display()
    {
        // Rebinding reloads ink from disk, so keep what is on the pages first.
        Save();
        var data = Data;
        int target = data.SpreadOf(data.viewedPage);
        data.SpreadPages(target, out int left, out int right);
        Bind(pages[0], left, false);
        // A creature spread shows the same page twice: details on the left, notes on the right.
        Bind(pages[1], right, right >= 0 && right == left);
        shownSpread = target;
        data.SectionPosition(target, out int index, out int count);
        spreadLabel.text = (data.IsCreatureSpread(target) ? "Creatures  " : "Notes  ") + (index + 1) + " / " + count;
        previous.interactable = target > 0;
        next.interactable = !data.ReadOnly || target + 1 < data.SpreadCount;
        RefreshBookmarks();
        RefreshStickers();
        RefreshInput();
    }

    private void Bind(PageView view, int index, bool notesSide)
    {
        var data = Data;
        view.index = index;
        view.page = index >= 0 ? data.pages[index] : null;
        view.notesSide = notesSide && view.page != null && view.page.IsCreature;
        bool details = view.IsDetails;
        view.noteField.gameObject.SetActive(view.page != null && !details);
        view.creatureGroup.gameObject.SetActive(details);
        view.inkImage.enabled = view.page != null;
        view.ink.Load(view.page == null ? null :
            view.notesSide ? data.NotesInkPath(view.page.id) : data.InkPath(view.page.id));
        if (view.page == null) return;
        if (!details)
        {
            view.notePlaceholder.text = view.notesSide ? "What it does..." : "";
            view.noteField.SetTextWithoutNotify(view.page.text);
            view.noteField.caretPosition = 0;
            return;
        }
        view.nameField.SetTextWithoutNotify(view.page.name);
        Texture2D art = FamilyArt(view.page.familyId);
        view.portrait.texture = art;
        view.portrait.enabled = art != null;
        if (art != null) view.portrait.rectTransform.sizeDelta = FitArt(art, JournalLayout.Portrait.width);
        for (int i = 0; i < view.marks.Count; i++) ShowCheck(view, i);
    }

    private void ShowCheck(PageView view, int i)
    {
        int value = view.page.checks[i];
        view.marks[i].texture = value == 1 ? checkIcon : crossIcon;
        view.marks[i].enabled = value != 0;
        view.marks[i].color = value == 1 ? Paper : new Color(Paper.r, Paper.g, Paper.b, 0.55f);
    }

    private void ToggleCheck(PageView view, int i)
    {
        if (!CanEdit || !view.IsDetails) return;
        view.page.checks[i] = (view.page.checks[i] + 1) % 3;
        ShowCheck(view, i);
        MarkDirty();
    }

    private Texture2D FamilyArt(string familyId)
    {
        if (catalog == null || string.IsNullOrEmpty(familyId)) return null;
        foreach (var item in catalog.Stickers)
            if (item != null && item.familyId == familyId && item.image != null) return item.image;
        return null;
    }

    private void ChangeText(PageView view, InputField field, string value, Vector2 size, int fontSize, bool name)
    {
        string current = view.page == null ? "" : name ? view.page.name : view.page.text;
        if (!editing || tool != SlabJournalButton.Action.Type || held != null || Data.ReadOnly || view.page == null)
        {
            field.SetTextWithoutNotify(current);
            return;
        }
        if (!JournalText.Fits(value, size, fontSize))
        {
            int caret = Mathf.Min(field.caretPosition, current.Length);
            field.SetTextWithoutNotify(current);
            field.caretPosition = caret;
            Hint(name ? "Name too long" : "Page full");
            return;
        }
        if (name) view.page.name = value;
        else view.page.text = value;
        MarkDirty();
    }

    private void MarkDirty()
    {
        dirty = true;
        saveAt = Time.unscaledTime + 0.8f;
    }

    internal void SetTool(SlabJournalButton.Action selected) =>
        ApplyTool(tool == selected ? SlabJournalButton.Action.None : selected);

    private void ApplyTool(SlabJournalButton.Action selected)
    {
        CancelSticker();
        if (selected != SlabJournalButton.Action.Type) foreach (var page in pages) DeactivateFields(page);
        tool = selected;
        ShowTool(type, SlabJournalButton.Action.Type);
        ShowTool(draw, SlabJournalButton.Action.Draw);
        ShowTool(erase, SlabJournalButton.Action.Erase);
        RefreshStickers();
        RefreshInput();
    }

    private void ShowTool(Button button, SlabJournalButton.Action action)
    {
        bool selected = tool == action;
        // Stone buttons stay stone; the chosen tool's symbol lights up instead.
        if (PhysicalControls) button.GetComponentInChildren<RawImage>().color = selected ? LitSymbol : Paper;
        else button.targetGraphic.color = selected ? Brass : Stone;
    }

    private void RefreshInput()
    {
        bool typing = editing && tool == SlabJournalButton.Action.Type && held == null && !Data.ReadOnly;
        foreach (var page in pages)
        {
            SetTyping(page.noteField, typing);
            SetTyping(page.nameField, typing);
            foreach (Button check in page.checks) check.interactable = CanEdit;
            page.placement.gameObject.SetActive(editing && held != null && page.page != null);
        }
        if (raycaster != null) raycaster.enabled = editing;
    }

    private static void SetTyping(InputField field, bool typing)
    {
        field.interactable = typing;
        field.targetGraphic.raycastTarget = typing;
        field.textComponent.raycastTarget = false;
    }

    private static void DeactivateFields(PageView page)
    {
        page.noteField.DeactivateInputField();
        page.nameField.DeactivateInputField();
    }

    private void Hint(string text)
    {
        message.text = text;
        message.enabled = true;
        messageUntil = Time.unscaledTime + 2.2f;
    }

    private void OnPageUnlocked(SlabJournalData.Page page)
    {
        if (spread == null) return;
        CancelSticker();
        Display();
    }

    private void OnEdited(object source)
    {
        if (source != (object)this && spread != null && !editing) Display();
    }

    // ---------- Building ----------

    private void BuildPage(PageView view, Vector2 at, Color pageColor, Color outline)
    {
        view.root = MakeRect("Page", spread, JournalLayout.PageSize, at);
        view.background = view.root.gameObject.AddComponent<Image>();
        view.background.color = pageColor;
        view.background.canvasRenderer.cullTransparentMesh = false;
        if (outline.a > 0f)
        {
            var edge = view.root.gameObject.AddComponent<Outline>();
            edge.effectColor = outline;
            edge.effectDistance = new Vector2(2, -2);
        }
        view.ink = new JournalInk();
        view.inkImage = MakeRect("Ink", view.root, JournalLayout.PageSize, Vector2.zero).gameObject.AddComponent<RawImage>();
        view.inkImage.texture = view.ink.Texture;
        view.inkImage.color = inkColor;
        view.inkImage.raycastTarget = false;

        // Note pages and a creature's notes page share this field; only the notes page shows the prompt.
        view.noteField = Field(view.root, "Note Text", JournalLayout.NoteText, JournalLayout.NoteFont, true, "What it does...");
        view.notePlaceholder = (Text)view.noteField.placeholder;
        view.noteField.onValueChanged.AddListener(value =>
            ChangeText(view, view.noteField, value, JournalLayout.NoteText.size, JournalLayout.NoteFont, false));

        view.creatureGroup = MakeRect("Creature Page", view.root, JournalLayout.PageSize, Vector2.zero);
        view.portrait = TopLeft("Portrait", view.creatureGroup, JournalLayout.Portrait).gameObject.AddComponent<RawImage>();
        view.portrait.raycastTarget = false;
        Line(view.creatureGroup, new Rect(JournalLayout.NameField.x, JournalLayout.NameField.yMax, JournalLayout.NameField.width, 2), 0.45f);
        view.nameField = Field(view.creatureGroup, "Name", JournalLayout.NameField, JournalLayout.NameFont, false, "Name");
        view.nameField.characterLimit = SlabJournalData.NameLimit;
        view.nameField.onValueChanged.AddListener(value =>
            ChangeText(view, view.nameField, value, new Vector2(10000, JournalLayout.NameField.height), JournalLayout.NameFont, true));
        view.nameField.onEndEdit.AddListener(_ => RefreshBookmarks());
        for (int i = 0; i < CheckLabels.Length; i++)
        {
            int check = i;
            int column = i / JournalLayout.ChecksPerColumn;
            float y = JournalLayout.ChecksTop + i % JournalLayout.ChecksPerColumn * JournalLayout.CheckRow;
            float rowWidth = JournalLayout.CheckColumn - 8f;
            float rowHeight = JournalLayout.CheckRow - 8f;
            var row = TopLeft(CheckLabels[i], view.creatureGroup, new Rect(16 + column * JournalLayout.CheckColumn, y, rowWidth, rowHeight));
            var hit = row.gameObject.AddComponent<Image>();
            Invisible(hit);
            var button = row.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = hit;
            button.onClick.AddListener(() => ToggleCheck(view, check));
            float boxSize = JournalLayout.CheckBox, boxTop = (rowHeight - boxSize) * 0.5f;
            var box = TopLeft("Box", row, new Rect(4, boxTop, boxSize, boxSize)).gameObject.AddComponent<RawImage>();
            box.texture = boxIcon;
            box.color = new Color(Paper.r, Paper.g, Paper.b, 0.7f);
            box.raycastTarget = false;
            var mark = TopLeft("Mark", row, new Rect(0, boxTop - 4, boxSize + 8, boxSize + 8)).gameObject.AddComponent<RawImage>();
            mark.raycastTarget = false;
            mark.enabled = false;
            var label = Label("Label", row, Vector2.zero, Vector2.zero, CheckLabels[i], JournalLayout.CheckFont);
            Place(label.rectTransform, new Rect(boxSize + 22f, 0, rowWidth - boxSize - 22f, rowHeight));
            label.alignment = TextAnchor.MiddleLeft;
            view.checks.Add(button);
            view.marks.Add(mark);
        }
        Line(view.creatureGroup, new Rect(16, JournalLayout.ChecksTop - 14, 608, 2), 0.25f);

        view.stickerLayer = MakeRect("Stickers", view.root, JournalLayout.PageSize, Vector2.zero);
        view.placement = MakeRect("Sticker Placement", view.root, JournalLayout.PageSize, Vector2.zero);
        Invisible(view.placement.gameObject.AddComponent<Image>());
        OnClick(view.placement.gameObject, () => PlaceSticker(view));
        view.placement.gameObject.SetActive(false);
    }

    private InputField Field(RectTransform parent, string name, Rect area, int fontSize, bool multiline, string placeholder)
    {
        var rect = TopLeft(name, parent, area);
        var backdrop = rect.gameObject.AddComponent<Image>();
        Invisible(backdrop);
        var text = Label("Text", rect, area.size, Vector2.zero, "", fontSize);
        text.alignment = multiline ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
        text.horizontalOverflow = multiline ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        var field = rect.gameObject.AddComponent<InputField>();
        field.textComponent = text;
        field.targetGraphic = backdrop;
        field.transition = Selectable.Transition.None;
        field.lineType = multiline ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine;
        field.customCaretColor = true;
        field.caretColor = Paper;
        field.selectionColor = new Color(0.78f, 0.60f, 0.30f, 0.55f);
        // Tab opens and closes the journal, so it never types.
        field.onValidateInput = (_, _, added) => added == '\t' ? '\0' : added;
        if (placeholder.Length > 0)
        {
            var hint = Label("Placeholder", rect, area.size, Vector2.zero, placeholder, fontSize);
            hint.alignment = text.alignment;
            hint.color = new Color(Paper.r, Paper.g, Paper.b, 0.3f);
            hint.fontStyle = FontStyle.Italic;
            field.placeholder = hint;
        }
        return field;
    }

    private void Line(RectTransform parent, Rect area, float alpha)
    {
        var line = TopLeft("Rule", parent, area).gameObject.AddComponent<Image>();
        line.color = new Color(Paper.r, Paper.g, Paper.b, alpha);
        line.raycastTarget = false;
    }

    private Button Control(string name, float x, float y, SlabJournalButton.Action action)
    {
        var rect = MakeRect(name, spread, new Vector2(62, 46), new Vector2(x, y));
        var image = rect.gameObject.AddComponent<Image>();
        // Physical controls are real stone blocks; the image only catches the pointer.
        if (PhysicalControls) Invisible(image); else image.color = Stone;
        var glyphRect = MakeRect("Engraved Symbol", rect, new Vector2(34, 34), Vector2.zero);
        glyphRect.localPosition += Vector3.back * 2;
        var glyph = glyphRect.gameObject.AddComponent<RawImage>();
        glyph.raycastTarget = false;
        glyph.color = Paper;
        glyph.texture = Icon(SlabControlIcons.For(action));
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() =>
        {
            if (action == SlabJournalButton.Action.Previous) Turn(-1);
            else if (action == SlabJournalButton.Action.Next) Turn(1);
            else SetTool(action);
        });
        controls.Add((rect, action));
        return button;
    }

    private Texture2D Icon((Vector2, Vector2, float)[] strokes)
    {
        Texture2D texture = SlabControlIcons.Draw(strokes);
        icons.Add(texture);
        return texture;
    }

    // ---------- Bookmarks ----------

    private void RefreshBookmarks()
    {
        var data = Data;
        int creatures = data.CreatureCount;
        if (bookmarkCount != creatures)
        {
            foreach (var mark in bookmarks)
            {
                Destroy(mark.rect.gameObject);
                if (mark.body != null) Destroy(mark.body.gameObject);
            }
            bookmarks.Clear();
            bookmarkCount = creatures;
            float rowWidth = float.IsNaN(BookmarkRowWidth) ? JournalLayout.SpreadWidth : BookmarkRowWidth;
            float notesWidth = BookmarkBody != null ? NotesSlipWidth : NotesTabWidth;
            float available = rowWidth - notesWidth - 52f;
            // Every tab keeps its size; when there are many they overlap like a fanned stack of cards.
            float width = BookmarkBody != null ? SlipWidth : TabWidth;
            float step = creatures <= 1 ? width + 8f : Mathf.Min(width + 8f, (available - width) / (creatures - 1));
            float start = -rowWidth * 0.5f + 16f;
            for (int i = 0; i < creatures; i++)
                bookmarks.Add(MakeBookmark(i, start + i * step, width, FamilyArt(data.pages[i].familyId), null, i, creatures));
            bookmarks.Add(MakeBookmark(creatures, rowWidth * 0.5f - notesWidth - 16f, notesWidth,
                null, "Notes", creatures, creatures));
        }
        int shown = data.SpreadOf(data.viewedPage);
        foreach (var mark in bookmarks)
        {
            int page = Mathf.Min(mark.page, data.pages.Count - 1);
            bool here = data.SpreadOf(page) == shown || (mark.page == creatures && !data.IsCreatureSpread(shown));
            mark.strip.enabled = here && mark.body == null;
            mark.restY = mark.body != null ? (here ? SlipActive : SlipRest) : here ? 8f : 0f;
        }
    }

    private Bookmark MakeBookmark(int page, float x, float width, Texture2D art, string text, int order, int count)
    {
        var rect = MakeRect(text ?? "Creature Tab", bookmarkRow, new Vector2(width, TabHeight), Vector2.zero);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(x, -TabHeight + TabPeek);
        var image = rect.gameObject.AddComponent<Image>();
        bool physical = BookmarkBody != null;
        // A physical slip only needs an invisible area to catch the pointer.
        if (physical) Invisible(image); else image.color = TabStone;
        if (!physical)
        {
            var edge = rect.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0f, 0f, 0f, 0.45f);
            edge.effectDistance = new Vector2(2, -1);
        }
        var strip = MakeRect("Marker", rect, new Vector2(width, 4), Vector2.zero).gameObject.AddComponent<Image>();
        strip.rectTransform.anchorMin = new Vector2(0f, 1f);
        strip.rectTransform.anchorMax = new Vector2(1f, 1f);
        strip.rectTransform.sizeDelta = new Vector2(0, 4);
        strip.rectTransform.anchoredPosition = new Vector2(0, -2);
        strip.color = Brass;
        strip.raycastTarget = false;
        if (art != null && !physical)
        {
            var icon = Art(rect, art, 30);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            icon.rectTransform.anchoredPosition = new Vector2(0, -19);
        }
        if (text != null)
        {
            var label = Label("Label", rect, new Vector2(width, 34), Vector2.zero, text, physical ? 26 : 21);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(0, -19);
        }
        var mark = new Bookmark { rect = rect, strip = strip, page = page, order = order };
        if (physical)
        {
            mark.body = BookmarkBody(rect, art, text);
            // Later slips lie in front of earlier ones; the Notes slip stands at the front.
            float stepDepth = Mathf.Min(SlipLayer, SlipStack / Mathf.Max(1, count));
            mark.bodyDepth = order >= count ? SlipFront - SlipLayer : -SlipStack * 0.5f + order * stepDepth;
            mark.depthNow = mark.bodyDepth;
        }
        OnClick(rect.gameObject, () =>
        {
            if (!editing) return;
            if (mark.page >= Data.CreatureCount) ShowSpread(Data.SpreadOf(Data.CreatureCount));
            else ShowSpread(Data.SpreadOf(mark.page));
        });
        var hover = rect.gameObject.AddComponent<JournalHover>();
        hover.Changed = inside =>
        {
            mark.hovered = inside;
            // The hovered slip comes to the front; on leaving it returns to its place in the stack.
            if (inside) rect.SetAsLastSibling();
            else rect.SetSiblingIndex(Mathf.Min(mark.order, rect.parent.childCount - 1));
            ShowTip(mark, inside);
        };
        return mark;
    }

    private void ShowTip(Bookmark mark, bool inside)
    {
        string name = mark.page < Data.CreatureCount ? Data.pages[mark.page].name : null;
        bookmarkTip.enabled = inside && !string.IsNullOrWhiteSpace(name);
        if (!bookmarkTip.enabled) return;
        bookmarkTip.text = name;
        Vector3 local = spread.InverseTransformPoint(mark.rect.TransformPoint(new Vector3(mark.rect.rect.center.x, 0, 0)));
        var at = bookmarkTip.rectTransform.anchoredPosition;
        bookmarkTip.rectTransform.anchoredPosition = new Vector2(
            Mathf.Clamp(local.x, -JournalLayout.SpreadWidth * 0.5f + 200f, JournalLayout.SpreadWidth * 0.5f - 200f), at.y);
    }

    private void AnimateBookmarks()
    {
        float rate = Time.unscaledDeltaTime * 14f;
        float baseY = -TabHeight + TabPeek;
        for (int i = 0; i < bookmarks.Count; i++)
        {
            var mark = bookmarks[i];
            bool lifted = mark.hovered && editing;
            float target = mark.body != null ? (lifted ? SlipHover : mark.restY) : mark.restY + (lifted ? 14f : 0f);
            mark.lift = Mathf.Lerp(mark.lift, target, Mathf.Clamp01(rate));
            // The pointer area never moves down while hovered, or the pointer would fall out of a
            // rising tab and it would flicker. It sits at the resting place and reaches up to cover
            // the raised head, so the tab stays under the pointer the whole way up.
            float bottom = baseY + Mathf.Min(mark.restY, SlipRest);
            float headTop = baseY + TabHeight + Mathf.Max(mark.lift, target);
            mark.rect.anchoredPosition = new Vector2(mark.rect.anchoredPosition.x, bottom);
            mark.rect.sizeDelta = new Vector2(mark.rect.sizeDelta.x, headTop - bottom);
            if (mark.body == null) continue;
            // The stone slip rises and settles on its own; its top follows the lift.
            Rect area = mark.rect.rect;
            Vector3 top = mark.rect.TransformPoint(new Vector3(area.center.x, area.yMin + (baseY + TabHeight + mark.lift - bottom), 0f));
            Vector3 local = mark.body.parent.InverseTransformPoint(top);
            // A lifted slip also slides to the front of the stack, so nothing covers it.
            mark.depthNow = Mathf.Lerp(mark.depthNow, lifted ? SlipFront : mark.bodyDepth, Mathf.Clamp01(rate));
            local.z = mark.depthNow;
            mark.body.localPosition = local;
            // The pointer area lies in the plane of the slip itself. Left on the spread's face, in front
            // of the slab, it was seen at a different angle from the slip tucked inside the slab: the
            // area showed up above and to the side of the visible stone (worst near the row's ends), so
            // clicks on a slip missed it or caught its neighbour.
            Vector3 rectLocal = mark.rect.localPosition;
            rectLocal.z = mark.rect.parent.InverseTransformPoint(mark.body.position).z;
            mark.rect.localPosition = rectLocal;
        }
    }

    // ---------- Stickers ----------

    private void BuildSatchel(int sortingOrder)
    {
        var overlay = new GameObject("Sticker Satchel", typeof(RectTransform));
        overlay.transform.SetParent(transform, false);
        satchel = overlay.AddComponent<Canvas>();
        satchel.renderMode = RenderMode.ScreenSpaceOverlay;
        satchel.sortingOrder = sortingOrder;
        var scaler = overlay.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        overlay.AddComponent<GraphicRaycaster>();
        satchelPanel = MakeRect("Satchel", overlay.transform, new Vector2(146, 0), new Vector2(-12, 0));
        satchelPanel.anchorMin = new Vector2(1, 0.16f);
        satchelPanel.anchorMax = new Vector2(1, 0.84f);
        satchelPanel.pivot = new Vector2(1, 0.5f);
        satchelPanel.anchoredPosition = new Vector2(-12, 0);
        satchelPanel.gameObject.AddComponent<Image>().color = Color.black;
        OnClick(satchelPanel.gameObject, DropInSatchel);

        var scrollRect = MakeRect("Scroll", satchelPanel, Vector2.zero, Vector2.zero);
        Stretch(scrollRect, new Vector2(7, 7), new Vector2(-7, -7));
        var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 36;
        var viewport = MakeRect("Viewport", scrollRect, Vector2.zero, Vector2.zero);
        Stretch(viewport, Vector2.zero, Vector2.zero);
        viewport.gameObject.AddComponent<Image>().color = Color.white;
        viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        OnClick(viewport.gameObject, DropInSatchel);
        satchelContent = MakeRect("Sticker Collection", viewport, Vector2.zero, Vector2.zero);
        satchelContent.anchorMin = new Vector2(0, 1);
        satchelContent.anchorMax = Vector2.one;
        satchelContent.pivot = new Vector2(0.5f, 1);
        var layout = satchelContent.gameObject.AddComponent<GridLayoutGroup>();
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 2;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.cellSize = new Vector2(62, 62);
        layout.spacing = new Vector2(6, 6);
        var fitter = satchelContent.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = satchelContent;
        scroll.viewport = viewport;
        heldPreview = MakeRect("Held Sticker", overlay.transform, new Vector2(86, 86), Vector2.zero).gameObject.AddComponent<RawImage>();
        heldPreview.raycastTarget = false;
        heldPreview.enabled = false;
        overlay.SetActive(false);

        if (EventSystem.current == null && FindFirstObjectByType<EventSystem>() == null)
        {
            var events = new GameObject("Journal Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
        }
    }

    private void AddThumbnail(SlabStickerCatalog.Entry item)
    {
        var cell = MakeRect(item.displayName, satchelContent, new Vector2(62, 62), Vector2.zero);
        var art = Art(cell, item.image, 59);
        art.raycastTarget = true;
        var button = cell.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() =>
        {
            if (held != null) DropInSatchel();
            else PickUp(item, null, null);
        });
    }

    private void RefreshStickers()
    {
        foreach (var page in pages)
        {
            foreach (var old in page.placed) { old.SetActive(false); Destroy(old); }
            page.placed.Clear();
            if (page.page != null)
                foreach (var sticker in page.page.stickers)
                {
                    if (sticker == null || sticker == moved || sticker.side != page.Side) continue;
                    var item = catalog != null ? catalog.Find(sticker.id) : null;
                    if (item?.image == null) continue;
                    var graphic = Art(page.stickerLayer, item.image, StickerSize);
                    graphic.rectTransform.anchoredPosition =
                        Vector2.Scale(sticker.position - Vector2.one * 0.5f, JournalLayout.PageSize);
                    graphic.raycastTarget = editing && held == null && !Data.ReadOnly;
                    PageView owner = page;
                    OnClick(graphic.gameObject, () => PickUp(item, sticker, owner));
                    page.placed.Add(graphic.gameObject);
                }
            page.placement.SetAsLastSibling();
        }
    }

    private void PickUp(SlabStickerCatalog.Entry item, SlabJournalData.Sticker existing, PageView from)
    {
        if (!editing || Data.ReadOnly || held != null) return;
        held = item;
        moved = existing;
        movedFrom = from;
        foreach (var page in pages) DeactivateFields(page);
        heldPreview.texture = item.image;
        heldPreview.rectTransform.sizeDelta = FitArt(item.image, 86);
        heldPreview.enabled = true;
        RefreshStickers();
        RefreshInput();
    }

    private void PlaceSticker(PageView page)
    {
        if (held == null || page.page == null || Mouse.current == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(page.root, Mouse.current.position.ReadValue(),
                EventCamera, out Vector2 point)) return;
        Vector2 size = JournalLayout.PageSize;
        Vector2 margin = FitArt(held.image, StickerSize) * 0.5f;
        point.x = Mathf.Clamp(point.x, margin.x - size.x * 0.5f, size.x * 0.5f - margin.x);
        point.y = Mathf.Clamp(point.y, margin.y - size.y * 0.5f, size.y * 0.5f - margin.y);
        var sticker = moved ?? new SlabJournalData.Sticker { id = held.id };
        sticker.position = new Vector2(point.x / size.x + 0.5f, point.y / size.y + 0.5f);
        sticker.side = page.Side;
        if (moved != null && movedFrom?.page != page.page) movedFrom?.page?.stickers.Remove(moved);
        if (!page.page.stickers.Contains(sticker)) page.page.stickers.Add(sticker);
        MarkDirty();
        CancelSticker();
    }

    private void DropInSatchel()
    {
        if (moved != null)
        {
            movedFrom?.page?.stickers.Remove(moved);
            MarkDirty();
        }
        CancelSticker();
    }

    // ---------- Helpers ----------

    /// <summary>A see-through graphic that still catches the pointer: Unity skips fully clear graphics that cull.</summary>
    private static void Invisible(Graphic graphic)
    {
        graphic.color = Color.clear;
        graphic.canvasRenderer.cullTransparentMesh = false;
    }

    private static RawImage Art(Transform parent, Texture2D texture, float maxSize)
    {
        var art = MakeRect("Sticker Art", parent, FitArt(texture, maxSize), Vector2.zero).gameObject.AddComponent<RawImage>();
        art.texture = texture;
        art.raycastTarget = false;
        return art;
    }

    private static Vector2 FitArt(Texture2D texture, float maxSize) =>
        new Vector2(texture.width, texture.height) * (maxSize / Mathf.Max(texture.width, texture.height));

    private static void OnClick(GameObject target, System.Action action) =>
        target.AddComponent<SlabJournalClick>().Click = action;

    private static Text Label(string name, Transform parent, Vector2 size, Vector2 at, string value, int fontSize)
    {
        var label = MakeRect(name, parent, size, at).gameObject.AddComponent<Text>();
        label.font = JournalText.Font;
        label.fontSize = fontSize;
        label.color = Paper;
        label.text = value;
        label.alignment = TextAnchor.MiddleCenter;
        label.supportRichText = false;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform MakeRect(string name, Transform parent, Vector2 size, Vector2 position)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    /// <summary>A child placed from its parent's top-left corner, y growing down.</summary>
    private static RectTransform TopLeft(string name, RectTransform parent, Rect area)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        Place(rect, area);
        return rect;
    }

    private static void Place(RectTransform rect, Rect area)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = area.size;
        rect.anchoredPosition = new Vector2(area.x, -area.y);
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }

    private void OnApplicationPause(bool paused) { if (paused) Save(); }
    private void OnApplicationQuit() => Save();

    private void OnDestroy()
    {
        JournalBook.PageUnlocked -= OnPageUnlocked;
        JournalBook.Edited -= OnEdited;
        if (spread != null) Save();
        foreach (var page in pages) page.ink?.Destroy();
        foreach (Texture2D icon in icons) Destroy(icon);
    }
}

internal sealed class JournalHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    internal System.Action<bool> Changed;
    public void OnPointerEnter(PointerEventData data) => Changed?.Invoke(true);
    public void OnPointerExit(PointerEventData data) => Changed?.Invoke(false);
}
