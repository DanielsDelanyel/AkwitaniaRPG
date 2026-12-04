using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;

public enum RoomType { Combat, Shop, MiniBoss, Boss }

// Symbol nad wyjsciem = co czeka w NASTEPNEJ komnacie
public enum RewardType { Exp, Gold, Item, Shop, MiniBoss, Boss }

// PETLA KOMNAT trybu Wyniszczenie.
//
// Zyje w scenie biegu (np. "Bieg_Las"). Po wczytaniu sceny stawia pierwsza komnate,
// a potem podmienia komnaty (prefaby z Room), gdy gracz wejdzie w otwarte wyjscie.
// Trasa krainy to lista typow komnat; po ostatniej (boss) zaczyna sie kolejne
// okrazenie z wyzsza trudnoscia.
//
// Ustawienie: pusty obiekt "RunManager" w scenie biegu + ten skrypt.
// Wrzuc prefaby komnat do pul, ustaw ikony nagrod i (opcjonalnie) tabele lupu.
// Na wirtualnej kamerze w Bootstrap dodaj CinemachineConfiner2D (granice ustawia ten skrypt).
public class RunManager : MonoBehaviour
{
    public static RunManager instance;

    [Header("Pule komnat (prefaby z komponentem Room)")]
    public List<Room> combatRooms = new List<Room>();
    public List<Room> shopRooms = new List<Room>();
    public List<Room> miniBossRooms = new List<Room>();
    public List<Room> bossRooms = new List<Room>();

    [Header("Trasa krainy")]
    public List<RoomType> route = new List<RoomType>
    {
        RoomType.Combat, RoomType.Combat, RoomType.Combat, RoomType.Combat,
        RoomType.MiniBoss,
        RoomType.Combat, RoomType.Combat, RoomType.Combat, RoomType.Combat,
        RoomType.Shop,
        RoomType.Boss
    };

    [Header("Wyjscia")]
    [Tooltip("Szansa, ze komnata bedzie miala tylko 1 wyjscie.")]
    [Range(0f, 1f)] public float oneExitChance = 0.2f;
    [Tooltip("Szansa na 3 wyjscia (o ile prefab ma ich tyle).")]
    [Range(0f, 1f)] public float threeExitsChance = 0.2f;
    [Tooltip("Szansa, ze jedno z wyjsc prowadzi do handlarza zamiast do walki.")]
    [Range(0f, 1f)] public float shopOfferChance = 0.2f;

    [Header("Trudnosc")]
    [Tooltip("O ile rosnie HP i obrazenia wrogow z kazda komnata (0.06 = +6%).")]
    public float difficultyPerRoom = 0.06f;
    [Tooltip("Dodatkowy wzrost za kazde pelne okrazenie krainy (0.5 = +50%).")]
    public float difficultyPerLoop = 0.5f;

    [Header("Nagrody")]
    public int expRewardBase = 60;
    public int expRewardPerRoom = 10;
    public int goldRewardBase = 25;
    public int goldRewardPerRoom = 5;
    [Tooltip("Tabela lupu dla nagrody 'przedmiot'. Pusta = zamiast przedmiotu zloto.")]
    public LootTable itemRewardTable;
    [Tooltip("Opcjonalny. Uzywany tylko dla przedmiotow bez wlasnego Item Prefab (pole w ItemData).")]
    public GameObject pickupPrefab;

    [Header("Lup rosnie z glebokoscia")]
    [Tooltip("Premia do rzadkosci za kazda komnate biegu. 0.1 po 10 komnatach: Rzadkie x2, Epickie x4, Legendarne x8.")]
    public float rarityBoostPerRoom = 0.08f;
    [Tooltip("Dodatkowa premia za kazde okrazenie lasu.")]
    public float rarityBoostPerLoop = 0.6f;
    [Tooltip("Ekstra premia dla nagrody za minibossa i bossa (dostaja tez o stopien rzadszy limit).")]
    public float bossRarityBonus = 0.8f;
    [Tooltip("Od ktorej komnaty moga wypadac Epickie (wczesniej najwyzej Rzadkie).")]
    public int epicFromRoom = 4;
    [Tooltip("Od ktorej komnaty moga wypadac Legendarne. Na kolejnych okrazeniach zawsze.")]
    public int legendaryFromRoom = 9;
    [Header("Okruchy esencji (waluta stala)")]
    [Tooltip("Ktora to kraina: 1 = las, 2 = druga kraina... Za kazda oczyszczona komnate " +
             "gracz dostaje (Biome Level x Essence Per Room) okruchow.")]
    public int biomeLevel = 1;
    public int essencePerRoom = 1;
    [Tooltip("DODATKOWE okruchy za minibossa i bossa (ponad zwykle za komnate). 0 = bez premii.")]
    public int miniBossCurrency = 0;
    public int bossCurrency = 0;

    [Header("Ikony nagrod nad wyjsciami")]
    public Sprite iconExp;
    public Sprite iconGold;
    public Sprite iconItem;
    public Sprite iconShop;
    public Sprite iconMiniBoss;
    public Sprite iconBoss;

    [Header("Przejscie")]
    public float fadeOutTime = 0.25f;
    public float fadeInTime = 0.3f;

    public int Loop { get; private set; }
    public int RouteIndex { get { return routeIndex; } }        // 0 = pierwsza komnata trasy
    public int RouteLength { get { return route != null ? route.Count : 0; } }
    public RoomType CurrentRoomType { get; private set; }
    public int RoomsEntered { get; private set; }
    public Room CurrentRoom { get; private set; }

    private int routeIndex;
    private int nextRouteIndex;
    private RewardType pendingReward;
    private Room lastPrefab;
    private bool transitioning;

    private CinemachineVirtualCamera vcam;
    private CinemachineConfiner2D confiner;

    void Awake()
    {
        instance = this;
    }

    void Start()
    {
        vcam = FindAnyObjectByType<CinemachineVirtualCamera>();
        if (vcam != null) confiner = vcam.GetComponent<CinemachineConfiner2D>();

        routeIndex = 0;
        Loop = 0;
        RoomsEntered = 0;
        pendingReward = RandomCombatReward(null);

        SpawnRoom(TypeFor(route.Count > 0 ? route[0] : RoomType.Combat, pendingReward));
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (confiner != null) { confiner.m_BoundingShape2D = null; confiner.InvalidateCache(); }
        UILock.Set("RoomTransition", false);
    }

    // ===============================================================
    // PRZEJSCIE MIEDZY KOMNATAMI
    // ===============================================================
    public void GoThrough(RoomExit exit)
    {
        if (transitioning || exit == null) return;
        StartCoroutine(TransitionRoutine(exit.Reward));
    }

    private IEnumerator TransitionRoutine(RewardType reward)
    {
        transitioning = true;
        UILock.Set("RoomTransition", true);

        ScreenFader fader = LocationManager.instance != null ? LocationManager.instance.fader : null;
        if (fader != null) yield return fader.FadeOut(fadeOutTime);

        routeIndex = nextRouteIndex;
        pendingReward = reward;
        SpawnRoom(TypeFor(route[routeIndex], reward));

        yield return null;
        if (fader != null) yield return fader.FadeIn(fadeInTime);

        UILock.Set("RoomTransition", false);
        transitioning = false;
    }

    // Wybor drzwi do handlarza zamienia zwykla komnate walki na komnate handlarza
    private static RoomType TypeFor(RoomType planned, RewardType reward)
    {
        if (planned == RoomType.Combat && reward == RewardType.Shop) return RoomType.Shop;
        return planned;
    }

    private void SpawnRoom(RoomType type)
    {
        if (CurrentRoom != null) Destroy(CurrentRoom.gameObject);

        Room prefab = PickPrefab(type);
        if (prefab == null)
        {
            Debug.LogError("RunManager: brak prefabow komnat! Wrzuc je do pul w Inspektorze.");
            return;
        }

        lastPrefab = prefab;
        CurrentRoomType = type;
        CurrentRoom = Instantiate(prefab, Vector3.zero, Quaternion.identity, transform);
        CurrentRoom.onCleared += OnRoomCleared;
        RoomsEntered++;

        PlacePlayer(CurrentRoom.entryPoint != null ? CurrentRoom.entryPoint.position : CurrentRoom.transform.position);
        ApplyCameraBounds(CurrentRoom.cameraBounds);

        CurrentRoom.Begin(Difficulty());
    }

    private Room PickPrefab(RoomType type)
    {
        List<Room> pool = type == RoomType.Shop ? shopRooms
                        : type == RoomType.MiniBoss ? miniBossRooms
                        : type == RoomType.Boss ? bossRooms
                        : combatRooms;

        if (pool == null || pool.Count == 0)
        {
            if (type != RoomType.Combat)
                Debug.LogWarning($"RunManager: pusta pula komnat '{type}' - uzywam komnaty walki.");
            pool = combatRooms;
        }
        if (pool == null || pool.Count == 0) return null;

        Room pick = pool[Random.Range(0, pool.Count)];
        if (pool.Count > 1 && pick == lastPrefab) pick = pool[(pool.IndexOf(pick) + 1) % pool.Count];
        return pick;
    }

    // Premia do rzadkosci lupu na obecnej glebokosci (uzywa jej LootTable.Roll i handlarz)
    public float RarityBoost()
    {
        return rarityBoostPerRoom * Mathf.Max(0, RoomsEntered - 1) + rarityBoostPerLoop * Loop;
    }

    // Najrzadszy przedmiot, jaki moze teraz wypasc
    public ItemRarity MaxRarity()
    {
        if (Loop > 0 || RoomsEntered >= legendaryFromRoom) return ItemRarity.Legendary;
        if (RoomsEntered >= epicFromRoom) return ItemRarity.Epic;
        return ItemRarity.Rare;
    }

    // Pomoc przy strojeniu tempa: po nagrodzie wypisuje w konsoli stan postaci
    private IEnumerator LogPaceLater()
    {
        yield return new WaitForSeconds(1.2f);
        PlayerStats p = PlayerStats.instance;
        if (p == null) yield break;
        float minutes = RunTracker.instance != null ? RunTracker.instance.RunSeconds / 60f : 0f;
        Debug.Log($"[Tempo] Komnata {routeIndex + 1}/{RouteLength} (okr. {Loop + 1}), {minutes:0.0} min: poziom {p.level}, EXP {p.currentExp}/{p.expToNextLevel}, trudnosc x{Difficulty():0.00}");
    }

    public float Difficulty()
    {
        return 1f + difficultyPerRoom * Mathf.Max(0, RoomsEntered - 1) + difficultyPerLoop * Loop;
    }

    // ===============================================================
    // KOMNATA OCZYSZCZONA: NAGRODA I OTWARCIE WYJSC
    // ===============================================================
    private void OnRoomCleared(Room room)
    {
        if (RunTracker.instance != null) RunTracker.instance.roomsCleared++;
        if (room.roomType == RoomType.MiniBoss || room.roomType == RoomType.Boss)
            MetaProgress.CountBossKill(room.roomType == RoomType.MiniBoss);

        // Okruchy esencji za kazda komnate z walka (handlarz sie nie liczy)
        if (room.roomType != RoomType.Shop)
        {
            int essence = biomeLevel * essencePerRoom
                        + (room.roomType == RoomType.MiniBoss ? miniBossCurrency : 0)
                        + (room.roomType == RoomType.Boss ? bossCurrency : 0);
            StartCoroutine(AddCurrencyLater(essence, 0.9f));
        }

        GiveReward(room);
        OpenExits(room);
        StartCoroutine(LogPaceLater());
    }

    private void GiveReward(Room room)
    {
        Vector3 at = room.rewardPoint != null ? room.rewardPoint.position : room.transform.position;

        switch (room.roomType)
        {
            case RoomType.Shop:
                return; // handlarz jest nagroda sam w sobie

            case RoomType.MiniBoss:
            case RoomType.Boss:
                GiveItem(at, true);
                return;
        }

        switch (pendingReward)
        {
            case RewardType.Exp: GiveExp(); break;
            case RewardType.Gold: GiveGold(); break;
            case RewardType.Item: GiveItem(at, false); break;
        }
    }

    private void GiveExp()
    {
        int amount = expRewardBase + expRewardPerRoom * RoomsEntered;
        if (PlayerStats.instance != null) PlayerStats.instance.AddExp(amount);
        PlayerNotice.Show($"+{amount} EXP");
    }

    private void GiveGold()
    {
        int amount = goldRewardBase + goldRewardPerRoom * RoomsEntered;
        if (PlayerStats.instance != null) PlayerStats.instance.currentMoney += amount;
        if (InventoryUI.instance != null) InventoryUI.instance.UpdatePlayerInfoUI();
        PlayerNotice.Show($"+{amount} z\u0142ota");
    }

    private void GiveItem(Vector3 at, bool bossReward)
    {
        if (itemRewardTable == null) { GiveGold(); return; }

        // Boss: wieksza premia i limit rzadkosci o stopien wyzej
        ItemRarity max = MaxRarity();
        if (bossReward && max < ItemRarity.Legendary) max = max + 1;
        List<LootResult> loot = itemRewardTable.Roll(RarityBoost() + (bossReward ? bossRarityBonus : 0f), max);
        if (loot == null || loot.Count == 0) { GiveGold(); return; }

        int spawned = 0;
        int i = 0;
        foreach (LootResult r in loot)
        {
            if (r.item == null) continue;

            // Jak w CreatureLoot: wlasny prefab przedmiotu (Item Prefab w ItemData),
            // a gdy go nie ma - ogolny Pickup Prefab z RunManagera
            GameObject prefab = r.item.itemPrefab != null ? r.item.itemPrefab : pickupPrefab;
            if (prefab == null)
            {
                Debug.LogWarning($"RunManager: '{r.item.itemName}' nie ma Item Prefab, a Pickup Prefab jest pusty.");
                continue;
            }

            Vector3 pos = at + new Vector3((i - (loot.Count - 1) * 0.5f) * 0.8f, 0f, 0f);
            GameObject go = Instantiate(prefab, pos, Quaternion.identity, CurrentRoom.transform);
            ItemPickup pickup = go.GetComponent<ItemPickup>();
            if (pickup != null)
            {
                pickup.itemData = r.item;
                pickup.amount = Mathf.Max(1, r.amount);
            }
            spawned++;
            i++;
        }

        // Nic sie nie pojawilo (brak prefabow) - zeby nagroda nie przepadla, dajemy zloto
        if (spawned == 0) GiveGold();
    }

    // Z opoznieniem, zeby napis nie nalozyl sie na napis nagrody (EXP, zloto)
    private IEnumerator AddCurrencyLater(int amount, float delay)
    {
        if (amount <= 0) yield break;
        MetaProgress.AddPermanentCurrency(amount);
        if (RunTracker.instance != null) RunTracker.instance.essenceEarned += amount;

        yield return new WaitForSeconds(delay);
        PlayerNotice.Show("+" + MetaProgress.EssenceText(amount));
    }

    private void OpenExits(Room room)
    {
        // Ktora komnata trasy bedzie nastepna (po bossie - nowe okrazenie)
        nextRouteIndex = routeIndex + 1;
        if (nextRouteIndex >= route.Count)
        {
            nextRouteIndex = 0;
            Loop++;
            PlayerNotice.Show("Las g\u0119stnieje...");
        }
        RoomType next = route[nextRouteIndex];

        List<RoomExit> usable = new List<RoomExit>();
        if (room.exits != null) foreach (RoomExit e in room.exits) if (e != null) usable.Add(e);
        if (usable.Count == 0)
        {
            Debug.LogError($"Komnata '{room.name}' nie ma zadnego RoomExit!");
            return;
        }

        // Ile wyjsc otwieramy
        int count = 2;
        float roll = Random.value;
        if (roll < oneExitChance) count = 1;
        else if (roll > 1f - threeExitsChance) count = 3;
        if (next != RoomType.Combat) count = 1;          // do handlarza i bossow jedna droga
        count = Mathf.Clamp(count, 1, usable.Count);

        Shuffle(usable);

        List<RewardType> used = new List<RewardType>();
        bool shopOffered = false;

        for (int i = 0; i < usable.Count; i++)
        {
            if (i >= count) { usable[i].SetState(RoomExit.ExitState.Unused); continue; }

            RewardType reward;
            if (next == RoomType.Shop) reward = RewardType.Shop;
            else if (next == RoomType.MiniBoss) reward = RewardType.MiniBoss;
            else if (next == RoomType.Boss) reward = RewardType.Boss;
            else if (!shopOffered && count > 1 && i == count - 1 && Random.value < shopOfferChance)
            {
                reward = RewardType.Shop;
                shopOffered = true;
            }
            else reward = RandomCombatReward(used);

            used.Add(reward);
            usable[i].Open(reward, IconFor(reward));
        }
    }

    // Losowa nagroda walki, w miare mozliwosci inna niz juz uzyte na sasiednich drzwiach
    private RewardType RandomCombatReward(List<RewardType> used)
    {
        List<RewardType> options = new List<RewardType> { RewardType.Exp, RewardType.Gold, RewardType.Item };
        if (used != null && used.Count < options.Count) options.RemoveAll(used.Contains);
        return options[Random.Range(0, options.Count)];
    }

    private Sprite IconFor(RewardType r)
    {
        switch (r)
        {
            case RewardType.Exp: return iconExp;
            case RewardType.Gold: return iconGold;
            case RewardType.Item: return iconItem;
            case RewardType.Shop: return iconShop;
            case RewardType.MiniBoss: return iconMiniBoss;
            default: return iconBoss;
        }
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            T tmp = list[i]; list[i] = list[j]; list[j] = tmp;
        }
    }

    // ===============================================================
    // GRACZ I KAMERA
    // ===============================================================
    private void PlacePlayer(Vector3 pos)
    {
        if (PlayerStats.instance == null) return;
        Transform p = PlayerStats.instance.transform;
        pos.z = p.position.z;

        Rigidbody2D rb = p.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = pos;
            rb.linearVelocity = Vector2.zero;
        }
        p.position = pos;

        // Kamera ma przeskoczyc, a nie jechac przez pol mapy
        if (vcam != null) vcam.PreviousStateIsValid = false;
    }

    private void ApplyCameraBounds(Collider2D bounds)
    {
        if (confiner == null) return;
        confiner.m_BoundingShape2D = bounds;
        confiner.InvalidateCache();
    }
}
