using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lista de opções no estilo novo, usada no menu do jogo (aba Opções) e nas Configurações do menu
/// principal: volumes (mesmos parâmetros do mixer e chaves do PlayerPrefs de sempre), nomes dos
/// botões do controle e tela cheia. Quem usa passa a navegação (cima/baixo/esquerda/direita).
/// </summary>
public class OptionsView
{
    private class Row
    {
        public string label;
        public string parameter;   // volume; null nas linhas de escolha
        public RectTransform root;
        public Image back;
        public RectTransform selection;
        public TextMeshProUGUI name, value;
        public RectTransform bar;
        public RectTransform choice;
        public TextMeshProUGUI choiceText;
        public string help;
    }

    // A troca de tela cheia só vale no quadro seguinte: guarda o que foi pedido
    private static bool? fullscreen;
    private static bool IsFullscreen => fullscreen ?? Screen.fullScreen;

    private readonly List<Row> rows = new List<Row>();
    private int selected;

    public int Count => rows.Count;
    public int Selected => selected;
    public string Help => selected >= 0 && selected < rows.Count ? rows[selected].help : "";

    /// <summary>Monta as linhas dentro de "parent", a partir de "top" (centro da 1ª linha), com a largura dada.</summary>
    public void Build(RectTransform parent, float top, float width, float rowHeight = 82f, float gap = 22f)
    {
        Add(parent, "Volume geral", "MasterVolume", "Volume de todos os sons do jogo.");
        Add(parent, "Música", "MusicVolume", "Volume das músicas de fundo.");
        Add(parent, "Efeitos", "SoundEffectsVolume", "Volume dos golpes, passos e avisos.");
        Add(parent, "Ambiente", "AmbianceVolume", "Volume da chuva, do vento e dos sons do lugar.");
        Add(parent, "Controle", null, "Nomes dos botões mostrados nos tutoriais: Xbox ou PlayStation.");
        Add(parent, "Tela cheia", null, "Jogar em tela cheia ou numa janela.");
        for (int i = 0; i < rows.Count; i++) Layout(rows[i], new Vector2(0, top - i * (rowHeight + gap)), new Vector2(width, rowHeight));
        Refresh();
    }

    private void Add(RectTransform parent, string label, string parameter, string help)
    {
        Row r = new Row { label = label, parameter = parameter, help = help };
        r.root = UiKit.Rect(label, parent);
        r.back = UiKit.Fill(UiKit.Stretch(UiKit.Rect("Fundo", r.root)), UiKit.Wood2);
        r.selection = UiKit.Stretch(UiKit.Rect("Selecao", r.root));
        UiKit.Outline(r.selection, Color.white);
        r.name = UiKit.Text(r.root, label, 34, UiKit.Cream, TextAlignmentOptions.Left);
        if (parameter != null)
        {
            UiKit.Bar(r.root, Vector2.zero, new Vector2(10, 22), out r.bar);
            r.value = UiKit.Text(r.root, "", 30, UiKit.Cream, TextAlignmentOptions.Right);
        }
        else
        {
            r.choice = UiKit.Rect("Escolha", r.root);
            UiKit.Fill(r.choice, UiKit.Orange);
            r.choiceText = UiKit.Text(r.choice, "", 32, UiKit.Wood);
            UiKit.Stretch(r.choiceText.rectTransform);
        }
        rows.Add(r);
    }

    private static void Layout(Row r, Vector2 pos, Vector2 size)
    {
        UiKit.Place(r.root, pos, size);
        float half = size.x / 2f;
        UiKit.Place(r.name.rectTransform, new Vector2(-half + 30 + 200, 0), new Vector2(400, size.y));
        float right = half - 30;
        if (r.bar != null)
        {
            RectTransform bar = r.bar.parent.parent as RectTransform; // Barra -> Trilho -> Valor
            UiKit.Place(bar, new Vector2(right - 110 - 210, 0), new Vector2(420, 24));
            UiKit.Place(r.value.rectTransform, new Vector2(right - 45, 0), new Vector2(90, size.y));
        }
        else
        {
            UiKit.Place(r.choice, new Vector2(right - 260, 0), new Vector2(520, size.y - 26));
        }
    }

    public void Move(int delta)
    {
        if (rows.Count == 0) return;
        selected = Mathf.Clamp(selected + delta, 0, rows.Count - 1);
        Refresh();
    }

    public void Select(int index)
    {
        selected = index < 0 ? -1 : Mathf.Clamp(index, 0, rows.Count - 1); // -1: nenhuma linha
        Refresh();
    }

    /// <summary>Esquerda/direita: volume em passos de 10%; nas escolhas, troca o valor.</summary>
    public void Change(int dir)
    {
        if (selected < 0) return;
        Row r = rows[selected];
        if (r.parameter != null)
        {
            float v = Mathf.Clamp(Mathf.Round((VolumeOptions.Get(r.parameter) + dir * 0.1f) * 10f) / 10f, 0f, 1f);
            VolumeOptions.Set(r.parameter, v);
            PlayerPrefs.Save();
        }
        else Toggle(r);
        Refresh();
    }

    /// <summary>Confirmar: nas escolhas, troca o valor.</summary>
    public void Confirm()
    {
        if (selected < 0) return;
        Row r = rows[selected];
        if (r.parameter == null) { Toggle(r); Refresh(); }
    }

    private static void Toggle(Row r)
    {
        if (r.label == "Controle") GamepadSupport.ToggleLayout();
        else if (r.label == "Tela cheia") { fullscreen = !IsFullscreen; Screen.fullScreen = fullscreen.Value; }
    }

    /// <summary>Mouse: passa por cima escolhe a linha; clicar na barra define o volume; clicar na escolha troca.</summary>
    public bool HandleMouse(Vector2 screen, bool click, bool moved)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            if (!RectTransformUtility.RectangleContainsScreenPoint(r.root, screen, null)) continue;
            if (moved || click) { selected = i; Refresh(); }
            if (click)
            {
                if (r.bar != null)
                {
                    RectTransform bar = r.bar.parent.parent as RectTransform;
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(bar, screen, null, out Vector2 local))
                    {
                        float v = Mathf.Clamp01((local.x + bar.rect.width / 2f) / bar.rect.width);
                        VolumeOptions.Set(r.parameter, Mathf.Round(v * 20f) / 20f);
                        PlayerPrefs.Save();
                    }
                }
                else Toggle(r);
                Refresh();
            }
            return true;
        }
        return false;
    }

    public void Refresh()
    {
        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            bool on = i == selected;
            r.back.color = on ? UiKit.Red : UiKit.Wood2;
            r.selection.gameObject.SetActive(on);
            r.name.color = on ? UiKit.Gold2 : UiKit.Cream;
            if (r.parameter != null)
            {
                float v = VolumeOptions.Get(r.parameter);
                UiKit.SetBar(r.bar, v);
                r.value.text = Mathf.RoundToInt(v * 100f) + "%";
            }
            else if (r.label == "Controle") r.choiceText.text = GamepadSupport.LayoutName;
            else if (r.label == "Tela cheia") r.choiceText.text = IsFullscreen ? "Sim" : "Não";
        }
    }
}
