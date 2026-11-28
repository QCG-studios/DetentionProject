using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Regras de progressão por cena. Se o componente já estiver configurado na cena
/// (pelo Inspector), ele é respeitado; caso contrário é adicionado aqui com valores padrão.
/// Assim a progressão funciona sem precisar editar as cenas na Unity.
/// </summary>
public static class SceneRules
{
    public static void Apply(Scene scene)
    {
        switch (scene.name)
        {
            case nameof(Loader.Scene.QueenBeeBattle):
                SetupBoss(scene, "QueenBee", BossId.QueenBee, 40, false);
                break;

            case nameof(Loader.Scene.GolemBattle):
                SetupBoss(scene, "Golem", BossId.Golem, 50, false);
                break;

            case nameof(Loader.Scene.DirectorBattle):
                SetupBoss(scene, "Director", BossId.Director, 70, true);
                break;

            case nameof(Loader.Scene.SchoolInteriors):
                LockStairsToDungeon(scene);
                break;
        }
    }

    private static void SetupBoss(Scene scene, string objectName, BossId id, int health, bool endsGame)
    {
        GameObject boss = FindInScene(scene, objectName);
        if (boss == null)
        {
            Debug.LogWarning($"Chefe '{objectName}' não encontrado em {scene.name}");
            return;
        }

        if (boss.GetComponent<BossLife>() != null) return;

        // Antes de AddComponent para que o Awake do BossLife já leia os valores.
        BossLife.PendingConfig = new BossLife.Config { id = id, health = health, endsGame = endsGame };
        boss.AddComponent<BossLife>();
        BossLife.PendingConfig = null;
    }

    private static void LockStairsToDungeon(Scene scene)
    {
        foreach (Stair stair in Object.FindObjectsOfType<Stair>())
        {
            if (stair.gameObject.scene != scene) continue;
            if (stair.Destination != Loader.Scene.UndergroundDungeon) continue;
            if (stair.GetComponent<ProgressLock>() != null) continue;

            ProgressLock l = stair.gameObject.AddComponent<ProgressLock>();
            l.requiredBosses = new[] { BossId.QueenBee, BossId.Golem };
            l.lockedMessage = "Uma energia estranha bloqueia a escada para o subsolo...\nDerrote a Abelha Rainha e o Golem primeiro.";
        }
    }

    public static GameObject FindInScene(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform t = FindRecursive(root.transform, name);
            if (t != null) return t.gameObject;
        }
        return null;
    }

    private static Transform FindRecursive(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform child in t)
        {
            Transform found = FindRecursive(child, name);
            if (found != null) return found;
        }
        return null;
    }
}
