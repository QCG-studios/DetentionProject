using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum ChestReward { Honey, Coffee, Bottle }

/// <summary>
/// Baú com melhoria permanente (o prefab Chest que já existia): mel (+2 de vida), café (+1 carga)
/// ou garrafa (+20 de fôlego). Cada baú tem um id salvo no progresso e só dá o prêmio uma vez.
/// </summary>
public class TreasureChest : MonoBehaviour
{
    private string id;
    private ChestReward reward;
    private Chest chest;
    private TextMeshPro prompt;
    private static Sprite bottle;

    public static TreasureChest Place(Scene scene, string id, ChestReward reward, Vector2 position)
    {
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets == null || assets.chestPrefab == null) return null;
        GameObject go = Instantiate(assets.chestPrefab, position, Quaternion.identity);
        go.name = "Bau (" + id + ")";
        SceneManager.MoveGameObjectToScene(go, scene);

        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        SpriteRenderer psr = player != null ? player.GetComponent<SpriteRenderer>() : null;
        if (sr != null && psr != null) { sr.sortingLayerID = psr.sortingLayerID; sr.sortingOrder = psr.sortingOrder; }

        TreasureChest t = go.AddComponent<TreasureChest>();
        t.id = id;
        t.reward = reward;
        t.chest = go.GetComponent<Chest>();
        if (GameProgress.Data.openedChests.Contains(id)) t.chest.SetAlreadyOpen();
        else
        {
            t.chest.Opened += () => t.StartCoroutine(t.Give());
            t.BuildPrompt(sr);
            BossFx.AddLight(go, new Color(1f, 0.82f, 0.45f), 0.55f, 2f);
        }
        return t;
    }

    private void BuildPrompt(SpriteRenderer sr)
    {
        GameObject text = new GameObject("Prompt");
        text.transform.SetParent(transform, false);
        text.transform.localPosition = new Vector3(0, 1.1f, 0);
        prompt = text.AddComponent<TextMeshPro>();
        prompt.font = GameFont.Asset;
        prompt.fontSize = 3.2f;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.rectTransform.sizeDelta = new Vector2(6, 1);
        prompt.color = new Color(1f, 0.9f, 0.7f);
        if (sr != null)
        {
            prompt.renderer.sortingLayerID = sr.sortingLayerID;
            prompt.renderer.sortingOrder = sr.sortingOrder + 100;
        }
        text.SetActive(false);
    }

    private void Update()
    {
        if (prompt == null) return;
        bool show = chest != null && chest.CanOpen && !GameUI.IsAnyModalOpen;
        if (prompt.gameObject.activeSelf != show) prompt.gameObject.SetActive(show);
        if (show) prompt.text = $"[{GamepadSupport.InteractKey}] Abrir";
    }

    private IEnumerator Give()
    {
        if (GameProgress.Data.openedChests.Contains(id)) yield break;
        ProgressData d = GameProgress.Data;
        d.openedChests.Add(id);
        GameAudio.Chest();
        HitFx.Burst(transform.position + Vector3.up * 0.4f, new Color(1f, 0.85f, 0.4f), 14, 3.5f, 3f);

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        PlayerStamina stamina = player != null ? player.GetComponent<PlayerStamina>() : null;
        ItemCutscene.Entry entry = new ItemCutscene.Entry();
        switch (reward)
        {
            case ChestReward.Honey:
                d.bonusHealth += 2;
                entry.sprite = HoneyDrop.Sprite;
                entry.name = "Pote de Mel";
                entry.description = "Um pote de mel bem fechado. Cada colherada dá mais disposição.";
                entry.effect = "Vida máxima +2.";
                break;
            case ChestReward.Coffee:
                d.bonusCoffee += 1;
                if (d.hasCoffee) d.coffeeCharges++;
                entry.sprite = KeyItems.GetSprite(KeyItem.Coffee);
                entry.name = "Café Extra";
                entry.description = "Um pacote de café moído na hora. Rende mais um gole.";
                entry.effect = "A caneca de café ganha mais uma carga.";
                break;
            case ChestReward.Bottle:
                d.bonusStamina += 20;
                entry.sprite = Bottle;
                entry.name = "Garrafa Gelada";
                entry.description = "Uma garrafa que alguém esqueceu. Refresca na hora.";
                entry.effect = "Fôlego máximo +20.";
                break;
        }
        GameProgress.Save();
        yield return new WaitForSeconds(0.45f);
        ItemCutscene.Play(entry, transform.position + Vector3.up * 0.2f);
        while (ItemCutscene.IsPlaying) yield return null;
        if (life != null)
        {
            if (reward == ChestReward.Honey) life.Heal(2);
            life.BroadcastHealth();
        }
        if (stamina != null && reward == ChestReward.Bottle) stamina.Refill();
    }

    private static Sprite Bottle
    {
        get
        {
            if (bottle == null)
            {
                Texture2D tex = Resources.Load<Texture2D>("Sprites/Items/item_icons");
                if (tex != null) bottle = Sprite.Create(tex, new Rect(3, 144, 10, 16), new Vector2(0.5f, 0.5f), 16f);
            }
            return bottle;
        }
    }
}
