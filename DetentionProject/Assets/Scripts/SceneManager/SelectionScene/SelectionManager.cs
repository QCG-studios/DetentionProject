using UnityEngine;
using UnityEngine.InputSystem;

public class SelectionsManager : MonoBehaviour
{
    public RectTransform imageRight;
    public RectTransform imageLeft;
    public CanvasGroup rightImageCanvasGroup;
    public CanvasGroup leftImageCanvasGroup;
    public float moveDistance = 200f;
    public float transitionSpeed = 5f; 
    public float fadeSpeed = 2f; 

    private Vector3 rightImageStartPos;
    private Vector3 leftImageStartPos;
    private Vector2 targetPositionRight;
    private Vector2 targetPositionLeft;

    void Start()
    {
        rightImageStartPos = imageRight.anchoredPosition;
        leftImageStartPos = imageLeft.anchoredPosition;

        targetPositionRight = rightImageStartPos;
        targetPositionLeft = leftImageStartPos;

        imageRight.anchoredPosition = Vector2.Lerp(imageRight.anchoredPosition, targetPositionRight, Time.deltaTime * transitionSpeed);
        imageLeft.anchoredPosition = Vector2.Lerp(imageLeft.anchoredPosition, targetPositionLeft, Time.deltaTime * transitionSpeed);
    }

    // -1 = André (metade esquerda), 1 = Sofia (metade direita), 0 = nenhum
    private int hoveredSide;

    void Update()
    {
        if (BackPressed())
        {
            enabled = false;
            Loader.Load(Loader.Scene.MainMenu);
            return;
        }

        UpdateHoveredSide();

        if (hoveredSide > 0)
        {
            targetPositionRight = new Vector2(leftImageStartPos.x - moveDistance, leftImageStartPos.y);
            targetPositionLeft = new Vector2(rightImageStartPos.x, rightImageStartPos.y);

            rightImageCanvasGroup.alpha = Mathf.Lerp(rightImageCanvasGroup.alpha, 0.2f, Time.deltaTime * fadeSpeed);
            leftImageCanvasGroup.alpha = Mathf.Lerp(leftImageCanvasGroup.alpha, 1f, Time.deltaTime * fadeSpeed);

            if (ConfirmPressed()) Choose("Sofia");
        }
        else if (hoveredSide < 0)
        {
            targetPositionLeft = new Vector2(rightImageStartPos.x + moveDistance, rightImageStartPos.y);
            targetPositionRight = new Vector2(leftImageStartPos.x, leftImageStartPos.y);

            rightImageCanvasGroup.alpha = Mathf.Lerp(rightImageCanvasGroup.alpha, 1f, Time.deltaTime * fadeSpeed);
            leftImageCanvasGroup.alpha = Mathf.Lerp(leftImageCanvasGroup.alpha, 0.2f, Time.deltaTime * fadeSpeed);

            if (ConfirmPressed()) Choose("Andre");
        }
        else
        {
            targetPositionLeft = new Vector2(rightImageStartPos.x + moveDistance, rightImageStartPos.y);
            targetPositionRight = new Vector2(leftImageStartPos.x - moveDistance, leftImageStartPos.y);

            rightImageCanvasGroup.alpha = Mathf.Lerp(rightImageCanvasGroup.alpha, 0.2f, Time.deltaTime * fadeSpeed);
            leftImageCanvasGroup.alpha = Mathf.Lerp(leftImageCanvasGroup.alpha, 0.2f, Time.deltaTime * fadeSpeed);
        }

        imageRight.anchoredPosition = Vector2.Lerp(imageRight.anchoredPosition, targetPositionRight, Time.deltaTime * transitionSpeed);
        imageLeft.anchoredPosition = Vector2.Lerp(imageLeft.anchoredPosition, targetPositionLeft, Time.deltaTime * transitionSpeed);

    }

    /// <summary>Mouse escolhe pela posição; controle/teclado escolhem com esquerda/direita.</summary>
    private void UpdateHoveredSide()
    {
        Gamepad g = Gamepad.current;
        Keyboard k = Keyboard.current;
        Mouse m = Mouse.current;

        float x = 0;
        if (g != null)
        {
            x += g.leftStick.ReadValue().x + g.dpad.ReadValue().x;
        }
        if (k != null)
        {
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) x -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) x += 1;
        }

        if (x < -0.5f) { hoveredSide = -1; return; }
        if (x > 0.5f) { hoveredSide = 1; return; }

        // O mouse só muda a escolha quando ele se mexe (para não brigar com o controle).
        if (m != null && (m.delta.ReadValue().sqrMagnitude > 1f || m.leftButton.wasPressedThisFrame))
        {
            Vector2 mousePos = m.position.ReadValue();
            if (mousePos.x > Screen.width / 2 + 100) hoveredSide = 1;
            else if (mousePos.x < Screen.width / 2 - 100) hoveredSide = -1;
            else hoveredSide = 0;
        }
    }

    private bool ConfirmPressed()
    {
        Mouse m = Mouse.current;
        if (m != null && m.leftButton.wasPressedThisFrame) return true;
        Keyboard k = Keyboard.current;
        if (k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame)) return true;
        Gamepad g = Gamepad.current;
        return g != null && (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame);
    }

    private static bool BackPressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && k.escapeKey.wasPressedThisFrame) return true;
        Gamepad g = Gamepad.current;
        return g != null && g.buttonEast.wasPressedThisFrame;
    }

    private void Choose(string playerName)
    {
        PlayerData player = new PlayerData(playerName, false);
        SaveManager.SavePlayerData(player);
        StartNewGame();
        Loader.Load(Loader.Scene.FirstFloor);
    }

    private bool started;

    // Jogo novo: zera chefes derrotados / itens e o estado de spawn.
    private void StartNewGame()
    {
        if (started) return;
        started = true;
        GameProgress.ResetProgress();
        ProgressionManager.ResetSession();
        enabled = false;
    }
}
