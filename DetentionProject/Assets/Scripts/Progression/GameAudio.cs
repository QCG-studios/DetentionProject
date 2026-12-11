using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Sons do jogo (AudioLibrary), sempre pelo grupo de efeitos do mixer (GameSfx).</summary>
public static class GameAudio
{
    private static AudioLibrary Lib => AudioLibrary.Instance;

    private static void Any(AudioClip[] clips, float volume, float pitchMin = 0.92f, float pitchMax = 1.08f)
    {
        if (clips == null || clips.Length == 0) return;
        GameSfx.Play(clips[Random.Range(0, clips.Length)], volume, pitchMin, pitchMax);
    }

    public static void EnemyHit(EnemyLife enemy, bool finisher)
    {
        if (Lib == null) return;
        Any(HitFx.IsStone(enemy) ? Lib.hitStone : Lib.hitFlesh, 0.55f);
        if (finisher) Any(Lib.hitFinisher, 0.5f, 0.8f, 0.9f);
    }

    public static void EnemyDeath(EnemyLife enemy)
    {
        if (Lib != null) GameSfx.Play(Lib.enemyDeath, 0.55f, 0.9f, 1.15f);
    }

    public static void PlayerHurt() { if (Lib != null) GameSfx.Play(Lib.playerHurt, 0.75f); }
    public static void Explosion(float volume = 0.8f) { if (Lib != null) GameSfx.Play(Lib.explosion, volume, 0.85f, 1f); }
    public static void Confirm() { if (Lib != null) GameSfx.Play(Lib.confirm, 0.5f, 1f, 1f); }
    public static void Denied() { if (Lib != null) GameSfx.Play(Lib.denied, 0.5f, 1f, 1f); }
    public static void Objective() { if (Lib != null) GameSfx.Play(Lib.objective, 0.45f, 1f, 1f); }
    public static void Chest() { if (Lib != null) GameSfx.Play(Lib.chest, 0.7f, 1f, 1f); }
    public static void BossIntro() { if (Lib != null) GameSfx.Play(Lib.bossIntro, 0.9f, 0.8f, 0.85f); }
    public static void BossDefeated() { if (Lib != null) GameSfx.Play(Lib.bossDefeated, 0.9f, 0.9f, 0.95f); }
    public static void Thunder() { if (Lib != null) Any(Lib.thunder, 0.6f, 0.9f, 1.05f); }
    public static void Blip(float pitch) { if (Lib != null) GameSfx.Play(Lib.dialogueBlip, 0.22f, pitch * 0.96f, pitch * 1.04f); }

    /// <summary>Som do passo conforme a área (null = som padrão).</summary>
    public static AudioClip Step()
    {
        if (Lib == null) return null;
        switch (SceneManager.GetActiveScene().name)
        {
            case nameof(Loader.Scene.FirstFloor):
            case nameof(Loader.Scene.SchoolInteriors):
                return Lib.stepWood;
            case nameof(Loader.Scene.EastCampus):
            case nameof(Loader.Scene.WestCampus):
            case nameof(Loader.Scene.PinkForest):
            case nameof(Loader.Scene.QueenBeeBattle):
                return Lib.stepGrass;
        }
        return Lib.stepStone;
    }
}
