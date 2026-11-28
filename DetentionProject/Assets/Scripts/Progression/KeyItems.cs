using System.Collections.Generic;
using UnityEngine;

public enum KeyItem
{
    Sword,
    Coffee,
    CandyBag,
    Pudim,
    Amulet,
    GolemCore,
    HoneyCrown,
    DragonSkull
}

/// <summary>
/// Itens-chave (TCC 3.2.4 e 3.4.19): ficam em posições fixas na Carteira e cada um
/// tem um momento próprio para ser obtido. Grant() registra o item e mostra o aviso de item novo.
/// </summary>
public static class KeyItems
{
    public class Info
    {
        public string name;
        public string description;
        public string effect;
        public string whereHint; // dica quando ainda não foi obtido (sem spoiler)
        public string spriteSheet;
        public string spriteName;
        public Rect rawRect;     // recorte justo do desenho (os sprites têm muita margem transparente)
    }

    public static readonly KeyItem[] Order =
    {
        KeyItem.Sword, KeyItem.Coffee, KeyItem.CandyBag, KeyItem.Pudim,
        KeyItem.Amulet, KeyItem.GolemCore, KeyItem.HoneyCrown, KeyItem.DragonSkull
    };

    private static readonly Dictionary<KeyItem, Info> infos = new Dictionary<KeyItem, Info>
    {
        { KeyItem.Sword, new Info { name = "Espada", description = "Uma espada antiga, largada no chão da sala do diretor.",
            effect = "Permite atacar.", whereHint = "Alguém comentou sobre a sala do diretor...",
            spriteSheet = "Sprites/Items/Weapons", rawRect = new Rect(2, 70, 28, 4) } },
        { KeyItem.Coffee, new Info { name = "Caneca de Café", description = "O santo suco dos estudantes, te permite lutar mais um pouco quando as coisas ficam difíceis.",
            effect = "Recupera vida. As cargas voltam ao descansar numa cafeteira.", whereHint = "Talvez alguém no campus precise de ajuda.",
            spriteSheet = "Sprites/Items/Items", rawRect = new Rect(20, 162, 10, 11) } },
        { KeyItem.CandyBag, new Info { name = "Saco de Balas", description = "O saco de balas da Laura. Ainda tem umas balas grudadas de gosma.",
            effect = "Item de missão.", whereHint = "Algo se perdeu numa caverna...",
            spriteSheet = "Sprites/Items/item_icons", rawRect = new Rect(48, 145, 15, 14) } },
        { KeyItem.Pudim, new Info { name = "Prato de Pudim", description = "Uma sobremesa lendária.",
            effect = "Seu grande nível de açúcar aumenta permanentemente a velocidade.", whereHint = "Alguém está fazendo experimentos estranhos...",
            spriteSheet = "Sprites/Items/Items", rawRect = new Rect(65, 160, 16, 15) } },
        { KeyItem.Amulet, new Info { name = "Amuleto do Piromante", description = "Perdido por um aluno piromante chamado Laércio.",
            effect = "Desbloqueia a bola de fogo.", whereHint = "Alguém no campus oeste achou algo...",
            spriteSheet = "Sprites/Items/Items", rawRect = new Rect(113, 65, 16, 15) } },
        { KeyItem.GolemCore, new Info { name = "Núcleo do Golem", description = "Dizem que ao segurá-lo, o usuário sofre um forte aumento em sua força.",
            effect = "Permite empurrar pedras e liberar áreas antes inacessíveis.", whereHint = "Algo muito antigo dorme numa caverna.",
            spriteSheet = "Sprites/Items/Items", rawRect = new Rect(115, 163, 10, 10) } },
        { KeyItem.HoneyCrown, new Info { name = "Coroa de Favos", description = "Coroa uma vez usada por vossa majestade, ainda contém alguns feromônios.",
            effect = "Recupera vida a cada inimigo derrotado.", whereHint = "Um zumbido forte vem de uma floresta...",
            spriteSheet = "Sprites/Items/Items", rawRect = new Rect(58, 63, 28, 13) } },
        { KeyItem.DragonSkull, new Info { name = "Crânio de Dragão", description = "O portador emana um odor heroico.",
            effect = "Nenhum. Só glória.", whereHint = "???",
            spriteSheet = "Sprites/Items/Items", rawRect = new Rect(16, 15, 16, 18) } },
    };

    private static readonly Dictionary<KeyItem, Sprite> spriteCache = new Dictionary<KeyItem, Sprite>();

    public static Info Get(KeyItem item) => infos[item];

    public static Sprite GetSprite(KeyItem item)
    {
        if (spriteCache.TryGetValue(item, out Sprite cached) && cached != null) return cached;
        Info info = infos[item];
        Sprite sprite = null;

        if (info.rawRect.width > 0)
        {
            Texture2D tex = Resources.Load<Texture2D>(info.spriteSheet);
            if (tex != null) sprite = Sprite.Create(tex, info.rawRect, new Vector2(0.5f, 0.5f), 16f);
        }
        else
        {
            foreach (Sprite s in Resources.LoadAll<Sprite>(info.spriteSheet))
                if (s.name == info.spriteName) { sprite = s; break; }
        }

        spriteCache[item] = sprite;
        return sprite;
    }

    public static bool Has(KeyItem item)
    {
        ProgressData d = GameProgress.Data;
        switch (item)
        {
            case KeyItem.Sword: return GameProgress.HasSword;
            case KeyItem.Coffee: return d.hasCoffee;
            case KeyItem.CandyBag: return d.hasCandyBag;
            case KeyItem.Pudim: return d.hasPudim;
            case KeyItem.Amulet: return d.hasAmulet;
            case KeyItem.GolemCore: return d.hasGolemCore;
            case KeyItem.HoneyCrown: return d.hasHoneyCrown;
            case KeyItem.DragonSkull: return d.hasDragonSkull;
        }
        return false;
    }

    /// <summary>Item já passou pela mão do player (ex.: saco de balas entregue).</summary>
    public static bool WasDelivered(KeyItem item) =>
        item == KeyItem.CandyBag && GameProgress.Data.lauraQuest == QuestState.Done;

    /// <summary>Dá o item ao player e mostra o aviso de item novo.</summary>
    public static void Grant(KeyItem item, bool showPopup = true)
    {
        ProgressData d = GameProgress.Data;
        switch (item)
        {
            case KeyItem.Sword: SaveManager.SavePlayerData(new PlayerData(null, true)); break;
            case KeyItem.Coffee:
                d.hasCoffee = true;
                d.coffeeCharges = GameProgress.CoffeeMaxCharges;
                break;
            case KeyItem.CandyBag: d.hasCandyBag = true; break;
            case KeyItem.Pudim: d.hasPudim = true; break;
            case KeyItem.Amulet: d.hasAmulet = true; break;
            case KeyItem.GolemCore: d.hasGolemCore = true; break;
            case KeyItem.HoneyCrown: d.hasHoneyCrown = true; break;
            case KeyItem.DragonSkull: d.hasDragonSkull = true; break;
        }
        GameProgress.Save();

        if (showPopup)
        {
            // Mensagem simples (sem caixa de item novo); itens usáveis dizem como usar
            Info info = infos[item];
            string message = $"Você obteve: {info.name}";
            if (item == KeyItem.Sword)
                message += GamepadSupport.Prompt(
                    "\nClique com o botão esquerdo para atacar. A espada mira no mouse.",
                    "\nAperte RB para atacar. Mire com o analógico direito.");
            else if (item == KeyItem.Coffee)
                message += $"\nAperte {GamepadSupport.UseItemKey} para beber e recuperar vida.";
            else if (item == KeyItem.Amulet)
                message += $"\nAperte {GamepadSupport.Prompt("X", "RT")} para lançar uma bola de fogo.";
            else
                message += "\n" + info.effect;
            GameUI.Instance.ShowMessage(message, 4.5f);
        }
    }
}
