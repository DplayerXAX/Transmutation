using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The saved journal. Creature pages come first in the order they were unlocked, followed by
/// free note pages that are always added in pairs. A creature fills a whole spread (its details on
/// the left, its notes on the right); note pages are shown two at a time.
/// </summary>
[Serializable]
internal sealed class SlabJournalData
{
    internal const int CurrentVersion = 2;
    internal const string FileName = "slab-journal-v2.json";
    internal const string LegacyFileName = "slab-journal-v1.json";
    internal const int CheckCount = 5;
    internal const int NameLimit = 40;

    internal enum Kind { Note = 0, Creature = 1 }

    [Serializable]
    internal sealed class Page
    {
        public string id;
        public int kind;
        public string familyId = "";
        public string name = "";
        public List<int> checks = new();
        public string text = "";
        public List<Sticker> stickers = new();
        internal bool IsCreature => kind == (int)Kind.Creature;
    }

    [Serializable]
    internal sealed class Sticker
    {
        public string id;
        public Vector2 position;
        /// <summary>On a creature spread, 1 puts the sticker on the notes page; notes pages always use 0.</summary>
        public int side;
    }

    public int version = CurrentVersion;
    public int viewedPage;
    public List<Page> pages = new();
    [NonSerialized] private string root;
    [NonSerialized] private bool readOnly;
    internal bool ReadOnly => readOnly;
    internal string Root => root;
    private string JournalPath => Path.Combine(root, FileName);

    internal static SlabJournalData Load(string saveRoot)
    {
        string path = Path.Combine(saveRoot, FileName);
        if (File.Exists(path))
        {
            try
            {
                var saved = JsonUtility.FromJson<SlabJournalData>(File.ReadAllText(path));
                if (saved == null || saved.version != CurrentVersion || saved.pages == null)
                    throw new InvalidDataException("Unknown journal format.");
                saved.root = saveRoot;
                saved.Validate();
                return saved;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Could not open the journal. The file is being preserved: " + exception.Message);
                return Create(saveRoot, true);
            }
        }

        var journal = Create(saveRoot, false);
        try
        {
            JournalMigration.Import(journal, saveRoot);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not import the old slab journal. It is being preserved: " + exception.Message);
            return Create(saveRoot, true);
        }
        journal.Validate();
        journal.Save();
        return journal;
    }

    private static SlabJournalData Create(string root, bool readOnly)
    {
        var journal = new SlabJournalData { root = root, readOnly = readOnly };
        journal.Validate();
        return journal;
    }

    /// <summary>Repairs lists and order so every spread can be shown.</summary>
    private void Validate()
    {
        var ids = new HashSet<string>();
        var families = new HashSet<string>();
        var creatures = new List<Page>();
        var notes = new List<Page>();
        foreach (Page page in pages)
        {
            if (page == null) continue;
            if (string.IsNullOrEmpty(page.id) || page.id != Path.GetFileName(page.id) || !ids.Add(page.id))
                throw new InvalidDataException("Invalid page ID.");
            page.text ??= "";
            page.name ??= "";
            page.familyId ??= "";
            page.stickers ??= new List<Sticker>();
            page.checks ??= new List<int>();
            while (page.checks.Count < CheckCount) page.checks.Add(0);
            if (page.checks.Count > CheckCount) page.checks.RemoveRange(CheckCount, page.checks.Count - CheckCount);
            for (int i = 0; i < CheckCount; i++) page.checks[i] = Mathf.Clamp(page.checks[i], 0, 2);
            // A second page for the same family keeps its writing as a note.
            if (page.kind == (int)Kind.Creature && page.familyId.Length > 0 && families.Add(page.familyId))
                creatures.Add(page);
            else
            {
                page.kind = (int)Kind.Note;
                notes.Add(page);
            }
        }
        if (notes.Count == 0 || notes.Count % 2 != 0) notes.Add(NewPage(Kind.Note));
        if (notes.Count < 2) notes.Add(NewPage(Kind.Note));
        pages.Clear();
        pages.AddRange(creatures);
        pages.AddRange(notes);
        version = CurrentVersion;
        viewedPage = Mathf.Clamp(viewedPage, 0, pages.Count - 1);
    }

    internal static Page NewPage(Kind kind, string familyId = "")
    {
        var page = new Page
        {
            id = "journal-" + Guid.NewGuid().ToString("N"),
            kind = (int)kind,
            familyId = familyId ?? ""
        };
        for (int i = 0; i < CheckCount; i++) page.checks.Add(0);
        return page;
    }

    internal int CreatureCount
    {
        get
        {
            int count = 0;
            while (count < pages.Count && pages[count].IsCreature) count++;
            return count;
        }
    }

    internal int FindFamily(string familyId)
    {
        int creatures = CreatureCount;
        for (int i = 0; i < creatures; i++)
            if (pages[i].familyId == familyId) return i;
        return -1;
    }

    internal Page AddCreaturePage(string familyId)
    {
        int at = CreatureCount;
        var page = NewPage(Kind.Creature, familyId);
        pages.Insert(at, page);
        if (viewedPage >= at) viewedPage++;
        return page;
    }

    internal void AddNotePair()
    {
        pages.Add(NewPage(Kind.Note));
        pages.Add(NewPage(Kind.Note));
    }

    private int CreatureSpreads => CreatureCount;
    internal int SpreadCount => CreatureSpreads + (pages.Count - CreatureCount + 1) / 2;
    internal bool IsCreatureSpread(int spread) => spread < CreatureSpreads;

    /// <summary>
    /// Page indices on a spread. A creature spread shows the same page on both sides (details,
    /// then notes); -1 marks a missing page.
    /// </summary>
    internal void SpreadPages(int spread, out int left, out int right)
    {
        int creatures = CreatureCount;
        int creatureSpreads = CreatureSpreads;
        if (spread < creatureSpreads)
        {
            left = right = spread;
            return;
        }
        left = creatures + (spread - creatureSpreads) * 2;
        right = left + 1 < pages.Count ? left + 1 : -1;
        if (left >= pages.Count) left = right = -1;
    }

    internal int SpreadOf(int page)
    {
        int creatures = CreatureCount;
        page = Mathf.Clamp(page, 0, pages.Count - 1);
        return page < creatures ? page : CreatureSpreads + (page - creatures) / 2;
    }

    /// <summary>The spread's index within its own section, and how many spreads that section has.</summary>
    internal void SectionPosition(int spread, out int index, out int count)
    {
        if (IsCreatureSpread(spread)) { index = spread; count = CreatureSpreads; }
        else { index = spread - CreatureSpreads; count = SpreadCount - CreatureSpreads; }
    }

    internal string InkPath(string pageId) => Path.Combine(root, "drawings", pageId + ".png");
    /// <summary>Drawing on a creature's notes page (the right side of its spread).</summary>
    internal string NotesInkPath(string pageId) => InkPath(pageId + "-notes");

    internal bool Save()
    {
        if (readOnly) return false;
        try
        {
            WriteAtomic(JournalPath, System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(this, true)));
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not save the journal: " + exception.Message);
            return false;
        }
    }

    internal static void WriteAtomic(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temporary = path + ".tmp";
        File.WriteAllBytes(temporary, bytes);
        if (File.Exists(path)) File.Replace(temporary, path, null);
        else File.Move(temporary, path);
    }
}
