using System.Collections.Generic;
using UnityEngine;

// TOWAR HANDLARZA MIEDZY KOMNATAMI (tryb Wyniszczenie).
// Przy kazdym pojawieniu sie komnaty handlarza towar losuje sie od nowa z tabeli lupow,
// z premia za glebokosc biegu (te sama co lup z wrogow i nagrody), wiec im dalej,
// tym wiecej rzadkich i epickich rzeczy. Ceny rosna z glebokoscia.
//
// Ustawienie: na handlarzu w prefabie komnaty handlarza, obok NPCStats (zawod "Kupiec"
// i NPCInteraction z handlem). Pole Shop Items w NPCStats moze zostac puste -
// ten skrypt je wypelnia.
[RequireComponent(typeof(NPCStats))]
public class RunMerchantStock : MonoBehaviour
{
    [Header("Towar")]
    [Tooltip("Z czego losujemy towar (zwykle ta sama tabela co nagrody, albo osobna 'Handlarz_Las').")]
    public LootTable stockTable;
    [Tooltip("Ile roznych przedmiotow na polce (min, max).")]
    public Vector2Int stockCount = new Vector2Int(5, 8);
    [Tooltip("Zawsze na polce, niezaleznie od losowania (np. mikstury leczenia).")]
    public ItemData[] alwaysInStock;
    [Tooltip("Handlarz ma troche lepszy towar niz zwykla nagroda.")]
    public float extraRarityBoost = 0.3f;

    [Header("Ceny")]
    [Tooltip("O ile drozeje za kazda komnate biegu (0.03 = +3%).")]
    public float pricePerRoom = 0.03f;
    [Tooltip("O ile drozeje za kazde okrazenie lasu.")]
    public float pricePerLoop = 0.3f;

    void Start()
    {
        NPCStats npc = GetComponent<NPCStats>();
        List<ItemData> stock = new List<ItemData>();

        if (alwaysInStock != null)
            foreach (ItemData it in alwaysInStock)
                if (it != null && !stock.Contains(it)) stock.Add(it);

        RunManager rm = RunManager.instance;
        float boost = (rm != null ? rm.RarityBoost() : 0f) + extraRarityBoost;
        ItemRarity max = rm != null ? rm.MaxRarity() : ItemRarity.Legendary;

        if (stockTable != null)
        {
            int target = stock.Count + Random.Range(stockCount.x, stockCount.y + 1);
            int guard = 0;
            while (stock.Count < target && guard++ < 40)
            {
                foreach (LootResult r in stockTable.Roll(boost, max))
                {
                    if (r.item == null || stock.Contains(r.item)) continue;   // bez powtorek na polce
                    stock.Add(r.item);
                    if (stock.Count >= target) break;
                }
            }
        }
        else Debug.LogWarning($"RunMerchantStock na '{name}': brak Stock Table - handlarz ma tylko Always In Stock.");

        npc.shopItems = stock.ToArray();
        npc.RefreshShopStock();   // wylosuj egzemplarze od nowa przy otwarciu sklepu

        if (rm != null)
            npc.priceMultiplier = 1f + pricePerRoom * Mathf.Max(0, rm.RoomsEntered - 1) + pricePerLoop * rm.Loop;
    }
}
