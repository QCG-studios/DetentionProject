using System.Collections.Generic;
using UnityEngine;

public enum QuestNpc
{
    Alice,
    Laura,
    Ronalda,
    Bruno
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
            case QuestNpc.Bruno: return Bruno();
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

        if (d.aliceStep == AliceStep.NotStarted)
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
                "A sala do diretor é a porta do meio, aqui no corredor. Você podia dar uma olhada lá... eu não tenho coragem!",
            }, () =>
            {
                d.aliceStep = AliceStep.FindSword;
                GameProgress.Save();
            });
            return true;
        }

        if (!hasSword)
        {
            Say("Alice", new List<string> { "E aí, já foi na sala do diretor? É a porta do meio, aqui no corredor." });
            return true;
        }

        if (d.aliceStep == AliceStep.FindSword)
        {
            Say("Alice", new List<string>
            {
                "Uma espada?! Na sala do diretor? E estava tudo revirado lá dentro?",
                "Espera... olha aquilo! Umas coisinhas verdes saindo do chão!",
                GamepadSupport.Prompt(
                    "Clique para atacar, mirando com o mouse. Espaço faz você esquivar.",
                    "RB ataca, mirando com o analógico direito. B faz você esquivar."),
                "Ataca elas com essa espada! Se der conta, te conto o que eu sei.",
            }, () =>
            {
                d.aliceStep = AliceStep.FightSlimes;
                d.aliceSlimeKills = 0;
                GameProgress.Save();
                QuestSlimes.Spawn();
            });
            return true;
        }

        if (d.aliceStep == AliceStep.FightSlimes)
        {
            Say("Alice", new List<string> { $"Cuidado! Ainda tem slime por aí! ({d.aliceSlimeKills}/{GameProgress.AliceSlimes})" });
            return true;
        }

        if (d.aliceStep == AliceStep.Report)
        {
            Say("Alice", new List<string>
            {
                "Você conseguiu! Boa!",
                "Essas criaturas estão aparecendo desde que o diretor sumiu... e lá fora deve estar pior.",
                "A Laura foi para o Campus Leste antes de tudo começar e ainda não voltou. Você podia ver se ela está bem?",
                "Ah, e o Bruno, do Campus Oeste, disse que achou um amuleto esquisito por lá. Toma cuidado, tá?",
            }, () =>
            {
                d.aliceStep = AliceStep.Done;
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
                    "Toma, leva minha caneca de café. O santo suco dos estudantes!",
                    $"Aperte {GamepadSupport.UseItemKey} para tomar um gole e recuperar vida. Ela tem poucas cargas...",
                    "...mas toda cafeteira que você achar por aí serve pra descansar e encher a caneca de novo.",
                    "Agora... dizem que tem algo enorme dormindo no fundo daquela caverna. Boa sorte!",
                }, () =>
                {
                    d.lauraQuest = QuestState.Done;
                    d.hasCandyBag = false;
                    KeyItems.Grant(KeyItem.Coffee);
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
                    KeyItems.Grant(KeyItem.Pudim);
                });
                return true;

            default:
                Say("Ronalda", new List<string> { "*Resmungos* ...estragou tudo..." });
                return true;
        }
    }

    private bool Bruno()
    {
        ProgressData d = GameProgress.Data;
        if (!d.hasAmulet)
        {
            Say("Bruno", new List<string>
            {
                "Só queria um pudim...",
                "Hm? Você é o aluno novo que está enfrentando aquelas coisas?",
                "Olha, achei isso jogado aqui no campus. Tem um nome gravado atrás: \"Laércio\".",
                "Dizem que ele era um aluno piromante... sei lá. Fica com você, parece mais útil na sua mão.",
            }, () =>
            {
                KeyItems.Grant(KeyItem.Amulet);
                GameUI.Instance.ShowMessage($"Aperte {GamepadSupport.Prompt("X", "RT")} para lançar uma bola de fogo.", 3.5f);
            });
            return true;
        }

        Say("Bruno", new List<string> { d.hasPudim ? "Isso é... pudim? Que inveja." : "Só queria um pudim..." });
        return true;
    }
}
