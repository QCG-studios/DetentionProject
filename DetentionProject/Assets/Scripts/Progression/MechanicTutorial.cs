using System.Collections;
using UnityEngine;

public enum Mechanic
{
    Attack,
    Coffee,
    Fireball,
    PushRocks,
    Orbs
}

/// <summary>
/// Mini cutscene de tutorial ao ganhar uma mecânica: barras de cinema, ícone da tecla,
/// texto curto e o personagem demonstrando a ação. Fecha com E / Espaço / A.
/// </summary>
public static class MechanicTutorial
{
    public static Mechanic? ForItem(KeyItem item)
    {
        switch (item)
        {
            case KeyItem.Sword: return Mechanic.Attack;
            case KeyItem.Coffee: return Mechanic.Coffee;
            case KeyItem.Amulet: return Mechanic.Fireball;
            case KeyItem.GolemCore: return Mechanic.PushRocks;
        }
        return null;
    }

    /// <summary>Roda o tutorial sozinho (ex.: depois de pegar a espada).</summary>
    public static void Play(Mechanic mechanic)
    {
        GameUI.Instance.StartCoroutine(RunStandalone(mechanic));
    }

    private static IEnumerator RunStandalone(Mechanic mechanic)
    {
        PlayerInputReader input = FindInput();
        if (input != null) input.DisablePlayerAction();
        yield return Run(mechanic);
        if (input != null) input.EnablePlayerAction();
    }

    public static IEnumerator Run(Mechanic mechanic)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerInputReader input = FindInput();
        if (input != null) input.DisablePlayerAction();

        ProgressionAssets a = ProgressionAssets.Instance;
        Sprite key = null;
        string gamepad = "", title = "", text = "";
        switch (mechanic)
        {
            case Mechanic.Attack:
                key = a != null ? a.keyAttack : null; gamepad = GamepadSupport.RightShoulder; title = "Atacar";
                text = GamepadSupport.Prompt("Clique para golpear na direção do mouse.", $"Aperte {GamepadSupport.RightShoulder} para golpear; mire com o analógico direito.") +
                       "\nO golpe avança um pouco e gruda no inimigo mais próximo.";
                break;
            case Mechanic.Coffee:
                key = a != null ? a.keyUseItem : null; gamepad = GamepadSupport.North; title = "Beber café";
                text = "Recupera vida aos poucos. Enquanto bebe você fica mais lento e não ataca.\nAs cargas voltam ao descansar numa cafeteira.";
                break;
            case Mechanic.Fireball:
                key = a != null ? a.keyUltimate : null; gamepad = GamepadSupport.RightTrigger; title = "Bola de fogo";
                text = "Lança uma bola de fogo na direção da mira.\nDepois de usar, espere o ícone do foguinho no HUD encher de novo.";
                break;
            case Mechanic.Orbs:
                key = a != null ? a.keyOrb : null; gamepad = GamepadSupport.LeftStick; title = "Orbe azul";
                text = "Solta uma explosão em volta de você que afasta os inimigos e apaga os tiros deles (não causa dano).\nOs orbes do HUD só recarregam ao descansar numa cafeteira.";
                break;
            case Mechanic.PushRocks:
                key = a != null ? a.keyInteract : null; gamepad = GamepadSupport.West; title = "Empurrar pedras";
                text = "Com o Núcleo do Golem, chegue perto das pedras que bloqueiam o caminho e interaja para empurrá-las.";
                break;
        }

        GameUI.Instance.SetLetterbox(true);
        GameUI.Instance.ShowTutorial(GamepadSupport.UsingGamepad ? null : key, GamepadSupport.UsingGamepad ? gamepad : "", title, text);
        yield return new WaitForSeconds(0.7f);

        // Demonstração pelo próprio personagem
        if (player != null)
        {
            switch (mechanic)
            {
                case Mechanic.Attack:
                    Sword sword = player.GetComponentInChildren<Sword>(true);
                    for (int i = 0; i < 2 && sword != null && sword.isActiveAndEnabled; i++)
                    {
                        sword.DemoAttack();
                        yield return new WaitForSeconds(0.45f);
                    }
                    break;
                case Mechanic.Coffee:
                    PlayerItems items = player.GetComponent<PlayerItems>();
                    if (items != null) yield return items.DemoDrink();
                    break;
                case Mechanic.Orbs:
                    PlayerOrbs orbs = player.GetComponent<PlayerOrbs>();
                    if (orbs != null) orbs.DemoBlast();
                    break;
                case Mechanic.Fireball:
                    PlayerUltimate ult = player.GetComponentInChildren<PlayerUltimate>();
                    PlayerMovement mv = player.GetComponent<PlayerMovement>();
                    if (ult != null) ult.DemoCast(mv != null && mv.LastDirection != Vector2.zero ? mv.LastDirection : Vector2.right);
                    break;
            }
        }

        // Espera o jogador confirmar
        yield return new WaitForSecondsRealtime(0.6f);
        while (!GameUI.ConfirmPressedThisFrame()) yield return null;

        GameUI.Instance.HideTutorial();
        GameUI.Instance.SetLetterbox(false);
        yield return new WaitForSeconds(0.3f);
    }

    private static PlayerInputReader FindInput()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        return life != null ? life.input : null;
    }
}
