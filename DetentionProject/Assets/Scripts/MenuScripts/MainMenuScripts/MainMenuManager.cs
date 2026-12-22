using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI; 

public class MainMenuManager : MonoBehaviour
{
    public static MainMenuManager instance;

    public GameObject continueButton;
    public Button continueButtonComponent; 

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else
        {
            Destroy(gameObject);
        }

        if (SaveManager.LoadPlayerData() == null)
        {
            ContinueButtonInactive();
        }
    }

    private void ContinueButtonInactive()
    {
        if (continueButton != null)
        {
            CanvasGroup canvasGroup = continueButton.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = continueButton.AddComponent<CanvasGroup>();
            }
            canvasGroup.alpha = 0.5f;
            canvasGroup.interactable = false; 
            canvasGroup.blocksRaycasts = false; 
        }
    }

    public void Continue()
    {
        // Volta para a última cafeteira em que descansou (Progression/ProgressionManager.cs)
        ProgressionManager.ContinueGame();
    }

    private float confirmUntil;

    public void newGame()
    {
        // Já existe um jogo salvo: pede para confirmar no próprio botão
        if (SaveManager.LoadPlayerData() != null && Time.unscaledTime > confirmUntil)
        {
            confirmUntil = Time.unscaledTime + 4f;
            GameObject selected = UnityEngine.EventSystems.EventSystem.current != null ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
            // Janela de confirmação do menu novo; sem ela, pergunta no próprio botão
            if (MainMenuSkin.Confirm(StartNewGame)) { confirmUntil = 0f; return; }
            TMPro.TMP_Text label = selected != null ? selected.GetComponentInChildren<TMPro.TMP_Text>() : null;
            if (label != null) { StartCoroutine(AskConfirmation(label)); return; }
        }
        StartNewGame();
    }

    private void StartNewGame()
    {
        GameAudio.Confirm();
        Loader.Load(Loader.Scene.PlayerSelection);
    }

    private IEnumerator AskConfirmation(TMPro.TMP_Text label)
    {
        GameAudio.Denied();
        string original = label.text;
        bool autoSize = label.enableAutoSizing;
        label.enableAutoSizing = true;
        label.fontSizeMax = label.fontSize;
        label.text = "Apagar o jogo salvo?";
        while (Time.unscaledTime < confirmUntil) yield return null;
        label.text = original;
        label.enableAutoSizing = autoSize;
    }

    public void ExitApplication()
    {
        Application.Quit();
    }
}
