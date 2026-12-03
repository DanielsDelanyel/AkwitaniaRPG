using System.Collections.Generic;
using UnityEngine;

// ROZMOWA Z TAJEMNICZYM HANDLARZEM W OBOZIE (tryb Wyniszczenie).
// Powitanie -> "Pokaz, co masz" (stale ulepszenia za okruchy esencji)
//           -> "Opowiedz mi o tej krainie" (losowa ciekawostka)
//           -> "Bywaj."
// Zakupy dzieja sie w zwyklym oknie dialogu: kazde ulepszenie to jedna opcja.
//
// Ustawienie: dodaj na handlarza w scenie obozu (obok NPCInteraction i NPCStats),
// przypisz plik Handlarz_Oboz. W obozie NIE ustawiaj mu zawodu "Kupiec" w NPCStats -
// tu sprzedaje tylko ulepszenia; zwyklym towarem handluje miedzy komnatami.
[RequireComponent(typeof(NPCInteraction))]
public class CampMerchantTalk : MonoBehaviour
{
    public CampMerchantData data;

    private NPCInteraction interaction;
    private DialogueNode rootNode;
    private DialogueNode shopNode;
    private DialogueNode loreNode;
    private int lastLore = -1;

    void Start()
    {
        interaction = GetComponent<NPCInteraction>();
        if (data == null)
        {
            Debug.LogWarning("CampMerchantTalk: brak pliku Handlarz_Oboz.");
            return;
        }

        rootNode = ScriptableObject.CreateInstance<DialogueNode>();
        shopNode = ScriptableObject.CreateInstance<DialogueNode>();
        loreNode = ScriptableObject.CreateInstance<DialogueNode>();
        rootNode.name = "Handlarz_root"; shopNode.name = "Handlarz_sklep"; loreNode.name = "Handlarz_lore";

        BuildRoot();
        BuildLore();
        BuildShop(null);

        interaction.startingNodeIfFlag = null;
        interaction.startingNode = rootNode;
    }

    void OnDestroy()
    {
        if (rootNode != null) Destroy(rootNode);
        if (shopNode != null) Destroy(shopNode);
        if (loreNode != null) Destroy(loreNode);
    }

    // ===============================================================
    // WEZLY ROZMOWY
    // ===============================================================
    private void BuildRoot()
    {
        rootNode.npcText = Pick(data.greetings, "...");

        DialogueOption shop = new DialogueOption { text = data.optionShop, nextNode = shopNode };
        shop.onChosen = () => BuildShop(null);   // swieza lista cen przy kazdym wejsciu

        DialogueOption lore = new DialogueOption { text = data.optionLore, nextNode = loreNode };
        lore.onChosen = BuildLore;               // nowa ciekawostka przy kazdym pytaniu

        rootNode.options = new DialogueOption[]
        {
            shop,
            lore,
            new DialogueOption { text = data.optionBye, nextNode = null }
        };
    }

    private void BuildLore()
    {
        int count = data.landLore.Count;
        string text = "...";
        if (count > 0)
        {
            int i = Random.Range(0, count);
            if (count > 1 && i == lastLore) i = (i + 1) % count;
            lastLore = i;
            text = data.landLore[i];
        }

        loreNode.npcText = text;
        loreNode.options = new DialogueOption[]
        {
            new DialogueOption { text = data.optionBack, nextNode = rootNode },
            new DialogueOption { text = data.optionBye, nextNode = null }
        };
    }

    // message = odpowiedz handlarza po probie zakupu (null = zwykle powitanie sklepu)
    private void BuildShop(string message)
    {
        string intro = data.shopIntro.Replace("{okruchy}", MetaProgress.EssenceText(MetaProgress.PermanentCurrency));
        shopNode.npcText = string.IsNullOrEmpty(message) ? intro : message + "\n\n" + intro;

        List<DialogueOption> options = new List<DialogueOption>();
        foreach (CampMerchantData.Upgrade u in data.upgrades)
        {
            if (u == null || string.IsNullOrEmpty(u.id)) continue;
            CampMerchantData.Upgrade up = u;   // kopia dla lambdy

            DialogueOption opt = new DialogueOption { text = OptionText(up), nextNode = shopNode };
            opt.onChosen = () => TryBuy(up);
            options.Add(opt);
        }

        options.Add(new DialogueOption { text = data.optionBack, nextNode = rootNode });
        options.Add(new DialogueOption { text = data.optionBye, nextNode = null });
        shopNode.options = options.ToArray();
    }

    private string OptionText(CampMerchantData.Upgrade u)
    {
        int level = MetaProgress.GetUpgradeLevel(u.id);
        string levelText = u.maxLevel > 1 ? $" ({level}/{u.maxLevel})" : "";

        if (level >= u.maxLevel)
            return $"{u.displayName}{levelText} \u2013 kupione";

        int cost = u.CostForLevel(level);
        string desc = string.IsNullOrEmpty(u.description) ? "" : $": {u.description}";
        return $"{u.displayName}{levelText} \u2013 {MetaProgress.EssenceText(cost)}{desc}";
    }

    // ===============================================================
    // ZAKUP
    // ===============================================================
    private void TryBuy(CampMerchantData.Upgrade u)
    {
        int level = MetaProgress.GetUpgradeLevel(u.id);
        if (level >= u.maxLevel) { BuildShop(data.maxedText); return; }

        int cost = u.CostForLevel(level);
        int have = MetaProgress.PermanentCurrency;
        if (!MetaProgress.TrySpendCurrency(cost))
        {
            BuildShop(data.tooPoorText.Replace("{brakuje}", MetaProgress.EssenceText(cost - have)));
            return;
        }

        MetaProgress.SetUpgradeLevel(u.id, level + 1);
        if (u.effect == CampMerchantData.UpgradeEffect.UnlockFlag && !string.IsNullOrEmpty(u.unlockFlag))
            MetaProgress.SetFlag(u.unlockFlag);

        PlayerNotice.Show($"{u.displayName}: poziom {level + 1}");
        BuildShop(data.boughtText);
    }

    private static string Pick(List<string> list, string fallback)
    {
        if (list == null || list.Count == 0) return fallback;
        return list[Random.Range(0, list.Count)];
    }
}
