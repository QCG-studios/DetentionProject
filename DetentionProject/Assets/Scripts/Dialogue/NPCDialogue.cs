using DialogueGraph.Runtime;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Windows;

public class NPCDialogue : MonoBehaviour {
    public RuntimeDialogueGraph DialogueSystem;
    public LineController LineController;

    [Header("UI References")]
    public GameObject SecondaryScreen;
    public GameObject PlayerContainer;
    public GameObject NpcContainer;
    public TMP_Text PlayerText;
    public TMP_Text NpcText;
    public TMP_Text NpcName;

    [Header("InputReader")]
    public UIInputReader input;
    public PlayerInputReader playerInput;

    public bool isInConversation = false;

    private static NPCDialogue current;
    /// <summary>Alguma conversa do sistema original aberta agora (congela os inimigos).</summary>
    public static bool AnyInConversation => current != null && current.isInConversation && current.isActiveAndEnabled;
    protected bool showingSecondaryScreen;
    protected bool showPlayer;
    protected bool isPlayerChoosing;
    protected bool shouldShowText;
    protected bool showingText;
    protected string textToShow;
    private int shownFrame;

    protected void OnEnable()
    {
        input.SkipDialogueEvent += OnSkipDialogue;
    }
    protected void OnDisable() 
    {
        input.SkipDialogueEvent -= OnSkipDialogue;
    }

    private int skipFrame = -1;
    protected void OnSkipDialogue() {
        Skip();
    }

    /// <summary>Avança uma vez por frame (a tecla chega pelo UIInputReader e pela leitura direta).</summary>
    private void Skip() {
        if (skipFrame == Time.frameCount) return;
        skipFrame = Time.frameCount;
        if (showingText)
        {
            if (Typewriter.Finish(showPlayer ? PlayerText : NpcText)) return; // primeiro completa a fala, depois avança
            showingText = false;
            (showPlayer ? PlayerContainer : NpcContainer).SetActive(false);
            (showPlayer ? PlayerText : NpcText).gameObject.SetActive(false);
        }  
    }

    /// <summary>
    /// Algumas instâncias de NPC não têm as referências da UI ligadas (ou foram criadas em
    /// tempo de execução). Busca os objetos de mesmo nome no #Canvas da cena.
    /// </summary>
    private void ResolveUiReferences()
    {
        // Usa sempre o leitor de input do próprio player (alguns NPCs apontavam para outro asset)
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        if (life != null && life.input != null) playerInput = life.input;
        // Referências que apontam para prefabs (assets) em vez de objetos da cena não funcionam:
        // ativar/desativar um asset dá NullReferenceException. Descarta e busca as da cena.
        if (!InScene(LineController)) LineController = null;
        if (!InScene(PlayerContainer)) PlayerContainer = null;
        if (!InScene(NpcContainer)) NpcContainer = null;
        if (!InScene(PlayerText)) PlayerText = null;
        if (!InScene(NpcText)) NpcText = null;
        if (!InScene(NpcName)) NpcName = null;

        if (PlayerContainer != null && NpcContainer != null && PlayerText != null && NpcText != null && NpcName != null && LineController != null)
        {
            if (LineController.Input == null) LineController.Input = input;
            return;
        }
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (PlayerContainer == null && t.name == "PlayerContainer") PlayerContainer = t.gameObject;
                else if (NpcContainer == null && t.name == "NpcContainer") NpcContainer = t.gameObject;
                else if (PlayerText == null && t.name == "PlayerText") PlayerText = t.GetComponent<TMP_Text>();
                else if (NpcText == null && t.name == "NpcText") NpcText = t.GetComponent<TMP_Text>();
                if (LineController == null) LineController = t.GetComponent<LineController>();
            }
        }
        if (LineController != null && LineController.Input == null) LineController.Input = input;
        if (NpcName == null && NpcContainer != null)
        {
            Transform n = NpcContainer.transform.Find("Name");
            if (n != null) NpcName = n.GetComponent<TMP_Text>();
        }
    }

    /// <summary>Nome do NPC quando o diálogo não define um ator (ex.: "Marcelo Variant" -> "Marcelo").</summary>
    private string FallbackNpcName()
    {
        // Sobe até a raiz da instância do NPC (ex.: "Marcelo Variant"), sem passar de grupos como "#NPCs"
        Transform t = transform;
        while (t.parent != null && !t.parent.name.StartsWith("#") && !t.name.Contains("Variant")) t = t.parent;
        return NpcNameLabel.DisplayName(t.name);
    }

    public void StartConversation() {
        ResolveUiReferences();
        if (NpcName != null) NpcName.text = FallbackNpcName();
        if (!isInConversation) { 
            DialogueSystem.ResetConversation();
            shownFrame = Time.frameCount;
            isInConversation = true;
            current = this;
            (showPlayer ? PlayerContainer : NpcContainer).SetActive(true);
            if (playerInput != null) playerInput.DisablePlayerAction();
        }
    }

    protected void Update() {

        #region comments1
        //if (showingSecondaryScreen) {
        //    if (Input.GetKeyDown(KeyCode.Escape)) {
        //        showingSecondaryScreen = false;
        //        SecondaryScreen.SetActive(false);
        //    }
        //    return;
        //}
        #endregion

        if (!isInConversation || isPlayerChoosing) return;
        if (shouldShowText) {
            if (playerInput != null) playerInput.DisablePlayerAction();
            (showPlayer ? PlayerContainer : NpcContainer).SetActive(true);
            (showPlayer ? PlayerText : NpcText).gameObject.SetActive(true);
            Typewriter.Play(showPlayer ? PlayerText : NpcText, textToShow, showPlayer || NpcName == null ? "" : NpcName.text);
            shownFrame = Time.frameCount;
            showingText = true;
            shouldShowText = false;
        }
        // Mesmas teclas das conversas de missão
        if (showingText && Time.frameCount > shownFrame + 1 && GameUI.ConfirmPressedThisFrame()) Skip();
        if (!showingText) {
            // O grafo de alguns NPCs termina num estado que faz o runtime do DialogueGraph
            // lançar exceção; antes isso deixava a conversa presa e os controles do player
            // desligados. Agora a conversa é encerrada normalmente.
            try
            {
                ProgressConversation();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"Diálogo de {transform.root.name} terminou com erro do DialogueGraph: {e}");
                EndConversation();
            }
        }
    }

    private void EndConversation()
    {
        isInConversation = false;
        showingSecondaryScreen = false;
        showPlayer = false;
        isPlayerChoosing = false;
        shouldShowText = false;
        showingText = false;

        // Cada passo protegido: o importante é os controles do player voltarem
        Safe("LineController", () => { if (LineController != null) LineController.gameObject.SetActive(false); });
        Safe("PlayerContainer", () => { if (PlayerContainer != null) PlayerContainer.SetActive(false); });
        Safe("NpcContainer", () => { if (NpcContainer != null) NpcContainer.SetActive(false); });
        Safe("PlayerInput", () =>
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
            PlayerInputReader reader = life != null && life.input != null ? life.input : playerInput;
            if (reader != null) reader.EnablePlayerAction();
        });
    }

    private static bool InScene(Object o)
    {
        if (o == null) return false;
        GameObject go = o is GameObject g ? g : o is Component c ? c.gameObject : null;
        return go != null && go.scene.IsValid();
    }

    private void Safe(string step, System.Action action)
    {
        try { action(); }
        catch (System.Exception e) { Debug.LogWarning($"NPCDialogue.EndConversation ({step}): {e}"); }
    }

    private void ProgressConversation()
    {
        {
            if (DialogueSystem == null || DialogueSystem.IsConversationDone())
            {
                EndConversation();
                return;
            }

            bool isNpc = DialogueSystem.IsCurrentNpc();
            if (isNpc)
            {
                ActorData currentActor = DialogueSystem.GetCurrentActor();
                showPlayer = false;
                shouldShowText = true;
                textToShow = DialogueSystem.ProgressNpc();
                if (currentActor != null && NpcName != null && !string.IsNullOrEmpty(currentActor.Name))
                {
                    NpcName.text = NpcNameLabel.DisplayName(currentActor.Name); // ex.: "Otto" no diálogo -> Otton
                }
            }
            else
            {
                var currentLines = DialogueSystem.GetCurrentLines();
                if (LineController == null || currentLines == null || currentLines.Count == 0)
                {
                    // Sem como escolher fala: segue com a primeira opção
                    PlayerSelect(0);
                    return;
                }
                try
                {
                    isPlayerChoosing = true;
                    PlayerContainer.SetActive(true);
                    LineController.Owner = this;
                    LineController.gameObject.SetActive(true);
                    LineController.Initialize(currentLines);
                }
                catch (System.Exception e)
                {
                    // Sem a lista de respostas funcionando, segue com a primeira opção
                    Debug.LogWarning($"Escolha de fala indisponível ({transform.root.name}): {e.Message}");
                    isPlayerChoosing = false;
                    PlayerSelect(0);
                }
            }
        }
    }

    public void PlayerSelect(int index) {
        if (LineController != null) LineController.gameObject.SetActive(false);
        textToShow = DialogueSystem.ProgressSelf(index);
        isPlayerChoosing = false;
        shouldShowText = true;
        showPlayer = true;
    }
    #region comments2

    //public void PlayGame(string node, int lineIndex) {
    //    showingSecondaryScreen = true;
    //    SecondaryScreen.SetActive(true);

    //    NpcContainer.SetActive(false);
    //    PlayerContainer.gameObject.SetActive(false);
    //    showingText = false;
    //    PlayerText.gameObject.SetActive(false);
    //    NpcText.gameObject.SetActive(false);
    //}

    //public void OpenShop(string node, int lineIndex) {
    //    showingSecondaryScreen = true;
    //    SecondaryScreen.SetActive(true);

    //    NpcContainer.SetActive(false);
    //    PlayerContainer.gameObject.SetActive(false);
    //    showingText = false;
    //    PlayerText.gameObject.SetActive(false);
    //    NpcText.gameObject.SetActive(false);
    //}
    #endregion
}