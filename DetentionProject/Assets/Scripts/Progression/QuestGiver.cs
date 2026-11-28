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
        bool hasSword = GameProgress.HasSword;

        if (d.aliceQuest == QuestState.NotStarted)
        {
            // Tutorial: Alice apresenta a escola e os controles.
            Say("Alice", new List<string>
            {
                $"Ei! Você é o aluno novo, né? Eu sou a Alice, do 3º ano. Prazer, {PlayerName}!",
                "Deixa eu te mostrar a escola. " + GamepadSupport.Prompt(
                    "Use W A S D para andar e segure Shift para correr.",
                    "Use o analógico esquerdo para andar e segure A para correr."),
                "As portas do corredor levam para as salas. É só chegar perto e apertar " + GamepadSupport.InteractKey + " para entrar ou para conversar com alguém.",
                "Se precisar parar um pouco, aperte " + GamepadSupport.Prompt("Esc", "Start") + " para abrir o menu de pausa.",
                "Agora o mais estranho... o Diretor sumiu ontem à noite, e desde então tem uns barulhos esquisitos vindo da sala dele.",
                "Lá fora também está perigoso, tem umas criaturas rondando o campus. Melhor ninguém sair da escola por enquanto.",
                "A sala do diretor é a segunda porta da esquerda, aqui no corredor. Você podia dar uma olhada lá... eu não tenho coragem!",
            }, () =>
            {
                d.aliceQuest = hasSword ? QuestState.ReadyToTurnIn : QuestState.Active;
                GameProgress.Save();
            });
            return true;
        }

        if (!hasSword)
        {
            Say("Alice", new List<string>
            {
                "E aí, já foi na sala do diretor? É a segunda porta da esquerda, aqui no corredor.",
            });
            return true;
        }

        if (d.aliceQuest != QuestState.Done)
        {
            Say("Alice", new List<string>
            {
                "Uma espada?! Na sala do diretor?",
                "E um buraco no chão com uma energia estranha... isso não tem nada de normal.",
                GamepadSupport.Prompt(
                    "Clique para atacar, mirando com o mouse. Espaço faz você esquivar e X solta uma bola de fogo.",
                    "RB ataca, mirando com o analógico direito. B faz você esquivar e RT solta uma bola de fogo."),
                "Com isso você consegue se defender lá fora. A Laura foi para o Campus Leste e ainda não voltou...",
                "Toma cuidado, tá?",
            }, () =>
            {
                d.aliceQuest = QuestState.Done;
                GameProgress.Save();
            });
            return true;
        }

        Say("Alice", new List<string> { $"Como vai, {PlayerName}? " + GameProgress.CurrentObjective() + "." });
        return true;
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
