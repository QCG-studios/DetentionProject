using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Volume no painel de Opções do menu de pausa (o painel só tinha o botão Voltar).
/// Quatro barras: Geral, Música, Efeitos e Ambiente, nos mesmos parâmetros do AudioMixer e
/// nas mesmas chaves do PlayerPrefs usados pelas Configurações do menu principal (VolumeSlider).
/// A última linha alterna os nomes dos botões do controle (Xbox / PlayStation).
/// Mouse arrasta; teclado/controle: cima/baixo escolhe a linha, esquerda/direita muda 10%.
/// </summary>
public class VolumeOptions : MonoBehaviour
{
    private static readonly (string label, string parameter)[] Channels =
    {
        ("Geral", "MasterVolume"),
        ("Música", "MusicVolume"),
        ("Efeitos", "SoundEffectsVolume"),
        ("Ambiente", "AmbianceVolume"),
    };

    private static readonly Color Highlight = new Color(1f, 0.85f, 0.35f);

    private PauseMenu pause;
    private Button backButton;
    private TextMeshProUGUI backText;
    private readonly Slider[] sliders = new Slider[4];
    private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[4];
    private readonly TextMeshProUGUI[] values = new TextMeshProUGUI[4];
    private TextMeshProUGUI padLabel, padValue;
    private int row;
    private const int PadRow = 4, BackRow = 5;
    private bool subscribed;

    // ------------------------------------------------------------------ volume salvo

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyAll(); // vale mesmo quando o jogo começa direto numa cena (Continuar)
        foreach (PauseMenu p in FindObjectsOfType<PauseMenu>(true))
        {
            if (p.gameObject.scene != scene || p.optionsPanel == null) continue;
            if (p.optionsPanel.GetComponent<VolumeOptions>() == null)
                p.optionsPanel.AddComponent<VolumeOptions>().pause = p;
        }
    }

    private static AudioMixer Mixer
    {
        get
        {
            ProgressionAssets assets = ProgressionAssets.Instance;
            return assets != null && assets.sfxMixerGroup != null ? assets.sfxMixerGroup.audioMixer : null;
        }
    }

    /// <summary>Linha selecionada (teste automático).</summary>
    public int SelectedRow => row;

    public static float Get(string parameter) => PlayerPrefs.GetFloat(parameter, 1f);

    public static void Set(string parameter, float value)
    {
        value = Mathf.Clamp(value, 0.0001f, 1f);
        PlayerPrefs.SetFloat(parameter, value);
        AudioMixer mixer = Mixer;
        if (mixer != null) mixer.SetFloat(parameter, Mathf.Log10(value) * 20f);
    }

    private static void ApplyAll()
    {
        foreach (var c in Channels) Set(c.parameter, Get(c.parameter));
    }

    // ------------------------------------------------------------------ painel

    private void Start()
    {
        Transform back = transform.Find("Back");
        if (back != null)
        {
            backButton = back.GetComponent<Button>();
            backText = back.GetComponentInChildren<TextMeshProUGUI>();
        }

        RectTransform panel = transform as RectTransform;
        TextMeshProUGUI title = Text(panel, "Opções", 54, Highlight, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0, 215), new Vector2(800, 70));

        for (int i = 0; i < Channels.Length; i++)
        {
            float y = RowY(i);
            labels[i] = Text(panel, Channels[i].label, 34, Color.white, TextAlignmentOptions.Right);
            Place(labels[i].rectTransform, new Vector2(-330, y), new Vector2(220, 60));
            sliders[i] = BuildSlider(panel, new Vector2(10, y));
            values[i] = Text(panel, "", 32, Color.white, TextAlignmentOptions.Left);
            Place(values[i].rectTransform, new Vector2(330, y), new Vector2(120, 60));

            int index = i;
            sliders[i].value = Get(Channels[i].parameter);
            sliders[i].onValueChanged.AddListener(v =>
            {
                Set(Channels[index].parameter, v);
                row = index;
                Refresh();
            });
        }

        padLabel = Text(panel, "Controle", 34, Color.white, TextAlignmentOptions.Right);
        Place(padLabel.rectTransform, new Vector2(-330, RowY(PadRow)), new Vector2(220, 60));
        padValue = Text(panel, "", 34, Color.white, TextAlignmentOptions.Center);
        Place(padValue.rectTransform, new Vector2(10, RowY(PadRow)), new Vector2(420, 56));
        padValue.raycastTarget = true; // clique do mouse alterna
        Button padButton = padValue.gameObject.AddComponent<Button>();
        padButton.transition = Selectable.Transition.None;
        padButton.navigation = new Navigation { mode = Navigation.Mode.None };
        padButton.onClick.AddListener(TogglePad);
        Refresh();
    }

    private static float RowY(int i) => 135 - i * 66;

    private int padToggledFrame = -1;

    private void TogglePad()
    {
        // O Confirmar do UIInputReader e o Submit do EventSystem podem chegar no mesmo quadro
        if (padToggledFrame == Time.frameCount) return;
        padToggledFrame = Time.frameCount;
        row = PadRow;
        GamepadSupport.ToggleLayout();
        Refresh();
    }

    private void OnEnable()
    {
        row = 0;
        if (sliders[0] != null)
            for (int i = 0; i < sliders.Length; i++) sliders[i].SetValueWithoutNotify(Get(Channels[i].parameter));
        Subscribe(true);
        Refresh();
    }

    private void OnDisable()
    {
        Subscribe(false);
        PlayerPrefs.Save();
    }

    private void Subscribe(bool on)
    {
        UIInputReader input = pause != null ? pause.input : null;
        if (input == null || subscribed == on) return;
        subscribed = on;
        if (on)
        {
            input.UpEvent += OnUp;
            input.DownEvent += OnDown;
            input.LeftEvent += OnLeft;
            input.RightEvent += OnRight;
            input.ConfirmEvent += OnConfirm;
        }
        else
        {
            input.UpEvent -= OnUp;
            input.DownEvent -= OnDown;
            input.LeftEvent -= OnLeft;
            input.RightEvent -= OnRight;
            input.ConfirmEvent -= OnConfirm;
        }
    }

    // Linhas 0..3 = volumes, 4 = controle, 5 = Voltar
    private void OnUp() { row = Mathf.Max(0, row - 1); Refresh(); }
    private void OnDown() { row = Mathf.Min(BackRow, row + 1); Refresh(); }
    private void OnLeft() => Step(-0.1f);
    private void OnRight() => Step(0.1f);

    private void Step(float delta)
    {
        if (row == PadRow) { TogglePad(); return; }
        if (row >= Channels.Length) return;
        Slider s = sliders[row];
        s.value = Mathf.Clamp(Mathf.Round((s.value + delta) * 10f) / 10f, 0f, 1f);
    }

    private void OnConfirm()
    {
        if (row == PadRow) TogglePad();
        else if (row == BackRow && backButton != null) backButton.onClick.Invoke();
    }

    private void Refresh()
    {
        for (int i = 0; i < Channels.Length; i++)
        {
            if (sliders[i] == null) continue;
            bool on = i == row;
            labels[i].color = on ? Highlight : Color.white;
            values[i].text = Mathf.RoundToInt(sliders[i].value * 100f) + "%";
            values[i].color = on ? Highlight : Color.white;
            sliders[i].fillRect.GetComponent<Image>().color = on ? Highlight : new Color(0.75f, 0.75f, 0.8f);
        }
        if (padLabel != null)
        {
            padValue.text = "<  " + GamepadSupport.LayoutName + "  >";
            padLabel.color = padValue.color = row == PadRow ? Highlight : Color.white;
        }
        if (backText != null) backText.color = row == BackRow ? Highlight : Color.white;
    }

    // ------------------------------------------------------------------ construção

    private Slider BuildSlider(RectTransform parent, Vector2 position)
    {
        GameObject root = new GameObject("Volume", typeof(RectTransform));
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        Place(rt, position, new Vector2(420, 30));

        Image border = root.AddComponent<Image>(); // moldura branca (estilo pixel)
        border.color = Color.white;

        RectTransform track = Child(rt, "Trilho", new Vector2(4, 4), new Vector2(-4, -4));
        track.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.06f, 0.14f);

        RectTransform fillArea = Child(rt, "Area", new Vector2(6, 6), new Vector2(-6, -6));
        RectTransform fill = Child(fillArea, "Preenchimento", Vector2.zero, Vector2.zero);
        fill.gameObject.AddComponent<Image>().color = Highlight;

        RectTransform handleArea = Child(rt, "AreaAlca", new Vector2(8, 0), new Vector2(-8, 0));
        RectTransform handle = Child(handleArea, "Alca", Vector2.zero, Vector2.zero);
        handle.anchorMin = new Vector2(0, 0);
        handle.anchorMax = new Vector2(0, 1);
        handle.sizeDelta = new Vector2(16, 14);
        handle.gameObject.AddComponent<Image>().color = Color.white;

        Slider slider = root.AddComponent<MouseOnlySlider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0.0001f;
        slider.maxValue = 1f;
        slider.navigation = new Navigation { mode = Navigation.Mode.None }; // a navegação é feita aqui
        return slider;
    }

    private static RectTransform Child(RectTransform parent, string name, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        return rt;
    }

    private static TextMeshProUGUI Text(RectTransform parent, string text, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject("Texto", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.font = GameFont.Asset;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        return t;
    }

    private static void Place(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }
}

/// <summary>
/// Barra que só responde ao mouse. O teclado/controle é tratado pelo VolumeOptions; sem isto o
/// EventSystem também mexia na barra selecionada com as setas (mudava o volume errado).
/// </summary>
public class MouseOnlySlider : Slider
{
    public override void OnMove(UnityEngine.EventSystems.AxisEventData eventData) { }
}
