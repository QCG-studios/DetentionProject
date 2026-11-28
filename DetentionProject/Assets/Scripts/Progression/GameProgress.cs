using System.IO;
using UnityEngine;

public enum BossId
{
    QueenBee,
    Golem,
    Director
}

[System.Serializable]
public class ProgressData
{
    public bool queenBeeDefeated;
    public bool golemDefeated;
    public bool directorDefeated;

    // Itens obtidos ao derrotar os chefes (ver documento do TCC, 3.2.4)
    public bool hasHoneyCrown;
    public bool hasGolemCore;
    public bool hasDragonSkull;

    public bool gameFinished;
}

/// <summary>
/// Guarda o progresso da história (chefes derrotados, itens-chave) em um arquivo
/// separado do PlayerData, para não interferir no save existente.
/// </summary>
public static class GameProgress
{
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
            case BossId.QueenBee:
                Data.queenBeeDefeated = true;
                Data.hasHoneyCrown = true;
                break;
            case BossId.Golem:
                Data.golemDefeated = true;
                Data.hasGolemCore = true;
                break;
            case BossId.Director:
                Data.directorDefeated = true;
                Data.hasDragonSkull = true;
                Data.gameFinished = true;
                break;
        }
        Save();
    }

    public static bool CampusBossesDefeated => Data.queenBeeDefeated && Data.golemDefeated;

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

    public static string BossRewardName(BossId boss)
    {
        switch (boss)
        {
            case BossId.QueenBee: return "Coroa de Favos";
            case BossId.Golem: return "Núcleo do Golem";
            case BossId.Director: return "Crânio de Dragão";
        }
        return "";
    }

    /// <summary>Texto do objetivo atual, mostrado no HUD (TCC 3.4.18).</summary>
    public static string CurrentObjective()
    {
        ProgressData d = Data;
        if (d.directorDefeated)
            return "A escola está salva! Obrigado por jogar.";

        if (!d.queenBeeDefeated && !d.golemDefeated)
            return "Derrote a Abelha Rainha (Floresta Rosa, oeste) e o Golem (Caverna, leste)";
        if (!d.queenBeeDefeated)
            return "Derrote a Abelha Rainha na Floresta Rosa (oeste do campus)";
        if (!d.golemDefeated)
            return "Derrote o Golem Guardião na Caverna (leste do campus)";

        return "Desça ao subsolo pela escada dos interiores da escola e enfrente o Diretor";
    }
}
