using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Conta os inimigos derrotados para as quests e aplica o efeito da Coroa de Favos.
/// </summary>
public static class QuestTracker
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        EnemyLife.OnEnemyKilled -= OnEnemyKilled;
        EnemyLife.OnEnemyKilled += OnEnemyKilled;
    }

    // Os nomes dos objetos nas cenas nem sempre batem com o prefab (ex.: gárgulas chamadas
    // "GreenSlime Variant" no Campus Leste), então as gosmas contam só na Caverna dos Slimes.
    private static bool IsSlimeCave => SceneManager.GetActiveScene().name == nameof(Loader.Scene.SlimeCave);

    private static void OnEnemyKilled(EnemyLife enemy)
    {
        if (enemy is Dummy) return;

        ProgressData d = GameProgress.Data;
        bool changed = false;

        // Laura: um dos slimes da Caverna dos Slimes engoliu o pão de queijo
        if (d.lauraQuest == QuestState.Active && IsSlimeCave)
        {
            d.lauraSlimeKills++;
            changed = true;
            if (d.lauraSlimeKills >= GameProgress.LauraSlimesNeeded)
            {
                d.lauraQuest = QuestState.ReadyToTurnIn;
                GameUI.Instance.ShowMessage("Um slime deixou cair algo...", 2f);
                KeyItems.Grant(KeyItem.CandyBag);
            }
        }

        // Ronalda (opcional): 15 gosmas
        if (d.ronaldaQuest == QuestState.Active && IsSlimeCave)
        {
            d.ronaldaSlimeKills++;
            changed = true;
            if (d.ronaldaSlimeKills < GameProgress.RonaldaSlimesNeeded)
                GameUI.Instance.ShowMessage($"Gosmas para a Ronalda: {d.ronaldaSlimeKills}/{GameProgress.RonaldaSlimesNeeded}", 1.2f);
            if (d.ronaldaSlimeKills >= GameProgress.RonaldaSlimesNeeded)
            {
                d.ronaldaQuest = QuestState.ReadyToTurnIn;
                GameUI.Instance.ShowMessage("Você juntou 15 gosmas! Leve para a Ronalda.");
            }
        }

        if (changed) GameProgress.Save();

        // Coroa de Favos: recupera vida a cada inimigo derrotado
        if (d.hasHoneyCrown)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
            if (life != null) life.Heal(1);
        }
    }
}
