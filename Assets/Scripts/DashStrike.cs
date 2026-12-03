using System.Collections.Generic;
using UnityEngine;

// DASH-CIOS (tylko z kijem).
// Gdy gracz robi dash z kijem w reku, przelatuje PRZEZ przeciwnikow i kazdego
// z nich trafia raz za 70-85% obrazen zwyklego ciosu ta bronia.
//
// Odblokowanie fabularne: znacznik w WorldState (domyslnie "Umiejetnosc_DashCios").
// Najprosciej ustawic go w dialogu Bogdana po sparingu - w opcji odpowiedzi
// wpisz ten znacznik w polu "Set Flag". Znacznik trafia do zapisu gry sam.
//
// Ustawienie: dodaj ten komponent na gracza (obok TopDownMovement i PlayerCombat).
// W ItemData kijow zaznacz "Is Staff".
[RequireComponent(typeof(TopDownMovement))]
public class DashStrike : MonoBehaviour
{
    [Header("Odblokowanie")]
    [Tooltip("Znacznik w WorldState, ktory odblokowuje umiejetnosc (ustaw go w dialogu Bogdana).")]
    public string unlockFlag = "Umiejetnosc_DashCios";

    [Tooltip("Do testow: dziala zawsze, bez znacznika. Pamietaj wylaczyc!")]
    public bool debugAlwaysUnlocked = false;

    [Tooltip("Komunikat nad glowa przy odblokowaniu (pusty = bez komunikatu).")]
    public string unlockMessage = "Nowa umiejetnosc: Dash-cios (tylko z kijem)";

    [Header("Obrazenia")]
    [Tooltip("Najmniejszy procent obrazen zwyklego ciosu (0.70 = 70%).")]
    [Range(0f, 2f)] public float minDamagePercent = 0.70f;
    [Tooltip("Najwiekszy procent obrazen zwyklego ciosu (0.85 = 85%).")]
    [Range(0f, 2f)] public float maxDamagePercent = 0.85f;
    [Tooltip("Czy dash-cios moze trafic krytycznie (szansa i mnoznik jak przy zwyklym ciosie).")]
    public bool canCrit = true;
    [Tooltip("Czy dash-cios naklada efekt dodatkowy kija (zatrucie, ogluszenie...).")]
    public bool applyWeaponStatus = true;

    [Header("Trafianie")]
    [Tooltip("Promien 'trafienia' wokol gracza w trakcie dasha (jednostki swiata).")]
    public float hitRadius = 0.6f;
    [Tooltip("Na ktorych warstwach szukac przeciwnikow. Domyslnie wszystkie.")]
    public LayerMask hitLayers = ~0;

    [Header("Przelatywanie przez przeciwnikow")]
    [Tooltip("W trakcie dasha z kijem gracz nie zderza sie z przeciwnikami, wiec moze przez nich przeleciec.")]
    public bool passThroughEnemies = true;
    [Tooltip("W jakim promieniu od gracza wylaczac zderzenia na czas dasha (powinien byc wiekszy niz max dystans dasha).")]
    public float passThroughSearchRadius = 8f;

    private TopDownMovement movement;
    private PlayerCombat combat;
    private PlayerEquipment equipment;
    private Rigidbody2D rb;
    private Collider2D[] playerColliders;

    private bool wasDashing;
    private bool strikeActive;          // czy TEN dash jest dash-ciosem
    private Vector2 lastPosition;
    private bool playedHitSound;
    private ItemData strikeWeapon;
    private int strikeBaseDamage;

    private readonly List<Creature> alreadyHit = new List<Creature>();
    private readonly List<KeyValuePair<Collider2D, Collider2D>> ignoredPairs
        = new List<KeyValuePair<Collider2D, Collider2D>>();

    private bool wasUnlocked;

    public bool IsUnlocked
    {
        get { return debugAlwaysUnlocked || WorldState.HasFlag(unlockFlag) || MetaProgress.HasFlag(unlockFlag); }
    }

    void Awake()
    {
        movement = GetComponent<TopDownMovement>();
        combat = GetComponent<PlayerCombat>();
        equipment = GetComponent<PlayerEquipment>();
        rb = GetComponent<Rigidbody2D>();
        playerColliders = GetComponents<Collider2D>();
    }

    void Start()
    {
        wasUnlocked = IsUnlocked;
    }

    void Update()
    {
        // Komunikat w chwili odblokowania (np. zaraz po rozmowie z Bogdanem)
        bool unlocked = IsUnlocked;
        if (unlocked && !wasUnlocked && !string.IsNullOrEmpty(unlockMessage))
            PlayerNotice.Show(unlockMessage);
        wasUnlocked = unlocked;
    }

    void OnDisable()
    {
        EndStrike();
        wasDashing = false;
    }

    void FixedUpdate()
    {
        bool dashing = movement != null && movement.IsDashing;
        Vector2 position = rb != null ? rb.position : (Vector2)transform.position;

        // Poczatek dasha
        if (dashing && !wasDashing) BeginStrike(position);

        // W trakcie: sprawdzamy caly odcinek od ostatniej pozycji, zeby przy duzej
        // predkosci nie "przeskoczyc" przeciwnika miedzy klatkami fizyki
        if (strikeActive) SweepHits(lastPosition, position);

        // Koniec dasha
        if (!dashing && wasDashing) EndStrike();

        lastPosition = position;
        wasDashing = dashing;
    }

    private void BeginStrike(Vector2 position)
    {
        strikeActive = false;
        if (!IsUnlocked) return;

        ItemData weapon = equipment != null ? equipment.currentWeapon : null;
        if (weapon == null || !weapon.isStaff) return;

        strikeActive = true;
        strikeWeapon = weapon;
        strikeBaseDamage = combat != null ? combat.CalculateMeleeDamage(weapon) : weapon.GetDamageBonus();
        playedHitSound = false;
        alreadyHit.Clear();
        lastPosition = position;

        if (passThroughEnemies) IgnoreNearbyEnemies(position);

        SweepHits(position, position);
    }

    private void EndStrike()
    {
        // Ostatni kawalek drogi, gdyby dash skonczyl sie miedzy klatkami
        if (strikeActive && rb != null) SweepHits(lastPosition, rb.position);

        strikeActive = false;
        RestoreCollisions();
        alreadyHit.Clear();
    }

    private void SweepHits(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float distance = delta.magnitude;

        RaycastHit2D[] hits = Physics2D.CircleCastAll(
            from, hitRadius,
            distance > 0.0001f ? delta / distance : Vector2.right,
            distance, hitLayers);

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider != null) TryHit(hit.collider);
        }
    }

    private void TryHit(Collider2D col)
    {
        Creature creature = col.GetComponentInParent<Creature>();
        if (creature == null || creature.IsDead) return;
        if (alreadyHit.Contains(creature)) return;

        // Wlasnych przyzwanych szkieletow nie bijemy
        if (creature.GetComponent<SummonedCreature>() != null) return;

        alreadyHit.Add(creature);

        float percent = Random.Range(minDamagePercent, Mathf.Max(minDamagePercent, maxDamagePercent));
        int damage = Mathf.Max(1, Mathf.RoundToInt(strikeBaseDamage * percent));

        PlayerStats st = PlayerStats.instance;
        bool isCrit = canCrit && st != null && Random.Range(0f, 100f) < st.critChance;
        if (isCrit) damage = Mathf.RoundToInt(damage * st.critDamageMultiplier);

        Vector2 hitDir = ((Vector2)creature.transform.position - (Vector2)transform.position).normalized;
        creature.TakeDamage(damage, isCrit, hitDir);

        if (applyWeaponStatus && strikeWeapon != null)
            strikeWeapon.onHitStatus.TryProc(creature.GetComponent<StatusEffectController>());

        if (strikeWeapon != null && !playedHitSound)
        {
            SoundManager.Play(strikeWeapon.hitSounds, strikeWeapon.soundVolume);
            playedHitSound = true;
        }
    }

    // Na czas dasha wylaczamy zderzenia gracza z przeciwnikami w okolicy
    private void IgnoreNearbyEnemies(Vector2 position)
    {
        Collider2D[] nearby = Physics2D.OverlapCircleAll(position, passThroughSearchRadius);

        foreach (Collider2D other in nearby)
        {
            if (other == null || other.isTrigger) continue;

            Creature creature = other.GetComponentInParent<Creature>();
            if (creature == null || creature.IsDead) continue;

            foreach (Collider2D mine in playerColliders)
            {
                if (mine == null || mine.isTrigger) continue;
                Physics2D.IgnoreCollision(mine, other, true);
                ignoredPairs.Add(new KeyValuePair<Collider2D, Collider2D>(mine, other));
            }
        }
    }

    private void RestoreCollisions()
    {
        foreach (KeyValuePair<Collider2D, Collider2D> pair in ignoredPairs)
        {
            if (pair.Key != null && pair.Value != null)
                Physics2D.IgnoreCollision(pair.Key, pair.Value, false);
        }
        ignoredPairs.Clear();
    }
}
