using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;

/// <summary>
/// Espada na sala do diretor (sala do meio dos Interiores da escola, revirada pelo DirectorOffice).
/// Ao entrar na sala pela primeira vez toca uma pequena cutscene: barras de cinema,
/// câmera passeia pela sala revirada até a espada e o personagem comenta. Depois é só encostar nela.
/// Criado pelo SceneRules.
/// </summary>
public class SwordPickup : MonoBehaviour
{
    public float cutsceneTriggerDistance = 6.5f;

    private bool playingCutscene;
    private bool pickedUp;
    private float bobTime;
    private Vector3 basePos;

    private void Start()
    {
        basePos = transform.position;
        CircleCollider2D trigger = gameObject.AddComponent<CircleCollider2D>();
        trigger.isTrigger = true;
        trigger.radius = 0.8f;
        if (GetComponent<Rigidbody2D>() == null)
        {
            Rigidbody2D rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.useFullKinematicContacts = true;
        }
    }

    private void Update()
    {
        // Leve flutuação para chamar atenção
        bobTime += Time.deltaTime;
        transform.position = basePos + Vector3.up * Mathf.Sin(bobTime * 2f) * 0.08f;

        if (playingCutscene || pickedUp || GameProgress.Data.swordCutsceneSeen) return;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null && Vector2.Distance(player.transform.position, basePos) <= cutsceneTriggerDistance)
            StartCoroutine(Cutscene(player));
    }

    private IEnumerator Cutscene(GameObject player)
    {
        playingCutscene = true;
        PlayerLife life = player.GetComponent<PlayerLife>();
        PlayerInputReader input = life != null ? life.input : null;
        if (input != null) input.DisablePlayerAction();

        Rigidbody2D prb = player.GetComponent<Rigidbody2D>();
        if (prb != null && prb.bodyType == RigidbodyType2D.Dynamic) prb.velocity = Vector2.zero;

        GameUI.Instance.SetLetterbox(true);

        // Câmera passeia pela sala revirada (esquerda -> direita) e termina na espada
        List<CinemachineVirtualCamera> cams = new List<CinemachineVirtualCamera>(FindObjectsOfType<CinemachineVirtualCamera>());
        GameObject focus = new GameObject("CutsceneFocus");
        focus.transform.position = player.transform.position;
        foreach (CinemachineVirtualCamera cam in cams) cam.Follow = focus.transform;

        Vector3 left = new Vector3(-21f, 45.5f, 0), right = new Vector3(-10f, 45.5f, 0);
        yield return MoveFocus(focus.transform, left, 1.2f);
        bool done = false;
        GameUI.Instance.ShowDialogue("Você", new List<string>
        {
            "Então essa é a sala do diretor... o que aconteceu aqui?",
        }, () => done = true);
        StartCoroutine(MoveFocus(focus.transform, right, 2.5f));
        while (!done) yield return null;
        if (input != null) input.DisablePlayerAction();

        yield return MoveFocus(focus.transform, basePos, 1f);
        done = false;
        GameUI.Instance.ShowDialogue("Você", new List<string>
        {
            "Cadeiras jogadas, papéis por todo lado... parece que alguém brigou aqui dentro.",
            "E aquilo ali no chão... é uma espada?",
        }, () => done = true);
        // ShowDialogue reativa os controles ao terminar; mantemos desligados até o fim da cutscene
        while (!done) yield return null;
        if (input != null) input.DisablePlayerAction();

        // Volta a câmera para o player
        foreach (CinemachineVirtualCamera cam in cams)
            if (cam != null) cam.Follow = player.transform;
        Destroy(focus);
        yield return new WaitForSeconds(0.8f);

        GameUI.Instance.SetLetterbox(false);
        GameProgress.Data.swordCutsceneSeen = true;
        GameProgress.Save();
        if (input != null) input.EnablePlayerAction();
        GameUI.Instance.ShowMessage("Pegue a espada.", 2.5f);
        playingCutscene = false;
    }

    private static IEnumerator MoveFocus(Transform focus, Vector3 target, float time)
    {
        Vector3 start = focus.position;
        for (float t = 0; t < time && focus != null; t += Time.deltaTime)
        {
            focus.position = Vector3.Lerp(start, target, Mathf.SmoothStep(0, 1, t / time));
            yield return null;
        }
        if (focus != null) focus.position = target;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (pickedUp || playingCutscene || !other.CompareTag("Player")) return;
        PickUp(other.gameObject);
    }

    private void PickUp(GameObject player)
    {
        pickedUp = true;

        SaveManager.SavePlayerData(new PlayerData(null, true));
        PlayerLoader loader = player.GetComponentInChildren<PlayerLoader>(true);
        if (loader != null && loader.activeWeapon != null) loader.activeWeapon.SetActive(true);

        ProgressData d = GameProgress.Data;
        d.swordCutsceneSeen = true;
        GameProgress.Save();

        GameUI.Instance.ShowMessage($"Você obteve: Espada!\n{GamepadSupport.Prompt("Clique", "RB")} para atacar.", 3.5f);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(3f, 0.3f);
        Destroy(gameObject);
    }
}
