using System.Collections.Generic;
using UnityEngine;

// TAJEMNICZY HANDLARZ W OBOZIE: stale ulepszenia za okruchy esencji + jego teksty.
// Ten sam plik podpinasz tez w RunTracker (Bootstrap), zeby ulepszenia dzialaly na start biegu.
//
// Cena poziomu = Base Cost x (Cost Multiplier ^ obecny poziom), zaokraglona.
// Przyklad: Base 5, Multiplier 1.8 -> 5, 9, 16, 29, 52 okruchow.
[CreateAssetMenu(fileName = "Handlarz_Oboz", menuName = "System Dialogowy/Handlarz w obozie")]
public class CampMerchantData : ScriptableObject
{
    public enum UpgradeEffect
    {
        StartStatPoints,   // dodatkowe punkty statystyk na start biegu
        StartVitality,     // + witalnosc bazowa
        StartStrength,     // + sila bazowa
        StartGold,         // + zloto na start
        StartingItem,      // + przedmiot do plecaka (np. mikstura)
        UnlockFlag         // jednorazowe odblokowanie (np. Dash-cios) - znacznik w MetaProgress
    }

    [System.Serializable]
    public class Upgrade
    {
        [Tooltip("Unikalny identyfikator do zapisu, np. 'twarda_skora'. Nie zmieniaj go po wydaniu gry.")]
        public string id;
        public string displayName;
        [TextArea(2, 4)] public string description;
        public UpgradeEffect effect;
        [Tooltip("Ile daje JEDEN poziom (punkty, zloto, sztuki przedmiotu).")]
        public int valuePerLevel = 1;
        [Tooltip("Tylko dla StartingItem.")]
        public ItemData item;
        [Tooltip("Tylko dla UnlockFlag, np. 'Umiejetnosc_DashCios'.")]
        public string unlockFlag;
        [Min(1)] public int maxLevel = 5;
        [Min(0)] public int baseCost = 5;
        [Min(1f)] public float costMultiplier = 1.8f;

        public int CostForLevel(int currentLevel)
        {
            return Mathf.RoundToInt(baseCost * Mathf.Pow(costMultiplier, currentLevel));
        }
    }

    [Header("Stale ulepszenia")]
    public List<Upgrade> upgrades = new List<Upgrade>();

    [Header("Teksty")]
    [TextArea(2, 5)] public List<string> greetings = new List<string>();
    [TextArea(2, 6)] public List<string> landLore = new List<string>();
    public string optionShop = "Poka\u017c, co masz.";
    public string optionLore = "Opowiedz mi o tej krainie.";
    public string optionBye = "Bywaj.";
    public string optionBack = "Wr\u00f3\u0107my do rozmowy.";
    [Tooltip("{okruchy} = ile gracz ma okruchow esencji.")]
    [TextArea(2, 4)] public string shopIntro = "Masz {okruchy}. Co ci\u0119 interesuje?";
    [TextArea(2, 4)] public string boughtText = "Dobry wyb\u00f3r. Poczujesz to w nast\u0119pnym biegu.";
    [Tooltip("{brakuje} = ile okruchow brakuje.")]
    [TextArea(2, 4)] public string tooPoorText = "Brakuje ci {brakuje}. Wr\u00f3\u0107, gdy las ci\u0119 hojniej obdaruje.";
    [TextArea(2, 4)] public string maxedText = "Wi\u0119cej ju\u017c ci tego nie sprzedam.";
}
