using System.IO;
using UnityEngine;

public enum BossId
{
    QueenBee,
    Golem,
    Director
}

/// <summary>Etapas do tutorial da Alice.</summary>
public static class AliceStep
{
    public const int NotStarted = 0;   // ainda não falou com a Alice
    public const int FindSword = 1;    // ir até a sala do diretor
    public const int FightSlimes = 2;  // derrotar os 3 slimes que apareceram no corredor
    public const int Report = 3;       // voltar e falar com a Alice
    public const int Done = 4;
}

/// <summary>Missão da Gabriela: o irmão dela, Marcelo, sumiu no Campus Leste. Cada etapa dá um orbe azul.</summary>
public static class GabrielaStep
{
    public const int NotStarted = 0;   // ainda não falou com a Gabriela (depois da missão da Alice)
    public const int FindMarcelo = 1;  // ganhou o 1º orbe; Marcelo está cercado de slimes no Campus Leste
    public const int Report = 2;       // salvou o Marcelo (2º orbe); voltar para a Gabriela
    public const int Done = 3;         // 3º orbe
}

/// <summary>Estado de uma quest: 0 = não iniciada, 1 = em andamento, 2 = pronta para entregar, 3 = concluída.</summary>
public static class QuestState
{
    public const int NotStarted = 0;
    public const int Active = 1;
    public const int ReadyToTurnIn = 2;
    public const int Done = 3;
}

[System.Serializable]
public class ProgressData
{
    // Chefes
    public bool queenBeeDefeated;
    public bool golemDefeated;
    public bool directorDefeated;
    public bool directorIntroSeen;  // a cena completa da chegada ao Diretor só toca na primeira vez

    // Itens (TCC 3.2.4)
    public bool hasHoneyCrown;   // Coroa de Favos: cura ao derrotar inimigos
    public bool hasGolemCore;    // Núcleo do Golem: empurra as pedras que bloqueiam a Floresta Rosa
    public bool hasDragonSkull;  // Crânio de Dragão: troféu final
    public bool hasCoffee;       // Caneca de Café: cura, dada pela Alice (cargas recuperadas na cafeteira / ao morrer)
    public int coffeeCharges;
    public bool hasPudim;        // Prato de Pudim: +velocidade
    public bool hasCandyBag;     // Pão de Queijo da Laura (item de quest)
    public bool hasAmulet;       // Amuleto do Piromante: libera a bola de fogo

    // Orbes azuis (TCC 3.4.7, HUD "Esferas"): explosão que afasta os inimigos.
    // Até 5: 3 da missão da Gabriela, 1 da Laura e 1 do Otton; as cargas voltam ao descansar numa cafeteira.
    public int orbsOwned;
    public int orbCharges;

    // Último lugar de descanso (cafeteira): onde o player volta ao morrer / continuar
    public bool hasCheckpoint;
    public string checkpointScene;
    public float checkpointX;
    public float checkpointY;

    // Quests
    public int aliceStep;         // tutorial da Alice (ver AliceStep)
    public int aliceSlimeKills;
    public bool swordCutsceneSeen;
    public int lauraQuest;
    public int lauraSlimeKills;   // antigo: a missão contava slimes (hoje é buscar o pão de queijo)
    public int ronaldaQuest;
    public int ronaldaGargoyleKills;
    public int gabrielaStep;      // ver GabrielaStep
    public bool ottoGaveOrbs;     // Otton (Caverna) deu o orbe da missão dos slimes
    public int ottonQuest;
    public int ottonSlimeKills;
    public bool lauraGaveOrb;     // Laura deu o orbe da missão do pão de queijo
    public int marceloSlimeKills;

    public bool gameFinished;

    // Baús: ids já abertos e o que eles deram (vida, fôlego e cargas de café a mais)
    public System.Collections.Generic.List<string> openedChests = new System.Collections.Generic.List<string>();
    public int bonusHealth;
    public int bonusStamina;
    public int bonusCoffee;

    // Pedras empurradas com o Núcleo do Golem
    public bool rocksPushedWest;
    public bool rocksPushedCave;

    public bool IsRockPushed(string key) => key == "west" ? rocksPushedWest : key == "cave" && rocksPushedCave;

    public void SetRockPushed(string key)
    {
        if (key == "west") rocksPushedWest = true;
        else if (key == "cave") rocksPushedCave = true;
    }
}

/// <summary>
/// Guarda o progresso da história (quests, chefes e itens) em um arquivo
/// separado do PlayerData, para não interferir no save existente.
/// </summary>
public static class GameProgress
{
    public const int AliceSlimes = 3;
    public const int RonaldaGargoylesNeeded = 10;
    public const int OttonSlimes = 10;
    public const int MarceloSlimes = 4;
    public const int OrbsMax = 5;        // 3 da missão da Gabriela + 1 da Laura + 1 do Otton
    public const int OrbsFromGabriela = 3;
    /// <summary>Cargas máximas do café: 2 no começo, +1 por chefe do campus derrotado (como o frasco de Estus).</summary>
    public static int CoffeeMaxCharges => 2 + (Data.golemDefeated ? 1 : 0) + (Data.queenBeeDefeated ? 1 : 0) + Data.bonusCoffee;

    private const string FileName = "progressData.json";
    private static ProgressData data;

    public static event System.Action OnProgressChanged;

    public static ProgressData Data
    {
        get
        {
            if (data == null) Load();
            return data;
        }
    }

    private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                data = JsonUtility.FromJson<ProgressData>(File.ReadAllText(FilePath));
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Falha ao ler o progresso: " + e.Message);
        }

        if (data == null) data = new ProgressData();

        // Save antigo, de quando o café era da Laura: quem já terminou a missão da Alice recebe a caneca
        if (data.aliceStep == AliceStep.Done && !data.hasCoffee)
        {
            data.hasCoffee = true;
            data.coffeeCharges = CoffeeMaxCharges;
        }

        // O jogo foi fechado entre o chefe cair e o item aparecer: entrega o item que faltou
        if (data.golemDefeated) data.hasGolemCore = true;
        if (data.queenBeeDefeated) data.hasHoneyCrown = true;
        if (data.directorDefeated) data.hasDragonSkull = true;
        // Save do meio da missão antiga (contava slimes): o pão de queijo está na caverna, é só buscar
        if (data.lauraQuest == QuestState.ReadyToTurnIn) data.hasCandyBag = true;
        if (data.openedChests == null) data.openedChests = new System.Collections.Generic.List<string>();
    }

    public static void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Falha ao salvar o progresso: " + e.Message);
        }
        OnProgressChanged?.Invoke();
    }

    /// <summary>Chamado ao começar um jogo novo.</summary>
    public static void ResetProgress()
    {
        data = new ProgressData();
        Save();
    }

    public static bool IsBossDefeated(BossId boss)
    {
        switch (boss)
        {
            case BossId.QueenBee: return Data.queenBeeDefeated;
            case BossId.Golem: return Data.golemDefeated;
            case BossId.Director: return Data.directorDefeated;
        }
        return false;
    }

    public static void SetBossDefeated(BossId boss)
    {
        switch (boss)
        {
            case BossId.QueenBee: Data.queenBeeDefeated = true; break;
            case BossId.Golem: Data.golemDefeated = true; break;
            case BossId.Director:
                Data.directorDefeated = true;
                Data.gameFinished = true;
                break;
        }
        Save();
    }

    public static bool CampusBossesDefeated => Data.queenBeeDefeated && Data.golemDefeated;

    /// <summary>A espada fica salva no PlayerData (hasTakenSword), como no sistema original.</summary>
    public static bool HasSword
    {
        get
        {
            PlayerData p = SaveManager.LoadPlayerData();
            return p != null && p.hasTakenSword;
        }
    }

    public static string BossDisplayName(BossId boss)
    {
        switch (boss)
        {
            case BossId.QueenBee: return "Abelha Rainha";
            case BossId.Golem: return "Golem Guardião";
            case BossId.Director: return "O Diretor";
        }
        return boss.ToString();
    }

    public static KeyItem BossReward(BossId boss)
    {
        switch (boss)
        {
            case BossId.QueenBee: return KeyItem.HoneyCrown;
            case BossId.Golem: return KeyItem.GolemCore;
            default: return KeyItem.DragonSkull;
        }
    }

    public static void SetCheckpoint(string scene, Vector3 position)
    {
        Data.hasCheckpoint = true;
        Data.checkpointScene = scene;
        Data.checkpointX = position.x;
        Data.checkpointY = position.y;
        Save();
    }

    /// <summary>Objetivo mostrado no HUD: o principal, ou o da área (arena de chefe, tarefa logo ali).</summary>
    public static string CurrentObjective()
    {
        ProgressData d = Data;
        switch (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)
        {
            case nameof(Loader.Scene.GolemBattle):
                return d.golemDefeated ? MainObjective() : "Derrote o Golem Guardião";
            case nameof(Loader.Scene.QueenBeeBattle):
                return d.queenBeeDefeated ? MainObjective() : "Derrote a Abelha Rainha";
            case nameof(Loader.Scene.DirectorBattle):
                return d.directorDefeated ? MainObjective() : "Derrote o Diretor";
            case nameof(Loader.Scene.UndergroundDungeon):
                if (CampusBossesDefeated && !d.directorDefeated) return "Atravesse o subsolo e enfrente o Diretor";
                break;
            case nameof(Loader.Scene.SlimeCave):
                if (d.lauraQuest == QuestState.Active) return "Busque o pão de queijo da Laura no fundo da caverna";
                break;
        }
        return MainObjective();
    }

    /// <summary>Objetivo principal da história (TCC 3.4.18).</summary>
    public static string MainObjective()
    {
        ProgressData d = Data;

        if (d.aliceStep == AliceStep.NotStarted && !HasSword)
            return "Fale com a Alice no corredor da escola";
        if (!HasSword)
            return "Investigue a sala do diretor (porta do meio, no corredor)";
        if (d.aliceStep < AliceStep.FightSlimes)
            return "Volte e conte para a Alice o que você encontrou";
        if (d.aliceStep == AliceStep.FightSlimes)
            return $"Derrote os slimes do corredor ({d.aliceSlimeKills}/{AliceSlimes})";
        if (d.aliceStep == AliceStep.Report)
            return "Fale com a Alice";

        if (d.lauraQuest == QuestState.NotStarted)
            return "Vá ao Campus Leste e fale com a Laura";
        if (d.lauraQuest == QuestState.Active)
            return "Busque o pão de queijo da Laura no fundo da Caverna dos Slimes (leste)";
        if (d.lauraQuest == QuestState.ReadyToTurnIn)
            return "Leve o pão de queijo de volta para a Laura (Campus Leste)";

        if (!d.golemDefeated)
            return "Derrote o Golem Guardião no fundo da Caverna (leste)";
        if (!d.queenBeeDefeated)
            return "Com o Núcleo do Golem, empurre as pedras e derrote a Abelha Rainha na Floresta Rosa (oeste)";
        if (!d.directorDefeated)
            return "Desça ao subsolo pela escada dos interiores da escola e enfrente o Diretor";

        return "A escola está salva!";
    }

    /// <summary>Linha extra com quests opcionais e itens.</summary>
    public static string SideInfo()
    {
        ProgressData d = Data;
        string s = "";
        if (d.gabrielaStep == GabrielaStep.FindMarcelo)
            s += d.marceloSlimeKills >= MarceloSlimes
                ? "Extra: fale com o Marcelo (Campus Leste)\n"
                : $"Extra: procure o Marcelo, irmão da Gabriela, no Campus Leste ({d.marceloSlimeKills}/{MarceloSlimes} slimes)\n";
        else if (d.gabrielaStep == GabrielaStep.Report)
            s += "Extra: conte para a Gabriela que o Marcelo está bem\n";
        if (d.ronaldaQuest == QuestState.Active)
            s += $"Extra: gárgulas para a Ronalda ({d.ronaldaGargoyleKills}/{RonaldaGargoylesNeeded})\n";
        else if (d.ronaldaQuest == QuestState.ReadyToTurnIn)
            s += "Extra: entregue os pedaços de gárgula para a Ronalda\n";
        if (d.ottonQuest == QuestState.Active)
            s += $"Extra: slimes para o desafio do Otton ({d.ottonSlimeKills}/{OttonSlimes})\n";
        else if (d.ottonQuest == QuestState.ReadyToTurnIn)
            s += "Extra: volte para o Otton (Caverna)\n";
        return s.TrimEnd('\n');
    }
}
