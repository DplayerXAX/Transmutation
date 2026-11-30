using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>The one journal shared by the slab and the Tab journal, plus creature-page unlocks.</summary>
public static class JournalBook
{
    private static SlabJournalData data;
    private static string loadedRoot;
    private static Dictionary<string, string> familyByType;
    /// <summary>Validation points the journal at a scratch folder so real saves stay untouched.</summary>
    internal static string RootOverride;

    /// <summary>A creature page was added. Views rebuild their bookmarks.</summary>
    internal static event Action<SlabJournalData.Page> PageUnlocked;
    /// <summary>A view finished editing. Other views reload what they show.</summary>
    internal static event Action<object> Edited;

    internal static SlabJournalData Data
    {
        get
        {
            string root = RootOverride ?? ReflectionStorage.Root;
            if (data == null || loadedRoot != root)
            {
                data = SlabJournalData.Load(root);
                loadedRoot = root;
            }
            return data;
        }
    }

    internal static void NotifyEdited(object source) => Edited?.Invoke(source);

    /// <summary>Forget the loaded journal so the next use reads the file again (editor tools).</summary>
    internal static void Reload()
    {
        data = null;
        loadedRoot = null;
    }

    /// <summary>The catalog family a creature belongs to, or null when it has no journal page.</summary>
    internal static string FamilyOf(Creature creature)
    {
        if (creature == null) return null;
        if (familyByType == null)
        {
            familyByType = new Dictionary<string, string>(StringComparer.Ordinal);
            var catalog = ReflectionCatalog.Load();
            if (catalog != null && catalog.Exhibits != null)
                foreach (var exhibit in catalog.Exhibits)
                    if (exhibit != null && !string.IsNullOrWhiteSpace(exhibit.id) && !string.IsNullOrWhiteSpace(exhibit.creatureType))
                        familyByType[exhibit.creatureType] = exhibit.id;
        }
        return familyByType.TryGetValue(creature.GetType().Name, out string family) ? family : null;
    }

    /// <summary>Picking up or interacting with a creature opens a blank page for its family.</summary>
    internal static void ReportTouch(Creature creature)
    {
        if (creature == null || creature.IsDead) return;
        string family = FamilyOf(creature);
        if (family != null) Unlock(family);
    }

    internal static bool Unlock(string familyId)
    {
        var journal = Data;
        if (journal.ReadOnly || string.IsNullOrEmpty(familyId) || journal.FindFamily(familyId) >= 0) return false;
        var page = journal.AddCreaturePage(familyId);
        journal.Save();
        PageUnlocked?.Invoke(page);
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        data = null;
        loadedRoot = null;
        familyByType = null;
        PageUnlocked = null;
        Edited = null;
    }

#if UNITY_EDITOR
    public static int UnlockAllForEditor(ReflectionCatalog catalog)
    {
        Reload();
        int added = 0;
        foreach (var exhibit in catalog.Exhibits)
            if (exhibit != null && Unlock(exhibit.id)) added++;
        Reload();
        return added;
    }

    /// <summary>Turns creature pages back into notes, so nothing written is lost.</summary>
    public static int ClearCreaturePagesForEditor()
    {
        Reload();
        var journal = Data;
        if (journal.ReadOnly) return 0;
        int cleared = 0;
        var kept = new List<SlabJournalData.Page>();
        var written = new List<SlabJournalData.Page>();
        foreach (var page in journal.pages)
        {
            if (!page.IsCreature) { kept.Add(page); continue; }
            cleared++;
            bool hasWriting = page.name.Length > 0 || page.text.Length > 0 || page.stickers.Count > 0 ||
                              page.checks.Exists(value => value != 0) || File.Exists(journal.InkPath(page.id)) || File.Exists(journal.NotesInkPath(page.id));
            if (!hasWriting) continue;
            if (page.name.Length > 0) page.text = page.name + "\n" + page.text;
            page.kind = (int)SlabJournalData.Kind.Note;
            foreach (var sticker in page.stickers) sticker.side = 0;
            page.familyId = "";
            written.Add(page);
        }
        journal.pages.Clear();
        journal.pages.AddRange(kept);
        journal.pages.AddRange(written);
        if (written.Count % 2 != 0) journal.pages.Add(SlabJournalData.NewPage(SlabJournalData.Kind.Note));
        journal.viewedPage = 0;
        journal.Save();
        Reload();
        return cleared;
    }
#endif
}

/// <summary>Sizes shared by every view of a page, in page units.</summary>
internal static class JournalLayout
{
    // Wide pages so the spread fills the giant slab's face.
    internal static readonly Vector2 PageSize = new(640, 470);
    internal const float Gutter = 28f;
    internal static float SpreadWidth => PageSize.x * 2f + Gutter;
    internal const int InkWidth = 960, InkHeight = 705;
    internal const float InkPixelsPerUnit = InkWidth / 640f;
    internal static readonly Rect NoteText = new(16, 14, 608, 442);
    internal const int NoteFont = 26;
    // A creature has a whole spread. Left page, top to bottom: its sticker and name, then one
    // column of checks; whatever room is left is for drawing. The right page is its free notes,
    // laid out like a note page (NoteText).
    internal static readonly Rect Portrait = new(14, 12, 124, 124);
    internal static readonly Rect NameField = new(156, 46, 468, 62);
    internal const int NameFont = 40;
    internal const float ChecksTop = 162f, CheckRow = 60f, CheckColumn = 608f;
    internal const int ChecksPerColumn = 5, CheckFont = 30;
    internal const float CheckBox = 36f;
}

/// <summary>Measures and splits text with the same rules the page fields use.</summary>
internal static class JournalText
{
    private static Font font;
    private static readonly TextGenerator Generator = new();
    internal static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    internal static bool Fits(string text, Vector2 size, int fontSize)
    {
        if (string.IsNullOrEmpty(text)) return true;
        var settings = new TextGenerationSettings
        {
            font = Font,
            fontSize = fontSize,
            lineSpacing = 1f,
            richText = false,
            scaleFactor = 1f,
            color = Color.white,
            fontStyle = FontStyle.Normal,
            textAnchor = TextAnchor.UpperLeft,
            horizontalOverflow = HorizontalWrapMode.Wrap,
            verticalOverflow = VerticalWrapMode.Overflow,
            generationExtents = size,
            pivot = Vector2.zero,
            generateOutOfBounds = true
        };
        string measured = text.EndsWith("\n") ? text + " " : text;
        return Generator.GetPreferredHeight(measured, settings) <= size.y;
    }

    /// <summary>Breaks text into page-sized pieces, preferring line and word breaks.</summary>
    internal static List<string> Split(string text, Vector2 size, int fontSize)
    {
        var pieces = new List<string>();
        string rest = text ?? "";
        while (rest.Length > 0)
        {
            if (Fits(rest, size, fontSize)) { pieces.Add(rest); break; }
            int low = 1, high = rest.Length - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (Fits(rest.Substring(0, middle), size, fontSize)) low = middle;
                else high = middle - 1;
            }
            int cut = low;
            int brk = rest.LastIndexOfAny(new[] { '\n', ' ' }, Mathf.Max(0, cut - 1));
            if (brk > cut / 2) cut = brk + 1;
            pieces.Add(rest.Substring(0, cut).TrimEnd(' ', '\n'));
            rest = rest.Substring(cut).TrimStart(' ');
        }
        return pieces;
    }
}

/// <summary>Ink for one page: a byte per pixel, shown as the alpha of a white texture.</summary>
internal sealed class JournalInk
{
    private readonly byte[] values;
    private readonly Color32[] pixels;
    private bool dirty, unsaved;
    private string path;
    internal Texture2D Texture { get; }
    internal bool Unsaved => unsaved;

    internal JournalInk()
    {
        values = new byte[JournalLayout.InkWidth * JournalLayout.InkHeight];
        pixels = new Color32[values.Length];
        Texture = new Texture2D(JournalLayout.InkWidth, JournalLayout.InkHeight, TextureFormat.RGBA32, false)
        {
            name = "Journal ink",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
    }

    internal void Load(string pagePath)
    {
        path = pagePath;
        Array.Clear(values, 0, values.Length);
        byte[] bytes = pagePath == null ? null : ReflectionStorage.LoadBytes(pagePath);
        if (bytes != null)
        {
            var loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (loaded.LoadImage(bytes))
            {
                Color32[] source = loaded.GetPixels32();
                int width = JournalLayout.InkWidth, height = JournalLayout.InkHeight;
                if (loaded.width == width && loaded.height == height)
                    for (int i = 0; i < values.Length && i < source.Length; i++) values[i] = source[i].r;
                else
                    // Ink saved at an older page size is stretched onto the current page.
                    for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        int sx = Mathf.Min(loaded.width - 1, x * loaded.width / width);
                        int sy = Mathf.Min(loaded.height - 1, y * loaded.height / height);
                        values[y * width + x] = source[sy * loaded.width + sx].r;
                    }
            }
            UnityEngine.Object.Destroy(loaded);
        }
        dirty = true;
        unsaved = false;
        Apply();
    }

    internal void Stroke(Vector2 fromUv, Vector2 toUv, float radius, bool erase)
    {
        if (path == null) return;
        int width = JournalLayout.InkWidth, height = JournalLayout.InkHeight;
        Vector2 a = new(fromUv.x * width, fromUv.y * height);
        Vector2 b = new(toUv.x * width, toUv.y * height);
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / Mathf.Max(0.5f, radius * 0.3f)));
        for (int s = 0; s <= steps; s++) Stamp(Vector2.Lerp(a, b, (float)s / steps), radius, erase);
        dirty = unsaved = true;
    }

    private void Stamp(Vector2 centre, float radius, bool erase)
    {
        int width = JournalLayout.InkWidth, height = JournalLayout.InkHeight;
        int minX = Mathf.Max(0, Mathf.FloorToInt(centre.x - radius - 1f));
        int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(centre.x + radius + 1f));
        int minY = Mathf.Max(0, Mathf.FloorToInt(centre.y - radius - 1f));
        int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(centre.y + radius + 1f));
        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            float strength = Mathf.Clamp01(radius - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), centre) + 0.5f);
            if (strength <= 0f) continue;
            int i = y * width + x;
            values[i] = erase
                ? (byte)Mathf.Min(values[i], Mathf.RoundToInt((1f - strength) * 255f))
                : (byte)Mathf.Max(values[i], Mathf.RoundToInt(strength * 255f));
        }
    }

    internal void Apply()
    {
        if (!dirty) return;
        dirty = false;
        for (int i = 0; i < values.Length; i++) pixels[i] = new Color32(255, 255, 255, values[i]);
        Texture.SetPixels32(pixels);
        Texture.Apply(false);
    }

    internal bool Save()
    {
        if (!unsaved || path == null) return true;
        try
        {
            WritePng(path, values);
            unsaved = false;
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not save journal ink: " + exception.Message);
            return false;
        }
    }

    internal static void WritePng(string pngPath, byte[] ink)
    {
        var encoder = new Texture2D(JournalLayout.InkWidth, JournalLayout.InkHeight, TextureFormat.R8, false);
        encoder.SetPixelData(ink, 0);
        encoder.Apply(false);
        byte[] png = encoder.EncodeToPNG();
        if (Application.isPlaying) UnityEngine.Object.Destroy(encoder);
        else UnityEngine.Object.DestroyImmediate(encoder);
        SlabJournalData.WriteAtomic(pngPath, png);
    }

    internal void Destroy()
    {
        if (Texture == null) return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(Texture);
        else UnityEngine.Object.DestroyImmediate(Texture);
    }
}

/// <summary>
/// Turns the version 1 journal (one wide page drawn straight onto the slab) into pairs of
/// half pages. The left half of each old page becomes a left page and the right half a right
/// page, scaled to the new page width and kept against the top. Old files are left in place.
/// </summary>
internal static class JournalMigration
{
    private static readonly Vector2 LegacyArea = new(1190, 385);
    private const float LegacyAreaY = 36f, LegacyUnit = 0.01f, LegacyFaceHeight = 2.65f;
    private const int GridX = 61, GridY = 21;

    [Serializable]
    private sealed class LegacyJournal
    {
        public int version;
        public List<LegacyPage> pages;
    }

    [Serializable]
    private sealed class LegacyPage
    {
        public string id;
        public string text;
        public List<SlabJournalData.Sticker> stickers;
    }

    internal static void Import(SlabJournalData journal, string root)
    {
        var legacy = ReadLegacy(root);
        if (legacy.Count == 0) return;
        Vector2[,] uvGrid = null;
        float scale = JournalLayout.PageSize.x / (LegacyArea.x * 0.5f);
        var notes = new List<SlabJournalData.Page>();
        foreach (var (old, inkPath) in legacy)
        {
            var left = SlabJournalData.NewPage(SlabJournalData.Kind.Note);
            var right = SlabJournalData.NewPage(SlabJournalData.Kind.Note);
            notes.Add(left);
            notes.Add(right);

            if (old.stickers != null)
                foreach (var sticker in old.stickers)
                {
                    if (sticker == null || string.IsNullOrEmpty(sticker.id)) continue;
                    bool onRight = sticker.position.x >= 0.5f;
                    float fromLeft = sticker.position.x * LegacyArea.x - (onRight ? LegacyArea.x * 0.5f : 0f);
                    float fromTop = (1f - sticker.position.y) * LegacyArea.y;
                    var moved = new SlabJournalData.Sticker
                    {
                        id = sticker.id,
                        position = new Vector2(
                            Mathf.Clamp(fromLeft * scale / JournalLayout.PageSize.x, 0.08f, 0.92f),
                            Mathf.Clamp(1f - fromTop * scale / JournalLayout.PageSize.y, 0.08f, 0.92f))
                    };
                    (onRight ? right : left).stickers.Add(moved);
                }

            byte[] bytes = inkPath != null ? ReflectionStorage.LoadBytes(inkPath) : null;
            if (bytes != null)
            {
                uvGrid ??= LegacyUvGrid();
                var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (image.LoadImage(bytes))
                {
                    Color32[] source = image.GetPixels32();
                    WriteHalf(journal.InkPath(left.id), source, image.width, image.height, uvGrid, false, scale);
                    WriteHalf(journal.InkPath(right.id), source, image.width, image.height, uvGrid, true, scale);
                }
                DestroyNow(image);
            }

            // Old text was laid out across the whole slab; let it flow over the new, narrower pages.
            var pieces = JournalText.Split(old.text ?? "", JournalLayout.NoteText.size, JournalLayout.NoteFont);
            for (int i = 0; i < pieces.Count; i++)
            {
                if (i >= 2 && i % 2 == 0)
                {
                    notes.Add(SlabJournalData.NewPage(SlabJournalData.Kind.Note));
                    notes.Add(SlabJournalData.NewPage(SlabJournalData.Kind.Note));
                }
                SlabJournalData.Page target = i == 0 ? left : i == 1 ? right : notes[notes.Count - 2 + i % 2];
                target.text = pieces[i];
            }
        }
        journal.pages.Clear();
        journal.pages.AddRange(notes);
    }

    private static List<(LegacyPage, string)> ReadLegacy(string root)
    {
        var result = new List<(LegacyPage, string)>();
        string drawings = Path.Combine(root, "drawings");
        string journalPath = Path.Combine(root, SlabJournalData.LegacyFileName);
        string firstInk = Path.Combine(drawings, "amphitheater-journal-first.png");
        string oldestInk = Path.Combine(drawings, "amphitheater-slab-v1.png");
        if (File.Exists(journalPath))
        {
            var saved = JsonUtility.FromJson<LegacyJournal>(File.ReadAllText(journalPath));
            if (saved == null || saved.version != 1 || saved.pages == null || saved.pages.Count == 0)
                throw new InvalidDataException("Unknown or empty journal format.");
            foreach (var page in saved.pages)
            {
                if (page == null || string.IsNullOrEmpty(page.id) || page.id != Path.GetFileName(page.id))
                    throw new InvalidDataException("Invalid page ID.");
                string ink = Path.Combine(drawings, page.id + ".png");
                if (!File.Exists(ink) && page == saved.pages[0] && File.Exists(oldestInk)) ink = oldestInk;
                result.Add((page, File.Exists(ink) ? ink : null));
            }
        }
        else if (File.Exists(firstInk) || File.Exists(oldestInk))
            result.Add((new LegacyPage { text = "" }, File.Exists(firstInk) ? firstInk : oldestInk));
        return result;
    }

    /// <summary>Where each point of the old writing area landed in the slab's ink texture.</summary>
    internal static Vector2[,] LegacyUvGrid()
    {
        var grid = new Vector2[GridX, GridY];
        var probe = new GameObject("Journal migration probe");
        if (!Application.isPlaying) probe.hideFlags = HideFlags.HideAndDontSave;
        // In Play Mode the probe lives in its own physics scene, so it never touches anything in the world.
        UnityEngine.SceneManagement.Scene probeScene = default;
        if (Application.isPlaying)
        {
            probeScene = UnityEngine.SceneManagement.SceneManager.CreateScene("Journal migration probe " + Guid.NewGuid().ToString("N"),
                new UnityEngine.SceneManagement.CreateSceneParameters(UnityEngine.SceneManagement.LocalPhysicsMode.Physics3D));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(probe, probeScene);
        }
        Mesh mesh = MeditationShapes.Slab(ReflectionSpace.SlabFace, 32);
        var collider = probe.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        for (int x = 0; x < GridX; x++)
        for (int y = 0; y < GridY; y++)
        {
            float faceX = (x / (GridX - 1f) - 0.5f) * LegacyArea.x;
            float faceY = LegacyAreaY + (y / (GridY - 1f) - 0.5f) * LegacyArea.y;
            // The old canvas was turned half way round on the slab, so its x runs along the slab's -x.
            var origin = new Vector3(-faceX * LegacyUnit, LegacyFaceHeight + faceY * LegacyUnit, 5f);
            grid[x, y] = collider.Raycast(new Ray(origin, Vector3.back), out RaycastHit hit, 20f)
                ? hit.textureCoord
                : new Vector2(float.NaN, float.NaN);
        }
        DestroyNow(probe);
        if (probeScene.IsValid()) UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(probeScene);
        DestroyNow(mesh);
        return grid;
    }

    private static void WriteHalf(string path, Color32[] source, int width, int height, Vector2[,] grid,
        bool rightHalf, float scale)
    {
        int inkWidth = JournalLayout.InkWidth, inkHeight = JournalLayout.InkHeight;
        var ink = new byte[inkWidth * inkHeight];
        bool any = false;
        float half = LegacyArea.x * 0.5f;
        for (int py = 0; py < inkHeight; py++)
        for (int px = 0; px < inkWidth; px++)
        {
            float fromLeft = (px + 0.5f) / inkWidth * JournalLayout.PageSize.x / scale;
            float fromTop = (1f - (py + 0.5f) / inkHeight) * JournalLayout.PageSize.y / scale;
            if (fromLeft > half || fromTop > LegacyArea.y) continue;
            float faceX = rightHalf ? fromLeft : fromLeft - half;
            float faceY = LegacyArea.y * 0.5f - fromTop;
            float gx = (faceX / LegacyArea.x + 0.5f) * (GridX - 1);
            float gy = (faceY / LegacyArea.y + 0.5f) * (GridY - 1);
            Vector2 uv = Bilinear(grid, gx, gy);
            if (float.IsNaN(uv.x)) continue;
            byte value = Sample(source, width, height, uv);
            ink[py * inkWidth + px] = value;
            any |= value > 0;
        }
        if (any) JournalInk.WritePng(path, ink);
    }

    /// <summary>Old ink texture coordinate under a point of the old canvas (canvas units, y up).</summary>
    internal static Vector2 LegacyUvAt(Vector2[,] grid, float faceX, float faceY) =>
        Bilinear(grid, (faceX / LegacyArea.x + 0.5f) * (GridX - 1), ((faceY - LegacyAreaY) / LegacyArea.y + 0.5f) * (GridY - 1));

    private static Vector2 Bilinear(Vector2[,] grid, float x, float y)
    {
        int x0 = Mathf.Clamp(Mathf.FloorToInt(x), 0, GridX - 2), y0 = Mathf.Clamp(Mathf.FloorToInt(y), 0, GridY - 2);
        float tx = Mathf.Clamp01(x - x0), ty = Mathf.Clamp01(y - y0);
        Vector2 bottom = Vector2.Lerp(grid[x0, y0], grid[x0 + 1, y0], tx);
        Vector2 top = Vector2.Lerp(grid[x0, y0 + 1], grid[x0 + 1, y0 + 1], tx);
        return Vector2.Lerp(bottom, top, ty);
    }

    private static byte Sample(Color32[] source, int width, int height, Vector2 uv)
    {
        float x = Mathf.Clamp(uv.x * width - 0.5f, 0f, width - 1f);
        float y = Mathf.Clamp(uv.y * height - 0.5f, 0f, height - 1f);
        int x0 = (int)x, y0 = (int)y;
        int x1 = Mathf.Min(x0 + 1, width - 1), y1 = Mathf.Min(y0 + 1, height - 1);
        float tx = x - x0, ty = y - y0;
        float bottom = Mathf.Lerp(source[y0 * width + x0].r, source[y0 * width + x1].r, tx);
        float top = Mathf.Lerp(source[y1 * width + x0].r, source[y1 * width + x1].r, tx);
        return (byte)Mathf.RoundToInt(Mathf.Lerp(bottom, top, ty));
    }

    private static void DestroyNow(UnityEngine.Object target)
    {
        if (target == null) return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(target);
        else UnityEngine.Object.DestroyImmediate(target);
    }
}
