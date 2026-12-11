using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Regras de progressão por cena. Se o componente já estiver configurado na cena
/// (pelo Inspector), ele é respeitado; caso contrário é adicionado aqui com valores padrão.
/// Assim a progressão funciona sem precisar editar as cenas na Unity.
///
/// Ordem da história:
///  1. Escola: Alice pede para derrotar as criaturas do corredor  -> libera os campi
///  2. Campus Leste: buscar o pão de queijo da Laura no fundo da Caverna dos Slimes -> Orbe azul; libera o Golem
///  3. Caverna: Golem Guardião -> Núcleo do Golem; empurra as pedras da Floresta Rosa
///  4. Floresta Rosa: Abelha Rainha -> Coroa de Favos
///  5. Rainha + Golem derrotados -> escada do subsolo; Diretor -> final
///  Opcional: Ronalda (Campus Leste), pedaços de gárgula -> Pudim; Otton (Caverna), slimes -> Orbe azul
/// </summary>
public static class SceneRules
{
    private const string RocksMessage =
        "Pedras enormes bloqueiam o caminho.\nSó alguém com uma força sobre-humana conseguiria empurrá-las...";

    public static void Apply(Scene scene)
    {
        RebindNavMeshAgents(scene);
        FixCaveDoors(scene);
        ApplyScene(scene);
        MapFill.Apply(scene); // baús, tochas, inimigos e móveis nos trechos vazios
        UnstickNpcsFromWalls(scene);
        NpcNameLabel.AttachAll(scene); // nome embaixo de cada NPC (inclusive os criados acima)
    }

    /// <summary>
    /// Alguns NPCs foram colocados com os pés em cima da parede (ex.: Marcelo no corredor):
    /// o desenho ficava "enfiado" na parede. Desce o NPC célula a célula até os pés ficarem no chão.
    /// </summary>
    private static void UnstickNpcsFromWalls(Scene scene)
    {
        Grid grid = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            grid = root.GetComponentInChildren<Grid>();
            if (grid != null) break;
        }
        if (grid == null) return;
        var walls = new System.Collections.Generic.List<UnityEngine.Tilemaps.Tilemap>();
        foreach (UnityEngine.Tilemaps.TilemapCollider2D c in grid.GetComponentsInChildren<UnityEngine.Tilemaps.TilemapCollider2D>())
        {
            string n = c.name.ToLower();
            if (n.Contains("object") || n.Contains("chair") || n.Contains("decoration")) continue; // móveis
            walls.Add(c.GetComponent<UnityEngine.Tilemaps.Tilemap>());
        }

        GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
        SpriteRenderer playerSprite = playerGo != null ? playerGo.GetComponent<SpriteRenderer>() : null;

        foreach (NPCInteraction npc in Object.FindObjectsOfType<NPCInteraction>())
        {
            if (npc.gameObject.scene != scene) continue;
            SpriteRenderer sr = npc.GetComponent<SpriteRenderer>();
            // Alguns prefabs de NPC (ex.: Gabriela) estavam na camada Default, abaixo dos móveis:
            // carteiras e paredes eram desenhadas por cima dela. Passam para a camada do player.
            if (sr != null && playerSprite != null && sr.sortingLayerID != playerSprite.sortingLayerID)
            {
                sr.sortingLayerID = playerSprite.sortingLayerID;
                sr.sortingOrder = playerSprite.sortingOrder;
            }
            float feetOffset = -0.2f;
            if (sr != null && sr.sprite != null)
            {
                float min = float.MaxValue;
                foreach (Vector2 v in sr.sprite.vertices) min = Mathf.Min(min, v.y);
                feetOffset = min * npc.transform.lossyScale.y + 0.05f;
            }
            Transform t = npc.transform;
            Vector3 before = t.position;
            for (int step = 0; step < 3 && OnWall(walls, t.position + Vector3.up * feetOffset); step++)
                t.position += Vector3.down * grid.cellSize.y;
            if (t.position != before)
            {
                Rigidbody2D rb = npc.GetComponent<Rigidbody2D>();
                if (rb != null) rb.position = t.position;
                Debug.Log($"NPC {npc.name} saiu da parede: {before} -> {t.position}");
            }
        }
    }

    private static bool OnWall(System.Collections.Generic.List<UnityEngine.Tilemaps.Tilemap> walls, Vector3 point)
    {
        foreach (UnityEngine.Tilemaps.Tilemap map in walls)
            if (map != null && map.HasTile(map.WorldToCell(point))) return true;
        return false;
    }

    private static void ApplyScene(Scene scene)
    {
        switch (scene.name)
        {
            case nameof(Loader.Scene.FirstFloor):
                AddQuestGiver(scene, "Alice", QuestNpc.Alice);
                // Marcelo (irmão da Gabriela) sai da escola depois da missão da Alice e só volta quando é salvo
                GameObject marceloInSchool = FindInScene(scene, "Marcelo");
                if (marceloInSchool != null && MarceloRescue.IsAwayFromSchool) marceloInSchool.SetActive(false);
                QuestSlimes.Spawn(); // se o player saiu no meio da missão, os slimes voltam
                Cafeteria.PlaceAt(scene, new Vector3(-16.5f, 21f, 0f)); // canto da sala da Alice: parede do fundo, à esquerda dos armários
                foreach (ProgressLock l in LockTransitions(scene, "",
                    new[] { Loader.Scene.EastCampus, Loader.Scene.WestCampus }, ProgressRequirement.AliceQuestDone))
                {
                    l.messageProvider = () => GameProgress.HasSword
                        ? "A Alice quer falar com você antes de você sair."
                        : "Está perigoso lá fora...\nMelhor não sair da escola por enquanto.";
                }
                break;

            case nameof(Loader.Scene.SchoolInteriors):
                LockStairsToDungeon(scene);
                SpawnGabriela(scene);
                DirectorOffice.Ransack(scene);
                SpawnSword(scene);
                break;

            case nameof(Loader.Scene.EastCampus):
                GameObject laura = AddQuestGiver(scene, "Laura", QuestNpc.Laura);
                SpawnRonalda(scene, laura);
                SpawnMarceloInCampus(scene);
                PlaceCafeteriaNear(scene, laura, new Vector2(-2.6f, 0f));
                break;

            case nameof(Loader.Scene.PinkForest):
                PlaceCafeteriaNear(scene, FindSpawnPoint(scene, 2), new Vector2(1.8f, 0f)); // perto da entrada da arena da Rainha
                break;

            case nameof(Loader.Scene.UndergroundDungeon):
                PlaceCafeteriaNear(scene, FindSpawnPoint(scene, 1), new Vector2(1.8f, 0f)); // logo depois da escada
                Cafeteria.Place(scene, new Vector3(134f, -27f, 0f)); // último corredor, antes do Diretor
                break;

            case nameof(Loader.Scene.Cave):
                PlaceCafeteriaNear(scene, FindSpawnPoint(scene, 1), new Vector2(1.8f, 0f));
                LockTransitions(scene, "Algo enorme ronca lá dentro...\nMelhor não ir sem se preparar. A Laura, no Campus Leste, precisava de ajuda.",
                    new[] { Loader.Scene.GolemBattle }, ProgressRequirement.LauraQuestDone);
                LockTransitions(scene, RocksMessage,
                    new[] { Loader.Scene.PinkForestConectionCave }, ProgressRequirement.GolemCore);
                PlaceRocks(scene, Loader.Scene.PinkForestConectionCave, "cave");
                Cafeteria.Place(scene, new Vector3(36.5f, 24f, 0f)); // salão na frente da porta do Golem
                SpawnOtton(scene);
                ScatterSlimes(scene, 7);
                break;

            case nameof(Loader.Scene.SlimeCave):
                ThinSlimes(scene, 0.55f);
                CandyBagPickup.Place(scene);
                break;

            case nameof(Loader.Scene.WestCampus):
                PlaceCafeteriaNear(scene, AddQuestGiver(scene, "Bruno", QuestNpc.Bruno), new Vector2(2.6f, 0f));
                LockTransitions(scene, RocksMessage,
                    new[] { Loader.Scene.PinkForest }, ProgressRequirement.GolemCore);
                PlaceRocks(scene, Loader.Scene.PinkForest, "west");
                break;

            case nameof(Loader.Scene.QueenBeeBattle):
                ArenaGate.Place(scene, new Vector3(3.1f, 11.8f, 0f), 3f);
                SetupBoss(scene, "QueenBee", BossId.QueenBee, 150, false, 14f, 7f, 4);
                break;

            case nameof(Loader.Scene.GolemBattle):
                ArenaGate.Place(scene, new Vector3(-6.5f, 6.6f, 0f), 5.3f);
                SetupBoss(scene, "Golem", BossId.Golem, 110, false, 13f, 5f, 0);
                break;

            case nameof(Loader.Scene.DirectorBattle):
                ArenaGate.Place(scene, new Vector3(-6.5f, 7f, 0f), 5f);
                SetupBoss(scene, "Director", BossId.Director, 140, true, 13f, 6f, 4);
                GameObject director = FindInScene(scene, "Director");
                if (director != null) DirectorIntro.Place(scene, director.GetComponent<BossController>(), 7f);
                break;
        }
    }

    /// <summary>
    /// A ordem em que os objetos da cena são ativados não é garantida: um NavMeshAgent que
    /// liga antes do NavMeshSurface não encontra malha ("Failed to create agent") e fica parado.
    /// Depois que a cena carregou, religa esses agentes (e encaixa no ponto válido mais próximo).
    /// </summary>
    private static void RebindNavMeshAgents(Scene scene)
    {
        if (UnityEngine.AI.NavMesh.CalculateTriangulation().vertices.Length == 0) return; // cena sem NavMesh
        foreach (UnityEngine.AI.NavMeshAgent agent in Object.FindObjectsOfType<UnityEngine.AI.NavMeshAgent>())
        {
            if (agent.gameObject.scene != scene || !agent.enabled || agent.isOnNavMesh) continue;
            agent.enabled = false;
            agent.enabled = true;
            if (!agent.isOnNavMesh && UnityEngine.AI.NavMesh.SamplePosition(agent.transform.position, out UnityEngine.AI.NavMeshHit hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas))
                agent.Warp(hit.position);
            if (!agent.isOnNavMesh)
                Debug.LogWarning($"Inimigo fora do NavMesh: {agent.name} em {scene.name} {agent.transform.position}");
        }
    }

    /// <summary>
    /// A Caverna dos Slimes, a arena do Golem e a Conexão com a Floresta Rosa foram feitas a partir
    /// de uma cópia da Caverna: a saída delas ainda levava para o Campus Leste. Cada uma volta
    /// agora para a porta certa (na Caverna: spawn 2 = porta da Caverna dos Slimes, 3 = porta do
    /// Golem; a Conexão leva à Floresta Rosa, aparecendo na frente da entrada da caverna de lá).
    /// </summary>
    private static void FixCaveDoors(Scene scene)
    {
        Loader.Scene? destination = null;
        int spawn = 0;
        switch (scene.name)
        {
            case nameof(Loader.Scene.SlimeCave): destination = Loader.Scene.Cave; spawn = 2; break;
            case nameof(Loader.Scene.GolemBattle): destination = Loader.Scene.Cave; spawn = 3; break;
            // A Floresta Rosa não tem spawn perto da caverna: sem spawn, o player aparece na frente
            // da passagem que leva de volta (ProgressionManager.TryPlaceNearReturnTransition)
            case nameof(Loader.Scene.PinkForestConectionCave): destination = Loader.Scene.PinkForest; spawn = 99; break;
        }
        if (!destination.HasValue) return;
        foreach (MapTransition t in Object.FindObjectsOfType<MapTransition>())
            if (t.gameObject.scene == scene && t.name == "CavernExitTransition")
                t.Retarget(destination.Value, spawn);
    }

    /// <summary>Tranca todas as saídas da arena enquanto a luta durar: só sai quem morre ou derrota o chefe.</summary>
    private static void LockArena(Scene scene)
    {
        const string message = "Não dá para fugir agora!";
        foreach (MapTransition t in Object.FindObjectsOfType<MapTransition>())
            if (t.gameObject.scene == scene) ProgressLock.Add(t.gameObject, message, ProgressRequirement.NoBossFight);
        foreach (Door d in Object.FindObjectsOfType<Door>())
            if (d.gameObject.scene == scene) ProgressLock.Add(d.gameObject, message, ProgressRequirement.NoBossFight);
        foreach (Stair s in Object.FindObjectsOfType<Stair>())
            if (s.gameObject.scene == scene) ProgressLock.Add(s.gameObject, message, ProgressRequirement.NoBossFight);
    }

    private static void SetupBoss(Scene scene, string objectName, BossId id, int health, bool endsGame,
                                  float aggro, float moveRadius, int maxMinions)
    {
        GameObject boss = FindInScene(scene, objectName);
        if (boss == null)
        {
            Debug.LogWarning($"Chefe '{objectName}' não encontrado em {scene.name}");
            return;
        }

        LockArena(scene);

        if (boss.GetComponent<BossLife>() == null)
        {
            // Antes de AddComponent para que o Awake do BossLife já leia os valores.
            BossLife.PendingConfig = new BossLife.Config { id = id, health = health, endsGame = endsGame };
            boss.AddComponent<BossLife>();
            BossLife.PendingConfig = null;
        }

        if (boss.GetComponent<BossController>() == null)
        {
            BossController controller = boss.AddComponent<BossController>();
            controller.Configure(id, aggro, moveRadius, maxMinions);
        }
    }

    /// <summary>Coloca uma cafeteira (ponto de descanso) perto de um objeto de referência.</summary>
    private static void PlaceCafeteriaNear(Scene scene, GameObject anchor, Vector2 offset)
    {
        if (anchor == null) return;
        Vector3 pos = anchor.transform.position + (Vector3)offset;
        pos.z = 0;
        Cafeteria.Place(scene, pos);
    }

    private static GameObject FindQuestNpc(QuestNpc npc)
    {
        foreach (QuestGiver g in Object.FindObjectsOfType<QuestGiver>())
            if (g.npc == npc) return g.gameObject;
        return null;
    }

    private static GameObject FindSpawnPoint(Scene scene, int index)
    {
        try
        {
            foreach (GameObject go in GameObject.FindGameObjectsWithTag("SpawnPoint" + index))
                if (go.scene == scene) return go;
        }
        catch (UnityException) { }
        return null;
    }

    private static GameObject AddQuestGiver(Scene scene, string npcNameContains, QuestNpc npc)
    {
        foreach (NPCInteraction interaction in Object.FindObjectsOfType<NPCInteraction>())
        {
            if (interaction.gameObject.scene != scene) continue;
            Transform npcRoot = FindAncestorNamed(interaction.transform, npcNameContains);
            if (npcRoot == null) continue;

            QuestGiver giver = interaction.GetComponent<QuestGiver>();
            if (giver == null) giver = interaction.gameObject.AddComponent<QuestGiver>();
            giver.npc = npc;
            RouteInteractionThroughNpc(npcRoot, interaction);
            QuestMarker.Attach(npcRoot.gameObject, npc);
            return npcRoot.gameObject;
        }
        Debug.LogWarning($"NPC '{npcNameContains}' não encontrado em {scene.name}");
        return null;
    }

    /// <summary>
    /// Alguns NPCs (ex.: Laura) tinham o evento de interação ligado direto no
    /// NPCDialogue.StartConversation, sem checar a distância: apertar E em qualquer lugar
    /// abria a conversa, e junto com a fala da quest apareciam duas conversas.
    /// Aqui o evento passa a chamar NPCInteraction.Interact (que checa distância e quest).
    /// </summary>
    private static void RouteInteractionThroughNpc(Transform npcRoot, NPCInteraction interaction)
    {
        foreach (GameEventListener listener in npcRoot.GetComponentsInChildren<GameEventListener>(true))
        {
            bool rerouted = false;
            for (int i = 0; i < listener.response.GetPersistentEventCount(); i++)
            {
                if (listener.response.GetPersistentMethodName(i) != "StartConversation") continue;
                listener.response.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
                rerouted = true;
            }
            if (rerouted) listener.response.AddListener((sender, data) => interaction.Interact());
        }
    }

    private static void SpawnRonalda(Scene scene, GameObject laura)
    {
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (laura == null || assets == null || assets.ronaldaPrefab == null) return;
        if (FindInScene(scene, "Ronalda") != null) return;

        // Célula livre do grid (nada de ficar sobreposta a árvore/objeto, o que fazia ela "piscar")
        Vector3 pos = Cafeteria.FindFreeCell(scene, laura.transform.position + (Vector3)assets.ronaldaOffsetFromLaura, false, false);
        GameObject ronalda = Object.Instantiate(assets.ronaldaPrefab, pos, Quaternion.identity);
        ronalda.name = "Ronalda";
        SceneManager.MoveGameObjectToScene(ronalda, scene);

        NPCInteraction interaction = ronalda.GetComponentInChildren<NPCInteraction>();
        if (interaction != null)
            interaction.gameObject.AddComponent<QuestGiver>().npc = QuestNpc.Ronalda;
        QuestMarker.Attach(ronalda, QuestNpc.Ronalda);
    }

    /// <summary>Gabriela (missão dos orbes azuis) numa sala de aula: a da porta de baixo à direita.</summary>
    private static void SpawnGabriela(Scene scene)
    {
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets == null || assets.gabrielaPrefab == null || FindInScene(scene, "Gabriela") != null) return;

        Vector3 desired = Vector3.zero;
        bool found = false;
        foreach (MapTransition t in Object.FindObjectsOfType<MapTransition>())
            if (t.gameObject.scene == scene && t.name == "SchoolExitTransition (2)")
            {
                desired = t.transform.position + new Vector3(0, 4.5f, 0);
                found = true;
            }
        if (!found) return;

        Vector3 pos = Cafeteria.FindFreeCell(scene, desired, false, false);
        GameObject gabriela = Object.Instantiate(assets.gabrielaPrefab, pos, Quaternion.identity);
        gabriela.name = "Gabriela";
        gabriela.SetActive(true); // o prefab variante está salvo desativado
        SceneManager.MoveGameObjectToScene(gabriela, scene);
        AttachQuest(gabriela, QuestNpc.Gabriela);
    }

    /// <summary>Durante a missão da Gabriela, o Marcelo está cercado de slimes no Campus Leste.</summary>
    private static void SpawnMarceloInCampus(Scene scene)
    {
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (GameProgress.Data.gabrielaStep != GabrielaStep.FindMarcelo) return;
        if (assets == null || assets.marceloPrefab == null) return;

        // No caminho da Laura até a caverna, longe o bastante da Laura (a luta não pode cair em cima dela)
        GameObject laura = FindQuestNpc(QuestNpc.Laura);
        Vector3 from = laura != null ? laura.transform.position : Vector3.zero;
        Vector3 cave = from + Vector3.right * 10f;
        foreach (MapTransition t in Object.FindObjectsOfType<MapTransition>())
            if (t.gameObject.scene == scene && t.Destination == Loader.Scene.Cave) cave = t.transform.position;
        Vector3 dir = (cave - from).normalized;
        Vector3 pos = Cafeteria.FindFreeCell(scene, from + dir * 10f, false, false);
        foreach (float distance in new[] { 10f, 13f, 8f, 16f, 19f })
        {
            Vector3 candidate = Cafeteria.FindFreeCell(scene, from + dir * distance, false, false);
            bool onMesh = UnityEngine.AI.NavMesh.SamplePosition(candidate, out _, 1f, UnityEngine.AI.NavMesh.AllAreas);
            if (Vector2.Distance(candidate, from) >= 6f && onMesh) { pos = candidate; break; }
        }
        GameObject marcelo = Object.Instantiate(assets.marceloPrefab, pos, Quaternion.identity);
        marcelo.name = "Marcelo";
        marcelo.SetActive(true); // o prefab variante está salvo desativado
        SceneManager.MoveGameObjectToScene(marcelo, scene);
        AttachQuest(marcelo, QuestNpc.Marcelo);
        MarceloRescue.SpawnSlimes(scene, pos);
    }

    /// <summary>Otton na Caverna, perto da entrada: missão de slimes que dá um orbe.</summary>
    private static void SpawnOtton(Scene scene)
    {
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets == null || assets.ottoPrefab == null || FindInScene(scene, "Otton") != null) return;
        GameObject spawn = FindSpawnPoint(scene, 1);
        if (spawn == null) return;
        Vector3 pos = Cafeteria.FindFreeCell(scene, spawn.transform.position + new Vector3(4.5f, 3.5f, 0f), false, false);
        GameObject otton = Object.Instantiate(assets.ottoPrefab, pos, Quaternion.identity);
        otton.name = "Otton";
        otton.SetActive(true);
        SceneManager.MoveGameObjectToScene(otton, scene);
        AttachQuest(otton, QuestNpc.Otton);
    }

    /// <summary>
    /// Poucos slimes espalhados pela Caverna, em pontos alcançáveis do NavMesh, longe da entrada,
    /// da cafeteira, dos NPCs e das portas (sem amontoar num lugar só).
    /// </summary>
    private static void ScatterSlimes(Scene scene, int count)
    {
        ProgressionAssets assets = ProgressionAssets.Instance;
        GameObject spawn = FindSpawnPoint(scene, 1);
        if (assets == null || assets.slimePrefab == null || spawn == null) return;

        Vector3 start = spawn.transform.position;
        if (!UnityEngine.AI.NavMesh.SamplePosition(start, out UnityEngine.AI.NavMeshHit startHit, 3f, UnityEngine.AI.NavMesh.AllAreas)) return;

        var avoid = new System.Collections.Generic.List<Vector3> { start };
        foreach (Cafeteria c in Object.FindObjectsOfType<Cafeteria>()) avoid.Add(c.transform.position);
        foreach (NPCInteraction n in Object.FindObjectsOfType<NPCInteraction>()) if (n.gameObject.scene == scene) avoid.Add(n.transform.position);
        foreach (MapTransition t in Object.FindObjectsOfType<MapTransition>())
            if (t.gameObject.scene == scene)
            {
                Collider2D col = t.GetComponent<Collider2D>();
                avoid.Add(col != null ? col.bounds.center : t.transform.position);
            }

        // Só na área jogável: em volta das portas (há pedaços de malha soltos fora da caverna)
        Bounds playable = new Bounds(avoid[0], Vector3.one * 6f);
        foreach (Vector3 a in avoid) playable.Encapsulate(a);
        playable.Expand(8f);

        var chosen = new System.Collections.Generic.List<Vector3>();
        Vector3[] verts = UnityEngine.AI.NavMesh.CalculateTriangulation().vertices;
        if (verts.Length == 0) return;
        var rng = new System.Random(20240);
        var path = new UnityEngine.AI.NavMeshPath();
        for (int i = 0; i < 900 && chosen.Count < count; i++)
        {
            Vector3 v = verts[rng.Next(verts.Length)];
            Vector3 p = v + new Vector3((float)rng.NextDouble() * 4f - 2f, (float)rng.NextDouble() * 4f - 2f, 0f);
            if (!UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 1f, UnityEngine.AI.NavMesh.AllAreas)) continue;
            if (!playable.Contains(new Vector3(hit.position.x, hit.position.y, playable.center.z))) continue;
            bool ok = true;
            foreach (Vector3 a in avoid) if (Vector2.Distance(a, hit.position) < 8f) { ok = false; break; }
            foreach (Vector3 a in chosen) if (ok && Vector2.Distance(a, hit.position) < 12f) ok = false;
            if (!ok) continue;
            // Só onde o player chega andando (há pedaços de malha soltos fora das paredes)
            if (!UnityEngine.AI.NavMesh.CalculatePath(startHit.position, hit.position, UnityEngine.AI.NavMesh.AllAreas, path) ||
                path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) continue;
            chosen.Add(hit.position);
        }
        for (int i = 0; i < chosen.Count; i++)
        {
            GameObject slime = Object.Instantiate(assets.slimePrefab, new Vector3(chosen[i].x, chosen[i].y, 0f), Quaternion.identity);
            slime.name = "Slime da Caverna " + (i + 1);
            SceneManager.MoveGameObjectToScene(slime, scene);
        }
        Debug.Log($"Caverna: {chosen.Count} slimes espalhados");
    }

    /// <summary>Caverna dos Slimes: menos slimes (a concentração pesava) — mantém uma fração, sempre os mesmos.</summary>
    private static void ThinSlimes(Scene scene, float keep)
    {
        int kept = 0, removed = 0, i = 0;
        foreach (EnemyMovement e in Object.FindObjectsOfType<EnemyMovement>())
        {
            if (e.gameObject.scene != scene || e is SoldierBeeMovement) continue;
            if (!e.name.Contains("Slime")) continue;
            // Espalha o corte por igual (não remove um bloco de vizinhos)
            bool stays = (i * 7919 % 100) < keep * 100f;
            i++;
            if (stays) { kept++; continue; }
            e.gameObject.SetActive(false);
            removed++;
        }
        Debug.Log($"Caverna dos Slimes: {kept} slimes ativos, {removed} removidos");
    }

    private static void AttachQuest(GameObject npcRoot, QuestNpc npc)
    {
        NPCInteraction interaction = npcRoot.GetComponentInChildren<NPCInteraction>();
        if (interaction != null)
        {
            QuestGiver giver = interaction.GetComponent<QuestGiver>();
            if (giver == null) giver = interaction.gameObject.AddComponent<QuestGiver>();
            giver.npc = npc;
            RouteInteractionThroughNpc(npcRoot.transform, interaction);
        }
        QuestMarker.Attach(npcRoot, npc);
    }

    private static System.Collections.Generic.List<ProgressLock> LockTransitions(Scene scene, string message, Loader.Scene[] destinations, params ProgressRequirement[] reqs)
    {
        var locks = new System.Collections.Generic.List<ProgressLock>();
        foreach (MapTransition t in Object.FindObjectsOfType<MapTransition>())
        {
            if (t.gameObject.scene != scene) continue;
            if (System.Array.IndexOf(destinations, t.Destination) < 0) continue;
            locks.Add(ProgressLock.Add(t.gameObject, message, reqs));
        }
        foreach (Door d in Object.FindObjectsOfType<Door>())
        {
            if (d.gameObject.scene != scene) continue;
            if (System.Array.IndexOf(destinations, d.Destination) < 0) continue;
            locks.Add(ProgressLock.Add(d.gameObject, message, reqs));
        }
        return locks;
    }

    /// <summary>Coloca a espada na sala do diretor (sala do meio), se o player ainda não a pegou.</summary>
    private static void SpawnSword(Scene scene)
    {
        if (GameProgress.HasSword) return;
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets == null || assets.swordPrefab == null) return;

        GameObject sword = Object.Instantiate(assets.swordPrefab, (Vector3)assets.swordPosition, Quaternion.identity);
        sword.name = "DirectorSword";
        SceneManager.MoveGameObjectToScene(sword, scene);

        // Remove a interação antiga (SwordInteractable do Tutorial) e usa a coleta por contato.
        foreach (SwordInteractable old in sword.GetComponentsInChildren<SwordInteractable>(true))
            Object.DestroyImmediate(old);
        foreach (GameEventListener listener in sword.GetComponentsInChildren<GameEventListener>(true))
            Object.DestroyImmediate(listener.gameObject);
        foreach (Collider2D c in sword.GetComponentsInChildren<Collider2D>(true))
            Object.DestroyImmediate(c);

        sword.AddComponent<SwordPickup>();
    }

    /// <summary>Pedras que bloqueiam fisicamente a passagem até serem empurradas com o Núcleo do Golem.</summary>
    private static void PlaceRocks(Scene scene, Loader.Scene destination, string saveKey)
    {
        foreach (MapTransition t in Object.FindObjectsOfType<MapTransition>())
            if (t.gameObject.scene == scene && t.Destination == destination)
                PushableRocks.Place(scene, t, saveKey);
    }

    private static void LockStairsToDungeon(Scene scene)
    {
        foreach (Stair stair in Object.FindObjectsOfType<Stair>())
        {
            if (stair.gameObject.scene != scene) continue;
            if (stair.Destination != Loader.Scene.UndergroundDungeon) continue;

            ProgressLock.Add(stair.gameObject,
                "Uma energia estranha vem deste buraco...",
                ProgressRequirement.CampusBossesDefeated);
        }
    }

    private static Transform FindAncestorNamed(Transform t, string nameContains)
    {
        for (; t != null; t = t.parent)
            if (t.name.Contains(nameContains)) return t;
        return null;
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
