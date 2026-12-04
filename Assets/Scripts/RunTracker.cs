using System.Collections.Generic;
using UnityEngine;

// SLEDZENIE BIEGU W TRYBIE WYNISZCZENIE.
// - BeginRun(): postac wraca do stanu poczatkowego (poziom 1, statystyki, zloto,
//   ekwipunek startowy, bez umiejetnosci) - wolane przez RunStartGate w obozie.
// - Smierc: zapis do MetaProgress (Lassi skomentuje ja w obozie).
// - ResetForCamp(): po smierci postac wraca do ogniska czysta i zdrowa
//   (wola to DeathScreenUI w trybie Endless, po ekranie podsumowania RunSummaryUI).
//
// Ustawienie: dodaj do obiektu z menedzerami w scenie Bootstrap.
// W trybie fabularnym nic nie robi.
public class RunTracker : MonoBehaviour
{
    public static RunTracker instance;

    [Header("Ekwipunek startowy biegu")]
    [Tooltip("Bron zakladana na start kazdego biegu (pozniej: wybor na stojaku w obozie).")]
    public ItemData startingWeapon;
    [Tooltip("Przedmioty do plecaka na start biegu, np. 2 male mikstury.")]
    public List<ItemData> startingItems = new List<ItemData>();

    [Header("Stan biegu (podglad)")]
    [Tooltip("Ile komnat oczyszczono w tym biegu.")]
    public int roomsCleared;
    [Tooltip("Ile okruchow esencji zdobyto w tym biegu (do podsumowania).")]
    public int essenceEarned;
    [Tooltip("Ilu wrogow zabito w tym biegu (licza komnaty).")]
    public int kills;

    [Header("Tempo poziomow w biegu (tylko Wyniszczenie)")]
    [Tooltip("Ile EXP do 2. poziomu na starcie biegu.")]
    public int runFirstLevelExp = 80;
    [Tooltip("O ile rosnie wymagany EXP z kazdym poziomem (1.15 = +15%).")]
    public float runLevelScaling = 1.15f;
    [Tooltip("Co ile poziomow punkt umiejetnosci (1 = na kazdym).")]
    public int runLevelsPerSkillPoint = 1;

    // Kto ostatnio zranil gracza (do komentarza Lassi i podsumowania)
    public string lastAttacker = "";

    // Dane do ekranu podsumowania - zapamietane w chwili smierci, zanim postac zostanie zresetowana
    public RunSummaryData LastSummary { get; private set; }

    private float runStartTime;
    public float RunSeconds { get { return Mathf.Max(0f, Time.time - runStartTime); } }

    [Header("Stale ulepszenia")]
    [Tooltip("Ten sam plik z ulepszeniami co u handlarza w obozie (CampMerchantData). " +
             "Ulepszenia dzialaja na start kazdego biegu.")]
    public CampMerchantData permanentUpgrades;

    private PlayerStats subscribed;
    private bool recorded;

    // Stan poczatkowy postaci, zapamietany przy pierwszym spotkaniu z graczem
    private bool hasSnapshot;
    private int snapLevel, snapExp, snapExpToNext, snapPoints, snapMoney;
    private int snapSTR, snapWIT, snapINT, snapZR, snapCHAR;

    void Awake()
    {
        instance = this;
    }

    void Update()
    {
        if (!GameSession.IsEndless) return;

        // PlayerStats moze obudzic sie pozniej niz ten skrypt - podpinamy sie, gdy jest
        if (subscribed == null && PlayerStats.instance != null)
        {
            subscribed = PlayerStats.instance;
            subscribed.onPlayerDied += OnPlayerDied;
            TakeSnapshot(subscribed);
        }

        // Gracz wstal - kolejna smierc tez ma sie liczyc
        if (recorded && subscribed != null && !subscribed.IsDead) recorded = false;
    }

    void OnDestroy()
    {
        if (subscribed != null) subscribed.onPlayerDied -= OnPlayerDied;
        if (instance == this) instance = null;
    }

    // ===============================================================
    // BIEG
    // ===============================================================
    public void BeginRun()
    {
        roomsCleared = 0;
        essenceEarned = 0;
        kills = 0;
        lastAttacker = "";
        runStartTime = Time.time;
        recorded = false;
        ResetCharacter(true);
        MetaProgress.RecordRunStarted();
    }

    // Po smierci: do obozu wraca czysta postac (wszystko z biegu przepada)
    public void ResetForCamp()
    {
        roomsCleared = 0;
        kills = 0;
        lastAttacker = "";
        ResetCharacter(false);
    }

    private void OnPlayerDied()
    {
        if (recorded) return;
        recorded = true;

        PlayerStats p = PlayerStats.instance;
        int level = p != null ? p.level : 1;
        CharacterClass cls = p != null ? p.currentProfession : CharacterClass.Traveler;

        int previousBest = MetaProgress.BestRooms;
        bool newRecord = MetaProgress.RecordRunTotals(roomsCleared, level, kills, essenceEarned);

        LastSummary = new RunSummaryData
        {
            rooms = roomsCleared,
            kills = kills,
            level = level,
            profession = cls,
            essenceEarned = essenceEarned,
            essenceTotal = MetaProgress.PermanentCurrency,
            seconds = Mathf.Max(0f, Time.time - runStartTime),
            killer = lastAttacker,
            newRecord = newRecord && previousBest > 0,
            bestRooms = MetaProgress.BestRooms,
            runNumber = MetaProgress.RunsStarted
        };

        MetaProgress.RecordRunEnd(true, level, cls, roomsCleared, lastAttacker);
    }

    // Wolane przez Room, gdy padnie wrog z komnaty
    public void RegisterKill(Creature c)
    {
        kills++;
    }

    // Wrogowie wolaja to przy trafieniu gracza: "zabil cie ..." w podsumowaniu
    public static void NoteAttacker(Creature c)
    {
        if (instance == null || c == null) return;
        instance.lastAttacker = c.creatureName;
    }

    // ===============================================================
    // RESET POSTACI
    // ===============================================================
    private void TakeSnapshot(PlayerStats p)
    {
        if (hasSnapshot) return;
        hasSnapshot = true;

        snapLevel = p.level; snapExp = p.currentExp; snapExpToNext = p.expToNextLevel;
        snapPoints = p.attributePoints; snapMoney = p.currentMoney;
        snapSTR = p.baseSTR; snapWIT = p.baseWIT; snapINT = p.baseINT; snapZR = p.baseZR; snapCHAR = p.baseCHAR;
    }

    private void ResetCharacter(bool giveStartingItems)
    {
        PlayerStats p = PlayerStats.instance;
        if (p == null) return;
        TakeSnapshot(p);

        p.level = snapLevel; p.currentExp = snapExp; p.expToNextLevel = snapExpToNext;
        p.attributePoints = snapPoints; p.currentMoney = snapMoney;

        // Tempo poziomow pod bieg ok. 15 min: szybsze awanse, punkt umiejetnosci co poziom
        if (GameSession.IsEndless)
        {
            if (runFirstLevelExp > 0) p.expToNextLevel = runFirstLevelExp;
            if (runLevelScaling > 1f) p.levelScaling = runLevelScaling;
            if (PlayerSkills.instance != null && runLevelsPerSkillPoint > 0)
                PlayerSkills.instance.levelsPerSkillPoint = runLevelsPerSkillPoint;
        }
        p.baseSTR = snapSTR; p.baseWIT = snapWIT; p.baseINT = snapINT; p.baseZR = snapZR; p.baseCHAR = snapCHAR;

        if (PlayerSkills.instance != null) PlayerSkills.instance.ClearAll();

        ClearInventory();
        if (giveStartingItems)
        {
            GiveStartingItems();
            ApplyPermanentUpgrades(p);
        }

        p.RecalculateStats();
        p.Revive(1f);

        if (InventoryUI.instance != null) InventoryUI.instance.UpdatePlayerInfoUI();
    }

    private void ClearInventory()
    {
        InventoryUI inv = InventoryUI.instance;
        if (inv == null) return;

        InventorySlot[] backpack = inv.GetBackpackSlots();
        InventorySlot[] equipment = inv.GetEquipmentSlots();
        if (backpack != null) foreach (InventorySlot s in backpack) if (s != null) s.ClearSlot();
        if (equipment != null) foreach (InventorySlot s in equipment) if (s != null) s.ClearSlot();

        inv.OnEquipmentChanged();
    }

    // Bonusy kupione u handlarza w obozie, nakladane na start biegu
    private void ApplyPermanentUpgrades(PlayerStats p)
    {
        if (permanentUpgrades == null) return;

        foreach (CampMerchantData.Upgrade u in permanentUpgrades.upgrades)
        {
            if (u == null) continue;
            int level = MetaProgress.GetUpgradeLevel(u.id);
            if (level <= 0) continue;
            int amount = level * u.valuePerLevel;

            switch (u.effect)
            {
                case CampMerchantData.UpgradeEffect.StartStatPoints: p.attributePoints += amount; break;
                case CampMerchantData.UpgradeEffect.StartVitality: p.baseWIT += amount; break;
                case CampMerchantData.UpgradeEffect.StartStrength: p.baseSTR += amount; break;
                case CampMerchantData.UpgradeEffect.StartGold: p.currentMoney += amount; break;
                case CampMerchantData.UpgradeEffect.StartingItem:
                    if (u.item != null && InventoryUI.instance != null)
                        for (int i = 0; i < amount; i++) InventoryUI.instance.Add(ItemFactory.Create(u.item), 1);
                    break;
                case CampMerchantData.UpgradeEffect.UnlockFlag:
                    break; // znacznik siedzi w MetaProgress, sprawdzaja go same skrypty (np. DashStrike)
            }
        }
    }

    private void GiveStartingItems()
    {
        InventoryUI inv = InventoryUI.instance;
        if (inv == null) return;

        if (startingWeapon != null && inv.weaponSlot != null)
        {
            inv.weaponSlot.AddItem(ItemFactory.Create(startingWeapon), 1);
            inv.OnEquipmentChanged();
        }

        foreach (ItemData item in startingItems)
            if (item != null) inv.Add(ItemFactory.Create(item), 1);
    }
}

// Dane jednego biegu do ekranu podsumowania (RunSummaryUI)
public class RunSummaryData
{
    public int rooms;
    public int kills;
    public int level;
    public CharacterClass profession;
    public int essenceEarned;
    public int essenceTotal;
    public float seconds;
    public string killer;
    public bool newRecord;
    public int bestRooms;
    public int runNumber;
}
