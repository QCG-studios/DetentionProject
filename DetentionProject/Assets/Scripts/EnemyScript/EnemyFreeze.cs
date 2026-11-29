using UnityEngine;

/// <summary>
/// Inimigos comuns (e os tiros deles) ficam congelados enquanto o player conversa com um NPC, vê a
/// cutscene de um item, um tutorial, descansa na cafeteira ou durante o cut-in: nessas horas ele não pode se defender.
/// </summary>
public static class EnemyFreeze
{
    private static int frame = -1;
    private static bool active;

    public static bool Active
    {
        get
        {
            if (frame == Time.frameCount) return active;
            frame = Time.frameCount;
            active = GameUI.IsTalkingOrCutscene || NPCDialogue.AnyInConversation || Cafeteria.IsResting || CutIn.IsPlaying;
            return active;
        }
    }
}
