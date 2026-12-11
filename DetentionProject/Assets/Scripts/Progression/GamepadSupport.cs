using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Suporte ampliado a controle (criado automaticamente):
/// - detecta se o jogador está usando controle ou mouse/teclado (para mira e dicas na tela);
/// - esconde o cursor quando o controle está em uso;
/// - troca o StandaloneInputModule antigo pelo InputSystemUIInputModule (navegação com analógico/D-pad);
/// - seleciona automaticamente um botão nos menus, para o controle conseguir navegar;
/// - nomes dos botões no layout Xbox ou PlayStation (opções);
/// - botão B / Esc nos menus aciona o botão "Back" do painel aberto.
/// </summary>
public class GamepadSupport : MonoBehaviour
{
    public static bool UsingGamepad { get; private set; }
    public static event System.Action OnDeviceChanged;

    private static readonly HashSet<string> MenuScenes = new HashSet<string>
    {
        nameof(Loader.Scene.MainMenu),
        nameof(Loader.Scene.PlayerSelection),
    };

    private const float StickDeadzone = 0.3f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        GameObject go = new GameObject("[GamepadSupport]");
        DontDestroyOnLoad(go);
        go.AddComponent<GamepadSupport>();
    }

    private void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UpgradeInputModules();
    }

    /// <summary>
    /// As cenas antigas usam o StandaloneInputModule (Input Manager antigo), que não
    /// lê bem o D-pad. O módulo do Input System navega com teclado, D-pad e analógico.
    /// </summary>
    private static void UpgradeInputModules()
    {
        foreach (EventSystem es in FindObjectsOfType<EventSystem>())
        {
            StandaloneInputModule old = es.GetComponent<StandaloneInputModule>();
            if (old == null || es.GetComponent<InputSystemUIInputModule>() != null) continue;
            DestroyImmediate(old);
            InputSystemUIInputModule module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }
    }

    private void Update()
    {
        DetectDevice();

        if (UsingGamepad || Keyboard.current != null && AnyNavKey())
            AutoSelectInMenus();

        if (CancelPressed() && IsMenuContext())
            PressBackButton();
    }

    #region device detection
    private void DetectDevice()
    {
        bool gamepadUsed = false;
        Gamepad g = Gamepad.current;
        if (g != null)
        {
            gamepadUsed = g.leftStick.ReadValue().magnitude > StickDeadzone ||
                          g.rightStick.ReadValue().magnitude > StickDeadzone ||
                          g.dpad.ReadValue() != Vector2.zero ||
                          g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame ||
                          g.buttonWest.wasPressedThisFrame || g.buttonNorth.wasPressedThisFrame ||
                          g.startButton.wasPressedThisFrame || g.leftShoulder.wasPressedThisFrame ||
                          g.rightShoulder.wasPressedThisFrame || g.rightTrigger.wasPressedThisFrame ||
                          g.leftStickButton.wasPressedThisFrame || g.selectButton.wasPressedThisFrame;
        }

        bool mouseKeyboardUsed = false;
        Mouse m = Mouse.current;
        if (m != null)
            mouseKeyboardUsed = m.delta.ReadValue().sqrMagnitude > 4f || m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame;
        Keyboard k = Keyboard.current;
        if (k != null && k.anyKey.wasPressedThisFrame) mouseKeyboardUsed = true;

        if (gamepadUsed && !UsingGamepad) SetUsingGamepad(true);
        else if (mouseKeyboardUsed && !gamepadUsed && UsingGamepad) SetUsingGamepad(false);
    }

    private static void SetUsingGamepad(bool value)
    {
        UsingGamepad = value;
        Cursor.visible = !value;
        OnDeviceChanged?.Invoke();
    }

    private static bool AnyNavKey()
    {
        Keyboard k = Keyboard.current;
        return k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame ||
               k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame;
    }

    private static bool CancelPressed()
    {
        Gamepad g = Gamepad.current;
        if (g != null && g.buttonEast.wasPressedThisFrame) return true;
        Keyboard k = Keyboard.current;
        return k != null && k.escapeKey.wasPressedThisFrame && MenuScenes.Contains(SceneManager.GetActiveScene().name);
    }
    #endregion

    #region menus
    /// <summary>Menus = cenas de menu ou jogo pausado (menu de pausa/opções aberto).</summary>
    private static bool IsMenuContext()
    {
        return MenuScenes.Contains(SceneManager.GetActiveScene().name) || Time.timeScale == 0f;
    }

    private static void AutoSelectInMenus()
    {
        if (!IsMenuContext()) return;
        EventSystem es = EventSystem.current;
        if (es == null) return;

        GameObject selected = es.currentSelectedGameObject;
        Button back = FindActiveBackButton();

        // Um painel (Créditos/Configurações) abriu por cima: leva a seleção para dentro dele.
        if (back != null && (selected == null || !selected.transform.IsChildOf(back.transform.parent)))
        {
            Select(es, FirstSelectable(back.transform.parent) ?? back);
            return;
        }

        if (selected != null && selected.activeInHierarchy)
        {
            Selectable s = selected.GetComponent<Selectable>();
            if (s != null && s.IsInteractable()) return;
        }

        Selectable first = FirstSelectable(null);
        if (first != null) Select(es, first);
    }

    private static void Select(EventSystem es, Selectable s)
    {
        if (s == null) return;
        es.SetSelectedGameObject(s.gameObject);
        s.Select();
    }

    private static bool IsUsable(Selectable s)
    {
        if (s == null || !s.isActiveAndEnabled || !s.IsInteractable()) return false;
        // Barras de vida/stamina do HUD são Sliders: não devem ser selecionadas.
        if (s.GetComponentInParent<HealthBar>() != null || s.GetComponentInParent<StaminaBar>() != null) return false;
        if (s.GetComponent<HealthBar>() != null || s.GetComponent<StaminaBar>() != null) return false;
        return true;
    }

    /// <summary>Primeiro botão de cima para baixo (e da esquerda para a direita).</summary>
    private static Selectable FirstSelectable(Transform root)
    {
        Selectable best = null;
        Vector3 bestPos = Vector3.zero;
        foreach (Selectable s in Selectable.allSelectablesArray)
        {
            if (!IsUsable(s)) continue;
            if (root != null && !s.transform.IsChildOf(root)) continue;
            if (IsBackButton(s) && root == null) continue;

            Vector3 p = s.transform.position;
            if (best == null || p.y > bestPos.y + 1f || (Mathf.Abs(p.y - bestPos.y) <= 1f && p.x < bestPos.x))
            {
                best = s;
                bestPos = p;
            }
        }
        return best;
    }

    private static bool IsBackButton(Selectable s)
    {
        string n = s.name.ToLower();
        return s is Button && (n.Contains("back") || n.Contains("voltar") || n.Contains("close") || n.Contains("fechar"));
    }

    private static Button FindActiveBackButton()
    {
        foreach (Selectable s in Selectable.allSelectablesArray)
        {
            if (IsUsable(s) && IsBackButton(s)) return (Button)s;
        }
        return null;
    }

    private static void PressBackButton()
    {
        Button back = FindActiveBackButton();
        if (back != null) back.onClick.Invoke();
    }
    #endregion

    #region aim
    /// <summary>
    /// Direção de mira a partir de uma posição no mundo:
    /// controle -> analógico direito (ou a última direção de movimento); mouse -> cursor.
    /// </summary>
    public static Vector2 GetAimDirection(Vector3 fromWorld, Vector2 fallbackDirection)
    {
        if (UsingGamepad && Gamepad.current != null)
        {
            Vector2 stick = Gamepad.current.rightStick.ReadValue();
            if (stick.magnitude > StickDeadzone) return stick.normalized;
            Vector2 move = Gamepad.current.leftStick.ReadValue();
            if (move.magnitude > StickDeadzone) return move.normalized;
            return fallbackDirection == Vector2.zero ? Vector2.right : fallbackDirection.normalized;
        }

        Camera cam = Camera.main;
        if (cam == null || Mouse.current == null) return fallbackDirection == Vector2.zero ? Vector2.right : fallbackDirection.normalized;

        Vector3 mouse = cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Vector2 dir = mouse - fromWorld;
        return dir.sqrMagnitude < 0.0001f ? Vector2.right : dir.normalized;
    }
    #endregion

    #region prompts
    /// <summary>Texto do botão conforme o dispositivo em uso (para dicas na tela).</summary>
    public static string Prompt(string keyboard, string gamepad) => UsingGamepad ? gamepad : keyboard;

    public static string InteractKey => Prompt("E", West);
    public static string ContinueKey => Prompt("E / Espaço", South);
    public static string UseItemKey => Prompt("F", North);

    // Nomes dos botões no layout escolhido nas opções (os botões são os mesmos, só o nome muda)
    private const string LayoutPref = "PadLayout";

    public static bool PlayStation => PlayerPrefs.GetInt(LayoutPref, 0) == 1;
    public static string LayoutName => PlayStation ? "PlayStation" : "Xbox";

    public static void ToggleLayout()
    {
        PlayerPrefs.SetInt(LayoutPref, PlayStation ? 0 : 1);
        PlayerPrefs.Save();
        OnDeviceChanged?.Invoke();
    }

    public static string South => PlayStation ? "X" : "A";
    public static string East => PlayStation ? "Círculo" : "B";
    public static string West => PlayStation ? "Quadrado" : "X";
    public static string North => PlayStation ? "Triângulo" : "Y";
    public static string LeftShoulder => PlayStation ? "L1" : "LB";
    public static string RightShoulder => PlayStation ? "R1" : "RB";
    public static string RightTrigger => PlayStation ? "R2" : "RT";
    public const string LeftStick = "L3";
    public static string StartButton => PlayStation ? "Options" : "Start";
    public static string SelectButton => PlayStation ? "Share" : "Select";
    #endregion
}
