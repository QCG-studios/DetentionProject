using System.Collections.Generic;
using UnityEngine;

public enum QuestNpc
{
    Alice,
    Laura,
    Ronalda,
    Bruno,
    Gabriela,
    Marcelo,
    Otton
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
            case QuestNpc.Gabriela: return Gabriela();
            case QuestNpc.Marcelo: return Marcelo();
            case QuestNpc.Otton: return Otton();
        }
        return false;
    }

    private static string PlayerName
    {
        get
        {
            PlayerData p = SaveManager.LoadPlayerData();
            if (p == null || string.IsNullOrEmpty(p.playerName)) return G("novato", "novata");
            return p.playerName == "Andre" ? "André" : p.playerName;
        }
    }

    /// <summary>Concorda com o personagem escolhido (André / Sofia).</summary>
    public static string G(string masculine, string feminine)
    {
        PlayerData p = SaveManager.LoadPlayerData();
        return p != null && p.playerName == "Sofia" ? feminine : masculine;
    }

    private void Say(string speaker, List<string> lines, System.Action onFinished = null)
    {
        GameUI.Instance.ShowDialogue(speaker, lines, onFinished);
    }

    private bool Alice()
    {
        ProgressData d = GameProgress.Data;
        bool hasSword = GameProgress.HasSword;

        if (d.aliceStep == AliceStep.NotStarted && !hasSword)
        {
            // Tutorial: Alice apresenta a escola e os controles.
            Say("Alice", new List<string>
            {
                $"Ei! Você é {G("o aluno novo", "a aluna nova")}, né? Eu sou a Alice, do 3º ano. Prazer, {PlayerName}!",
                "Deixa eu te mostrar a escola. " + GamepadSupport.Prompt(
                    "Use W A S D para andar e segure Shift para correr.",
                    $"Use o analógico esquerdo para andar e segure {GamepadSupport.South} para correr."),
                "As portas do corredor levam para as salas. É só chegar perto e apertar " + GamepadSupport.InteractKey + " para entrar ou para conversar com alguém.",
                "Se precisar parar um pouco, aperte " + GamepadSupport.Prompt("Esc", GamepadSupport.StartButton) + " para abrir o menu de pausa.",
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

        // (com a espada já na mão, vai direto para a conversa da espada)
        if (d.aliceStep == AliceStep.FindSword || d.aliceStep == AliceStep.NotStarted)
        {
            Say("Alice", new List<string>
            {
                "Uma espada?! Na sala do diretor? E estava tudo revirado lá dentro?",
                "Espera... olha aquilo! Umas coisinhas verdes saindo do chão!",
                GamepadSupport.Prompt(
                    "Clique para atacar, mirando com o mouse. Espaço faz você esquivar.",
                    $"{GamepadSupport.RightShoulder} ataca, mirando com o analógico direito. {GamepadSupport.East} faz você esquivar."),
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
                "Ah, e o Bruno, do Campus Oeste, disse que achou um amuleto esquisito por lá.",
                "Antes de sair, leva minha caneca de café. O santo suco dos estudantes!",
                "Ela tem poucas cargas, mas toda cafeteira que você achar serve pra descansar e encher a caneca de novo.",
                "Toma cuidado, tá?",
            }, () =>
            {
                d.aliceStep = AliceStep.Done;
                if (!d.hasCoffee) KeyItems.Grant(KeyItem.Coffee, transform.position);
                GameProgress.Save();
            });
            return true;
        }

        Say("Alice", new List<string> { $"Como vai, {PlayerName}?" });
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
                    "Oi... você pode recuperar meu pão de queijo pra mim?",
                    "Eu fugi dos slimes na caverna aqui do leste e ele ficou lá no fundo!",
                    "Deve estar na Caverna dos Slimes. Estou com medo de ir lá de novo...",
                }, () =>
                {
                    d.lauraQuest = QuestState.Active;
                    GameProgress.Save();
                });
                return true;

            case QuestState.Active:
                Say("Laura", new List<string> { "Encontrou meu pão de queijo? Ele ficou lá no fundo da Caverna dos Slimes!" });
                return true;

            case QuestState.ReadyToTurnIn:
                Say("Laura", new List<string>
                {
                    "Meu pão de queijo! Obrigada!",
                    "Enquanto eu fugia da caverna, achei uma esfera azul brilhando no chão.",
                    "Uma igualzinha estourou do meu lado e os slimes saíram voando! Fica com esta, você vai precisar mais do que eu.",
                    "Agora... dizem que tem algo enorme dormindo no fundo daquela caverna. Boa sorte!",
                }, () =>
                {
                    d.lauraQuest = QuestState.Done;
                    d.hasCandyBag = false;
                    GiveLauraOrb();
                });
                return true;

            default:
                // Save de antes desta mudança: a Laura já tinha dado o café, falta o orbe
                if (!d.lauraGaveOrb && d.orbsOwned < GameProgress.OrbsMax)
                {
                    Say("Laura", new List<string>
                    {
                        "Ah, espera! Eu achei uma esfera azul quando fugia da caverna.",
                        "Uma igualzinha estourou do meu lado e os slimes saíram voando! Fica com esta.",
                    }, GiveLauraOrb);
                    return true;
                }
                Say("Laura", new List<string> { "Oi! Quer uma bala?" });
                return true;
        }
    }

    private void GiveLauraOrb()
    {
        GameProgress.Data.lauraGaveOrb = true;
        GameProgress.Save();
        PlayerOrbs.GrantOrb(transform.position);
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
                    $"Eu precisava de uns {GameProgress.RonaldaGargoylesNeeded} pedaços de gárgula pra um experimento... Claro que pago bem!",
                    "É só derrotar as gárgulas que ficam rondando aqui pelo campus.",
                }, () =>
                {
                    d.ronaldaQuest = QuestState.Active;
                    d.ronaldaGargoyleKills = 0;
                    GameProgress.Save();
                });
                return true;

            case QuestState.Active:
                Say("Ronalda", new List<string> { $"Anda logo, não tenho o dia todo. ({d.ronaldaGargoyleKills}/{GameProgress.RonaldaGargoylesNeeded} pedaços de gárgula)" });
                return true;

            case QuestState.ReadyToTurnIn:
                Say("Ronalda", new List<string>
                {
                    "Valeu! Deixa eu misturar aqui...",
                    "Ei... que tipo de lixo você me deu? Isso deu completamente errado! Toma isso e some daqui!",
                }, () =>
                {
                    d.ronaldaQuest = QuestState.Done;
                    KeyItems.Grant(KeyItem.Pudim, transform.position);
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
                $"Hm? Você é {G("o aluno novo", "a aluna nova")} que está enfrentando aquelas coisas?",
                "Olha, achei isso jogado aqui no campus. Tem um nome gravado atrás: \"Laércio\".",
                "Dizem que ele era um aluno piromante... sei lá. Fica com você, parece mais útil na sua mão.",
            }, () =>
            {
                KeyItems.Grant(KeyItem.Amulet, transform.position);
            });
            return true;
        }

        Say("Bruno", new List<string> { d.hasPudim ? "Isso é... pudim? Que inveja." : "Só queria um pudim..." });
        return true;
    }

    // Gabriela (1º ano, numa das salas de aula): o irmão dela, Marcelo, sumiu no Campus Leste.
    private bool Gabriela()
    {
        ProgressData d = GameProgress.Data;
        if (d.aliceStep != AliceStep.Done)
        {
            Say("Gabriela", new List<string> { $"Você é {G("o aluno novo", "a aluna nova")}? Oi! Eu sou a Gabriela, do 1º ano.", "Dizem que o diretor sumiu... que medo." });
            return true;
        }

        switch (d.gabrielaStep)
        {
            case GabrielaStep.NotStarted:
                Say("Gabriela", new List<string>
                {
                    $"Você é {G("o aluno novo", "a aluna nova")}? Ai, que bom que apareceu alguém!",
                    "Meu irmão, o Marcelo, saiu pro Campus Leste pra ver o que estava acontecendo... e não voltou!",
                    "Eu estudo umas esferas de energia nas aulas de física. Elas explodem e afastam qualquer coisa que chegue perto.",
                    "Toma, vai te ajudar um pouco! Por favor, encontra o Marcelo...",
                }, () =>
                {
                    d.gabrielaStep = GabrielaStep.FindMarcelo;
                    GameProgress.Save();
                    PlayerOrbs.GrantOrb(transform.position);
                });
                return true;

            case GabrielaStep.FindMarcelo:
                Say("Gabriela", new List<string> { "Encontrou o Marcelo? Ele foi pro Campus Leste, depois da saída da escola..." });
                return true;

            case GabrielaStep.Report:
                Say("Gabriela", new List<string>
                {
                    "O Marcelo voltou! Ele disse que você acabou com os slimes que cercavam ele.",
                    "Obrigada de verdade. Fica com a última esfera que eu tinha, você vai precisar mais do que eu.",
                    "Lembra: elas recarregam quando você descansa numa cafeteira.",
                }, () =>
                {
                    d.gabrielaStep = GabrielaStep.Done;
                    GameProgress.Save();
                    PlayerOrbs.GrantOrb(transform.position);
                });
                return true;
        }

        Say("Gabriela", new List<string> { "Oi! O que tem feito?" });
        return true;
    }

    // Marcelo (irmão da Gabriela), cercado de slimes no Campus Leste durante a missão.
    private bool Marcelo()
    {
        ProgressData d = GameProgress.Data;
        if (d.gabrielaStep != GabrielaStep.FindMarcelo) return false; // fora da missão: diálogo original

        if (d.marceloSlimeKills < GameProgress.MarceloSlimes)
        {
            Say("Marcelo", new List<string> { "Socorro! Esses slimes não me deixam sair daqui!" });
            return true;
        }

        Say("Marcelo", new List<string>
        {
            "Ufa... valeu! Achei que ia virar gosma.",
            "A Gabriela te mandou? Ela se preocupa demais... mas dessa vez ainda bem.",
            "Toma, ela me deu uma dessas esferas antes de eu sair. Não consegui nem usar de tanto medo.",
            "Vou voltar pra escola. Avisa ela que eu tô bem, tá?",
        }, () =>
        {
            d.gabrielaStep = GabrielaStep.Report;
            GameProgress.Save();
            PlayerOrbs.GrantOrb(transform.position);
            MarceloRescue.LeaveForSchool(gameObject);
        });
        return true;
    }

    // Otton, na Caverna: missão de slimes; dá um orbe azul.
    private bool Otton()
    {
        ProgressData d = GameProgress.Data;
        if (d.ottoGaveOrbs)
        {
            Say("Otton", new List<string> { "Dê o seu 100%! Dificuldades abrem oportunidades! Não desista, cara!" });
            return true;
        }
        if (d.ottonQuest == QuestState.NotStarted)
        {
            Say("Otton", new List<string>
            {
                "Dê o seu 100%! Dificuldades abrem oportunidades!",
                "Eu vim treinar aqui na caverna, mas os slimes não me deixam em paz nem um minuto.",
                $"Que tal um desafio? Derrota {GameProgress.OttonSlimes} slimes, e eu te dou uma esfera azul que achei por aqui!",
            }, () =>
            {
                d.ottonQuest = QuestState.Active;
                d.ottonSlimeKills = 0;
                GameProgress.Save();
            });
            return true;
        }
        if (d.ottonQuest == QuestState.Active)
        {
            Say("Otton", new List<string> { $"Não desista, cara! Ainda tem slime por aí! ({d.ottonSlimeKills}/{GameProgress.OttonSlimes})" });
            return true;
        }
        Say("Otton", new List<string>
        {
            $"{GameProgress.OttonSlimes} slimes? Isso sim é dar 100%!",
            "Toma a esfera, você fez por merecer. Não desista, cara!",
        }, () =>
        {
            d.ottonQuest = QuestState.Done;
            d.ottoGaveOrbs = true;
            GameProgress.Save();
            PlayerOrbs.GrantOrb(transform.position);
        });
        return true;
    }
}
