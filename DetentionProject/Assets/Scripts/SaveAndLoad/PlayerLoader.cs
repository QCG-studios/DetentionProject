using UnityEngine;

public class PlayerLoader : MonoBehaviour
{
    public GameObject player;
    public GameObject playerHand;
    public Sprite sofiaHand;
    public Sprite andreHand;
    public GameObject activeWeapon;
    public GameEvent onPlayerIconChanged;
    public GameEvent onPlayerTextChanged;
    private PlayerData loadedPlayer;

    //private bool hasChangeIcon;
    //private bool hasChangeText;

    public RuntimeAnimatorController defaultAnimatorController;
    public RuntimeAnimatorController alternateAnimatorController;

    void Awake()
    {
        loadedPlayer = SaveManager.LoadPlayerData();
        if (loadedPlayer != null)
        {
            Animator playerAnimator = player.GetComponent<Animator>();
            // Sem espada o player não ataca: ela fica na sala do diretor (Progression/SwordPickup.cs).
            activeWeapon.SetActive(loadedPlayer.hasTakenSword);
            if (playerAnimator != null)
            {
                switch (loadedPlayer.playerName)
                {
                    case "Sofia":
                        //playerText.SetText("Sofia");
                        playerAnimator.runtimeAnimatorController = alternateAnimatorController;
                        playerHand.GetComponent<SpriteRenderer>().sprite = sofiaHand;
                        break;

                    case "Andre":
                        //playerText.SetText("Andre");
                        playerAnimator.runtimeAnimatorController = defaultAnimatorController;
                        playerHand.GetComponent<SpriteRenderer>().sprite = andreHand;
                        break;
                }
            }
        }
    }

    private void Update()
    {
        // Sem save (ex.: cena aberta direto no editor) não há nome para mostrar.
        if (loadedPlayer == null) return;

        onPlayerIconChanged.Raise(this, loadedPlayer.playerName);
        onPlayerTextChanged.Raise(this, loadedPlayer.playerName);

    }
}
