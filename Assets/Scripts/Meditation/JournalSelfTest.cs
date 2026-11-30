#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Play Mode checks for the journal, run by JournalValidation in the editor. Everything is saved
/// to scratch folders; the player's real journal is never opened.
/// </summary>
public static class JournalSelfTest
{
    public static IEnumerator Run(Action<bool, string> check)
    {
        string scratch = Path.Combine(Path.GetTempPath(), "journal-check-" + Guid.NewGuid().ToString("N"));
        string fresh = Path.Combine(scratch, "fresh"), legacy = Path.Combine(scratch, "legacy");
        var cleanup = new List<Object>();
        JournalBook.RootOverride = fresh;
        JournalBook.Reload();
        try
        {
            // A new journal starts with one spread of two note pages.
            var data = JournalBook.Data;
            check(!data.ReadOnly && data.pages.Count == 2 && data.CreatureCount == 0 && data.SpreadCount == 1, "fresh journal has one note spread");
            check(File.Exists(Path.Combine(fresh, SlabJournalData.FileName)), "fresh journal is saved");

            // Creature pages come first, in unlock order, each with a spread of its own.
            int unlocked = 0;
            JournalBook.PageUnlocked += _ => unlocked++;
            check(JournalBook.Unlock("birds") && JournalBook.Unlock("squirrel") && JournalBook.Unlock("water"), "families unlock");
            check(!JournalBook.Unlock("birds") && unlocked == 3, "a family unlocks once");
            check(data.CreatureCount == 3 && data.SpreadCount == 4, "three creature pages make three creature spreads");
            data.SpreadPages(1, out int left, out int right);
            check(left == 1 && right == 1 && data.IsCreatureSpread(1), "a creature fills its spread: details left, notes right");
            data.SpreadPages(3, out left, out right);
            check(left == 3 && right == 4 && !data.IsCreatureSpread(3), "notes start on a fresh spread");
            check(data.SpreadOf(4) == 3 && data.SpreadOf(1) == 1 && data.SpreadOf(2) == 2, "pages map to spreads");

            data.pages[0].name = "Feather";
            data.pages[0].checks[2] = 2;
            data.Save();
            JournalBook.Reload();
            data = JournalBook.Data;
            check(data.pages[0].familyId == "birds" && data.pages[0].name == "Feather" && data.pages[0].checks[2] == 2,
                "creature pages survive a reload");

            // Touching a creature unlocks its family.
            var holder = new GameObject("Touch fixture");
            holder.SetActive(false);
            cleanup.Add(holder);
            var fuzz = holder.AddComponent<FuzzCreature>();
            check(JournalBook.FamilyOf(fuzz) == "fuzz", "creature type maps to its catalog family");
            JournalBook.ReportTouch(fuzz);
            check(data.FindFamily("fuzz") == 3, "touching an unlisted family adds its page");

            // Text splitting keeps every piece inside the page.
            string longText = string.Join(" ", System.Linq.Enumerable.Repeat("observed the creature drifting near the water", 60));
            var pieces = JournalText.Split(longText, JournalLayout.NoteText.size, JournalLayout.NoteFont);
            check(pieces.Count > 1, "long text needs more than one page");
            foreach (string piece in pieces)
                check(JournalText.Fits(piece, JournalLayout.NoteText.size, JournalLayout.NoteFont), "each split piece fits");
            check(string.Join(" ", pieces).Replace(" ", "") == longText.Replace(" ", ""), "splitting loses no text");

            // Ink survives a save and load.
            var ink = new JournalInk();
            string inkPath = Path.Combine(fresh, "drawings", "ink-check.png");
            ink.Load(inkPath);
            ink.Stroke(new Vector2(0.2f, 0.3f), new Vector2(0.4f, 0.3f), 6f, false);
            check(ink.Save() && File.Exists(inkPath), "ink saves");
            var reloaded = new JournalInk();
            reloaded.Load(inkPath);
            reloaded.Apply();
            check(reloaded.Texture.GetPixelBilinear(0.3f, 0.3f).a > 0.5f && reloaded.Texture.GetPixelBilinear(0.3f, 0.8f).a < 0.1f,
                "ink reloads where it was drawn");
            ink.Destroy();
            reloaded.Destroy();

            yield return null;
            yield return MigrationChecks(legacy, check);
            yield return ViewChecks(check, cleanup);
            yield return ThoughtChecks(check, cleanup);
        }
        finally
        {
            foreach (var item in cleanup) if (item != null) Object.Destroy(item);
            JournalBook.RootOverride = null;
            JournalBook.Reload();
            try { Directory.Delete(scratch, true); } catch (Exception) { }
        }
    }

    private static IEnumerator MigrationChecks(string root, Action<bool, string> check)
    {
        // The migration's slab lookup must agree with the old canvas placed by real transforms.
        Vector2[,] grid = JournalMigration.LegacyUvGrid();
        var board = new GameObject("Legacy slab");
        board.transform.SetPositionAndRotation(new Vector3(3f, -2f, 17f), Quaternion.Euler(0f, 180f, 0f));
        var mesh = MeditationShapes.Slab(ReflectionSpace.SlabFace, 32);
        var collider = board.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        var face = new GameObject("Legacy face").transform;
        face.SetParent(board.transform, false);
        face.localPosition = new Vector3(0f, 2.65f, 0.64f);
        face.localRotation = Quaternion.Euler(0f, 180f, 0f);
        face.localScale = Vector3.one * 0.01f;
        Physics.SyncTransforms();
        foreach (Vector2 point in new[] { new Vector2(-400, 120), new Vector2(350, -60), new Vector2(0, 36) })
        {
            Vector3 world = face.TransformPoint(point);
            Vector3 toward = -board.transform.forward;
            check(collider.Raycast(new Ray(world - toward * 4f, toward), out RaycastHit hit, 10f), "legacy face lies over the slab");
            Vector2 mapped = JournalMigration.LegacyUvAt(grid, point.x, point.y);
            check((hit.textureCoord - mapped).magnitude < 0.004f, "migration finds old ink at " + point);
        }
        Object.Destroy(board);
        Object.Destroy(mesh);

        // An old page with ink near the left of its left half, text, and a sticker on each half.
        const int size = 1024;
        var paint = new byte[size * size];
        Vector2 uv = JournalMigration.LegacyUvAt(grid, -500f, 120f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            if (new Vector2(x - uv.x * size, y - uv.y * size).sqrMagnitude < 36f) paint[y * size + x] = 255;
        var encoder = new Texture2D(size, size, TextureFormat.R8, false);
        encoder.SetPixelData(paint, 0);
        encoder.Apply();
        Directory.CreateDirectory(Path.Combine(root, "drawings"));
        File.WriteAllBytes(Path.Combine(root, "drawings", "amphitheater-journal-first.png"), encoder.EncodeToPNG());
        Object.Destroy(encoder);
        string json = "{\"version\":1,\"viewedPage\":0,\"pages\":[{\"id\":\"amphitheater-journal-first\",\"text\":\"Old notes\"," +
                      "\"stickers\":[{\"id\":\"bird\",\"position\":{\"x\":0.25,\"y\":0.5}},{\"id\":\"squirrel\",\"position\":{\"x\":0.8,\"y\":0.9}}]}]}";
        File.WriteAllText(Path.Combine(root, SlabJournalData.LegacyFileName), json);

        var migrated = SlabJournalData.Load(root);
        check(!migrated.ReadOnly && migrated.pages.Count == 2, "one old page becomes a spread");
        check(migrated.pages[0].text == "Old notes" && migrated.pages[1].text == "", "old text lands on the left page");
        check(migrated.pages[0].stickers.Count == 1 && migrated.pages[0].stickers[0].id == "bird" &&
              Mathf.Abs(migrated.pages[0].stickers[0].position.x - 0.5f) < 0.01f, "left sticker stays on the left page");
        check(migrated.pages[1].stickers.Count == 1 && migrated.pages[1].stickers[0].id == "squirrel", "right sticker moves to the right page");
        check(File.Exists(Path.Combine(root, SlabJournalData.LegacyFileName)), "old journal file is kept");

        var left = new JournalInk();
        left.Load(migrated.InkPath(migrated.pages[0].id));
        left.Apply();
        float scale = JournalLayout.PageSize.x / 595f;
        Vector2 expected = new((-500f + 595f) * scale / JournalLayout.PageSize.x,
            1f - (192.5f - (120f - 36f)) * scale / JournalLayout.PageSize.y);
        check(left.Texture.GetPixelBilinear(expected.x, expected.y).a > 0.4f, "old ink keeps its place on the left page");
        check(!File.Exists(migrated.InkPath(migrated.pages[1].id)), "nothing was drawn on the right half");
        left.Destroy();
        check(File.Exists(Path.Combine(root, SlabJournalData.FileName)), "migrated journal is saved");
        check(SlabJournalData.Load(root).pages.Count == 2, "migration runs once");
        yield return null;
    }

    private static IEnumerator ViewChecks(Action<bool, string> check, List<Object> cleanup)
    {
        var data = JournalBook.Data;
        int spreadsBefore = data.SpreadCount;

        // The thought journal's overlay spread.
        var host = new GameObject("Thought check", typeof(RectTransform));
        cleanup.Add(host);
        var canvas = host.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var raycaster = host.AddComponent<GraphicRaycaster>();
        var view = host.AddComponent<JournalSpreadView>();
        view.Setup((RectTransform)host.transform, canvas, raycaster, Color.black, JournalSpreadView.Paper, Color.clear, 130);
        view.BeginEditing(SlabJournalButton.Action.Type, null);
        yield return null;

        int tabs = 0;
        foreach (var hover in host.GetComponentsInChildren<JournalHover>(true)) tabs++;
        check(tabs == data.CreatureCount + 1, "one bookmark per creature page plus Notes");

        // Clicking the second creature's bookmark opens that creature, and hovering a bookmark
        // raises it without moving the area under the pointer (which made it flicker).
        var squirrelTab = host.GetComponentsInChildren<JournalHover>(true)[1];
        var tabRect = (RectTransform)squirrelTab.transform;
        float restBottom = tabRect.anchoredPosition.y, restTop = restBottom + tabRect.sizeDelta.y;
        squirrelTab.GetComponent<SlabJournalClick>().Click();
        check(data.viewedPage == 1 && data.SpreadOf(data.viewedPage) == 1, "clicking a bookmark opens its creature");
        squirrelTab.Changed(true);
        for (float until = Time.realtimeSinceStartup + 0.4f; Time.realtimeSinceStartup < until;) yield return null;
        check(Mathf.Abs(tabRect.anchoredPosition.y - restBottom) < 0.01f && tabRect.anchoredPosition.y + tabRect.sizeDelta.y > restTop + 20f,
            "a hovered bookmark rises while its pointer area stays put");
        squirrelTab.Changed(false);

        check(view.ShowFamily("water") && data.SpreadOf(data.viewedPage) == 2, "bookmark jump reaches the water spread");
        check(view.ShowFamily("squirrel") && data.viewedPage == 1 && view.ShowFamily("water") && data.viewedPage == 2,
            "neighbouring creatures have their own spreads");
        InputField name = Find<InputField>(host, "Name", true);
        check(name != null, "creature page has a name field");
        name.text = "Nutkin";
        check(data.pages[2].name == "Nutkin", "typing a name records it");
        Button picked = Find<Button>(host, JournalSpreadView.CheckLabels[0], true);
        picked.onClick.Invoke();
        check(data.pages[2].checks[0] == 1, "a check mark records yes");
        picked.onClick.Invoke();
        check(data.pages[2].checks[0] == 2, "a second click records no");
        InputField notes = Find<InputField>(host, "Note Text", true);
        check(notes != null && ((Text)notes.placeholder).text == "What it does...", "the right page holds the creature's notes");
        notes.text = "Hums near rain";
        check(data.pages[2].text == "Hums near rain", "typing on the right page writes the creature's notes");

        view.ShowSpread(data.SpreadCount - 1);
        InputField note = Find<InputField>(host, "Note Text", true);
        check(note != null, "notes spread shows note pages");
        view.Turn(1);
        check(data.SpreadCount == spreadsBefore + 1, "turning past the end adds a note spread");

        view.SetTool(SlabJournalButton.Action.Draw);
        view.SetTool(SlabJournalButton.Action.Type);
        view.EndEditing();
        JournalBook.Reload();
        var saved = JournalBook.Data;
        check(saved.pages[2].name == "Nutkin" && saved.pages[2].checks[0] == 2 && saved.pages[2].text == "Hums near rain", "edits are saved when the journal closes");
        Object.Destroy(host);
        yield return null;

        // The slab builds its spread with physical stone controls.
        var slab = new GameObject("Slab check");
        cleanup.Add(slab);
        var journal = slab.AddComponent<SlabJournal>();
        journal.Setup(new[] { "birds" });
        int physical = 0;
        foreach (var control in slab.GetComponentsInChildren<SlabJournalButton>(true))
            if (control.GetComponent<BoxCollider>() != null) physical++;
        check(physical == 5, "slab has five physical controls");
        check(journal.FocusSize.x > 10f && journal.FocusSize.x < 13.5f && journal.FocusSize.y <= 7f, "spread and slips fit on the slab");
        yield return null;
    }

    private static IEnumerator ThoughtChecks(Action<bool, string> check, List<Object> cleanup)
    {
        var camera = new GameObject("Thought check camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        cleanup.Add(camera.gameObject);
        var player = new GameObject("Thought check player");
        cleanup.Add(player);
        var body = player.AddComponent<Rigidbody>();
        body.isKinematic = true;
        var controller = player.AddComponent<SmoothFirstPersonController>();
        for (int i = 0; i < 3; i++) yield return null;

        // Batch runs cannot deliver real key presses, so this takes the same path a Tab press does.
        check(!ThoughtJournal.IsOpen, "thought journal starts closed");
        ThoughtJournal.PressTabForEditor();
        yield return null;
        check(ThoughtJournal.IsOpen, "Tab opens the thought journal");
        check(MeditationController.BlocksPlayerInput, "thinking pauses gameplay input");
        SlabJournal thoughtSlab = ThoughtJournal.SlabForEditor;
        check(thoughtSlab != null && thoughtSlab.View.Editing, "the slab's spread is open for writing");
        var slabRenderer = thoughtSlab.GetComponent<MeshRenderer>();
        check(slabRenderer != null && slabRenderer.sharedMaterial != null &&
              slabRenderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off, "the real stone slab is shown, without shadows");
        int buttons = 0;
        foreach (var control in thoughtSlab.GetComponentsInChildren<SlabJournalButton>(true)) buttons++;
        check(buttons == 5, "the slab keeps its carved stone controls");
        Camera thoughtCamera = ThoughtJournal.ThoughtCameraForEditor;
        check(thoughtCamera != null && ThoughtJournal.StackedForEditor(camera), "the slab draws over the game view");
        check(UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(thoughtCamera).renderType ==
              UnityEngine.Rendering.Universal.CameraRenderType.Overlay, "the thought camera is an overlay");
        var bubble = ThoughtJournal.BubbleForEditor;
        check(bubble != null && bubble.sharedMaterial != null && bubble.sharedMaterial.shader.name == "Capstone/Meditation/ThoughtSeep" &&
              bubble.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off, "the seeping thought bubble is built, without shadows");
        int slips = 0;
        var widths = new HashSet<int>();
        foreach (var part in thoughtSlab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (part.name != "Stone" || part.transform.parent == null || !part.transform.parent.name.EndsWith("Slip")) continue;
            slips++;
            if (part.transform.parent.name == "Bookmark Slip") widths.Add(Mathf.RoundToInt(part.sharedMesh.bounds.size.x * 100f));
        }
        check(slips == JournalBook.Data.CreatureCount + 1, "each bookmark is a stone slip (" + slips + ")");
        check(widths.Count == 1, "every creature slip is the same size");
        Vector3 onScreen = thoughtCamera.WorldToViewportPoint(thoughtSlab.FocusCenter);
        check(onScreen.z > 0f && Mathf.Abs(onScreen.x - 0.5f) < 0.05f && onScreen.y > 0.3f && onScreen.y < 0.7f,
            "the slab's spread is in front of the camera");
        float left = thoughtCamera.WorldToViewportPoint(thoughtSlab.transform.TransformPoint(new Vector3(7f, 3f, 0.5f))).x;
        float right = thoughtCamera.WorldToViewportPoint(thoughtSlab.transform.TransformPoint(new Vector3(-7f, 3f, 0.5f))).x;
        for (float until = Time.realtimeSinceStartup + 0.5f; Time.realtimeSinceStartup < until;) yield return null;
        left = thoughtCamera.WorldToViewportPoint(thoughtSlab.transform.TransformPoint(new Vector3(7f, 3f, 0.5f))).x;
        right = thoughtCamera.WorldToViewportPoint(thoughtSlab.transform.TransformPoint(new Vector3(-7f, 3f, 0.5f))).x;
        check(left > 0.05f && right < 0.95f && right - left > 0.6f, "the whole slab fits on screen (" + left + " to " + right + ")");
        yield return Capture(camera, thoughtSlab, cleanup);
        ThoughtJournal.PressTabForEditor();
        yield return null;
        check(!ThoughtJournal.IsOpen && !thoughtSlab.View.Editing && !MeditationController.BlocksPlayerInput, "Tab closes it again");
        for (float until = Time.realtimeSinceStartup + 2f; ThoughtJournal.ShownForEditor && Time.realtimeSinceStartup < until;) yield return null;
        check(!ThoughtJournal.ShownForEditor && !ThoughtJournal.StackedForEditor(camera), "the thought fades away and leaves the camera");

        controller.SetRestricted(true);
        ThoughtJournal.PressTabForEditor();
        yield return null;
        check(!ThoughtJournal.IsOpen, "Tab does nothing while the player is restricted");
        controller.SetRestricted(false);
    }

    /// <summary>Saves what the player sees, with a wall close in front, to Logs/thought-journal.png.</summary>
    private static IEnumerator Capture(Camera main, SlabJournal thoughtSlab, List<Object> cleanup)
    {
        var sun = new GameObject("Capture sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(40f, 30f, 0f);
        cleanup.Add(sun.gameObject);
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = main.transform.position + main.transform.forward * 2.5f + Vector3.right * 1.5f;
        wall.transform.localScale = new Vector3(2f, 6f, 0.5f);
        cleanup.Add(wall);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.transform.position = main.transform.position + Vector3.down * 1.7f;
        floor.transform.localScale = Vector3.one * 5f;
        cleanup.Add(floor);
        main.clearFlags = CameraClearFlags.SolidColor;
        main.backgroundColor = new Color(0.35f, 0.5f, 0.62f);
        thoughtSlab.View.ShowFamily("water");
        yield return null;

        var target = new RenderTexture(1600, 900, 24);
        RenderTexture previous = main.targetTexture;
        main.targetTexture = target;
        try
        {
            main.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            image.Apply();
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/thought-journal.png"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.Destroy(image);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Thought journal capture skipped: " + exception.Message);
        }
        finally
        {
            RenderTexture.active = null;
            main.targetTexture = previous;
            target.Release();
            Object.Destroy(target);
        }
    }

    private static T Find<T>(GameObject root, string name, bool activeOnly) where T : Component
    {
        foreach (var item in root.GetComponentsInChildren<T>(!activeOnly))
            if (item.name == name && (!activeOnly || item.gameObject.activeInHierarchy)) return item;
        return null;
    }
}
#endif
