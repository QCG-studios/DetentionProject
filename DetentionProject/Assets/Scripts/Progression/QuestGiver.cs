using System.Collections.Generic;
using UnityEngine;

public enum QuestNpc
{
    Alice,
    Laura,
    Ronalda
}

/// <summary>
/// Diálogo das quests. Quando o NPC tem algo a dizer sobre a quest, substitui
/// o diálogo do DialogueGraph (ver NPCInteraction.Interact).
/// Falas baseadas no documento do TCC (3.2.1).
/// </summary>
public class QuestGiver : MonoBehaviour
{
    public QuestNpc npc;

    /// <summary>Retorna true se o diálogo da quest foi mostrado.</summary>
    public bool TryHandleInteraction()
    {
        if (GameUI.Instance.IsDialogueOpen) return true;

        switch (npc)
        {
            case QuestNpc.Alice: return Alice();
            case QuestNpc.Laura: return Laura();
            case QuestNpc.Ronalda: return Ronalda();
        }
        return false;
    }

    private static string PlayerName
    {
        get
        {
            PlayerData p = SaveManager.LoadPlayerData();
            if (p == null) return "novato";
            return p.playerName == "Andre" ? "André" : p.playerName;
        }
    }

    private void Say(string speaker, List<string> lines, System.Action onFinished = null)
    {
        GameUI.Instance.ShowDialogue(speaker, lines, onFinished);
    }

    private bool Alice()
    {
        ProgressData d = GameProgress.Data;
        switch (d.aliceQuest)
        {
            case QuestState.NotStarted:
                Say("Alice", new List<string>
                {
                    "Ei! Você é aluno novo, né? Eu sou a Alice, do 3º ano.",
                    "Tem umas criaturas estranhas aparecendo no corredor desde ontem... e o Diretor sumiu.",
                    $"Que tal atacar aquelas coisinhas com essa espada? Derrote {GameProgress.AliceKillsNeeded} delas e te dou um negócio bem legal!",
                }, () =>
                {
                    d.aliceQuest = QuestState.Active;
                    d.aliceKills = 0;
                    GameProgress.Save();
                });
                return true;

            case QuestState.Active:
                Say("Alice", new List<string>
                {
                    $"Ainda faltam algumas! ({d.aliceKills}/{GameProgress.AliceKillsNeeded})",
                    GamepadSupport.Prompt("Clique para atacar, Espaço para esquivar e Shift para correr.", "RB ataca (mire com o analógico direito), B esquiva e A corre."),
                });
                return true;

            case QuestState.ReadyToTurnIn:
                Say("Alice", new List<string>
                {
                    "Você conseguiu! Boa!",
                    "Os portões para os campi estão liberados. A Laura estava no Campus Leste pedindo ajuda.",
                    "Dizem que um guardião antigo acordou na caverna de lá... e que a Floresta Rosa, no oeste, foi tomada por abelhas.",
                    "Toma cuidado lá fora!",
                }, () =>
                {
                    d.aliceQuest = QuestState.Done;
                    GameProgress.Save();
                });
                return true;

            default:
                Say("Alice", new List<string> { $"Como vai, {PlayerName}? " + GameProgress.CurrentObjective() + "." });
                return true;
        }
    }

    private bool Laura()
    {
        ProgressData d = GameProgress.Data;
        switch (d.lauraQuest)
        {
            case QuestState.NotStarted:
                Say("Laura", new List<string>
                {
                    "Oi... você pode recuperar meu saco de balas pra mim?",
                    "Eu fugi dos slimes na caverna aqui do leste e um deles engoliu o saco inteiro!",
                    "Ele deve estar na Caverna dos Slimes. Estou com medo de ir lá de novo...",
                }, () =>
                {
                    d.lauraQuest = QuestState.Active;
                    d.lauraSlimeKills = 0;
                    GameProgress.Save();
                });
                return true;

            case QuestState.Active:
                Say("Laura", new List<string> { "Encontrou? Tenta derrotar os slimes da Caverna dos Slimes, um deles está com ele!" });
                return true;

            case QuestState.ReadyToTurnIn:
                Say("Laura", new List<string>
                {
                    "Você encontrou? Obrigada!",
                    "Toma, leva meu copo de café. O santo suco dos estudantes!",
                    $"Aperte {GamepadSupport.UseItemKey} para beber e recuperar vida. Ele tem {GameProgress.CoffeeMaxCharges} cargas e enche de novo quando você volta para a escola.",
                    "Agora... o guardião da caverna fica no fundo dela. Boa sorte!",
                }, () =>
                {
                    d.lauraQuest = QuestState.Done;
                    d.hasCandyBag = false;
                    d.hasCoffee = true;
                    d.coffeeCharges = GameProgress.CoffeeMaxCharges;
                    GameProgress.Save();
                    GameUI.Instance.ShowMessage($"Você obteve: Caneca de Café ({GamepadSupport.UseItemKey} para curar)");
                });
                return true;

            default:
                Say("Laura", new List<string> { "Oi! Quer uma bala?" });
                return true;
        }
    }

    private bool Ronalda()
    {
        ProgressData d = GameProgress.Data;
        switch (d.ronaldaQuest)
        {
            case QuestState.NotStarted:
                Say("Ronalda", new List<string>
                {
                    "Ei cara... você pode me dar uma ajudinha?",
                    $"Eu precisava de umas {GameProgress.RonaldaSlimesNeeded} gosmas pra um experimento... Claro que pago bem!",
                    "É só derrotar os slimes da Caverna dos Slimes, dentro da caverna aqui do leste.",
                }, () =>
                {
                    d.ronaldaQuest = QuestState.Active;
                    d.ronaldaSlimeKills = 0;
                    GameProgress.Save();
                });
                return true;

            case QuestState.Active:
                Say("Ronalda", new List<string> { $"Anda logo, não tenho o dia todo. ({d.ronaldaSlimeKills}/{GameProgress.RonaldaSlimesNeeded} gosmas)" });
                return true;

            case QuestState.ReadyToTurnIn:
                Say("Ronalda", new List<string>
                {
                    "Valeu! Deixa eu misturar aqui...",
                    "Ei... que tipo de lixo você me deu? Isso deu completamente errado! Toma isso e some daqui!",
                }, () =>
                {
                    d.ronaldaQuest = QuestState.Done;
                    d.hasPudim = true;
                    GameProgress.Save();
                    GameUI.Instance.ShowMessage("Você obteve: Prato de Pudim (+20% de velocidade)");
                });
                return true;

            default:
                Say("Ronalda", new List<string> { "*Resmungos* ...estragou tudo..." });
                return true;
        }
    }
}
