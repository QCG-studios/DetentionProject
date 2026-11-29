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
    // "GreenSlime Variant" no Campus Leste): o tipo vem do desenho (EnemyMovement.IsSlime/IsGargoyle).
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

        EnemyMovement kind = enemy.GetComponent<EnemyMovement>();

        // Ronalda (opcional): pedaços de gárgula
        if (d.ronaldaQuest == QuestState.Active && kind != null && kind.IsGargoyle)
        {
            d.ronaldaGargoyleKills++;
            changed = true;
            if (d.ronaldaGargoyleKills < GameProgress.RonaldaGargoylesNeeded)
                GameUI.Instance.ShowMessage($"Pedaços de gárgula: {d.ronaldaGargoyleKills}/{GameProgress.RonaldaGargoylesNeeded}", 1.2f);
            else
            {
                d.ronaldaQuest = QuestState.ReadyToTurnIn;
                GameUI.Instance.ShowMessage($"Você juntou {GameProgress.RonaldaGargoylesNeeded} pedaços de gárgula! Leve para a Ronalda.");
            }
        }

        // Otton (opcional): desafio dos slimes (qualquer slime conta)
        if (d.ottonQuest == QuestState.Active && kind != null && kind.IsSlime)
        {
            d.ottonSlimeKills++;
            changed = true;
            if (d.ottonSlimeKills < GameProgress.OttonSlimes)
                GameUI.Instance.ShowMessage($"Desafio do Otton: {d.ottonSlimeKills}/{GameProgress.OttonSlimes} slimes", 1.2f);
            else
            {
                d.ottonQuest = QuestState.ReadyToTurnIn;
                GameUI.Instance.ShowMessage("Desafio completo! Volte para o Otton, na Caverna.");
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
