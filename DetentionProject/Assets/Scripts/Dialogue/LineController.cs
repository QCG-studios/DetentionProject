using System;
using System.Collections;
using System.Collections.Generic;
using DialogueGraph.Runtime;
using UnityEngine;

public class LineController : MonoBehaviour {
    public LineEntry Prefab;
    public NPCDialogue Owner;
    private List<LineEntry> entries;
    [SerializeField] private UIInputReader input;
    private int selectedIndex;
    private bool isActive;

    /// <summary>Algumas cenas não tinham o leitor de input ligado; o NPCDialogue passa o dele.</summary>
    public UIInputReader Input
    {
        get => input;
        set
        {
            if (input == value) return;
            bool wasEnabled = isActiveAndEnabled && input != null;
            if (wasEnabled) OnDisable();
            input = value;
            if (isActiveAndEnabled) OnEnable();
        }
    }

    protected void OnEnable()
    {
        if (input == null) return;
        input.ConfirmEvent += OnConfirm;
        input.UpEvent += OnUpPressed;
        input.DownEvent += OnDownPressed;
    }
    protected void OnDisable()
    {
        if (input == null) return;
        input.ConfirmEvent -= OnConfirm;
        input.UpEvent -= OnUpPressed;
        input.DownEvent -= OnDownPressed;
    }

    private bool HasEntries => isActive && entries != null && entries.Count > 0;

    protected void OnUpPressed() {
        if (!HasEntries) return;
        var nextIndex = Mathf.Max(selectedIndex - 1, 0);
        entries[selectedIndex].Select(false);
        entries[nextIndex].Select(true);
        selectedIndex = nextIndex;
    }
    protected void OnDownPressed()
    {
        if (!HasEntries) return;
        var nextIndex = Mathf.Min(selectedIndex + 1, entries.Count - 1);
        entries[selectedIndex].Select(false);
        entries[nextIndex].Select(true);
        selectedIndex = nextIndex;
    }

    protected void OnConfirm()
    {
        if (!HasEntries) return;
        SelectLine(selectedIndex);
    }

    public void Clear() {
        if (entries == null) return;
        entries.ForEach(entry => Destroy(entry.gameObject));
        entries.Clear();
    }

    public void Initialize(List<ConversationLine> lines) {
        isActive = true;
        entries = new List<LineEntry>();
        for (var i = 0; i < lines.Count; i++) {
            var line = lines[i];
            var entry = Instantiate(Prefab, transform);
            entry.Initialize(line.Message);
            entries.Add(entry);
        }

        selectedIndex = 0;
        entries[0].Select(true);
    }

    public void SelectLine(int index) {
        if (Owner == null) return;
        Clear();
        isActive = false;
        selectedIndex = -1;
        Owner.PlayerSelect(index);
    }

    private void Update() {
        if(!isActive) return;
    }
}
