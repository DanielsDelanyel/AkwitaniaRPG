using UnityEngine;

public enum Disposition
{
    Peaceful,   // Pokojowy (ucieka lub ignoruje atak)
    Neutral,    // Neutralny (atakuje tylko, gdy sam zostanie zaatakowany)
    Aggressive  // Agresywny (atakuje gracza, gdy tylko go zobaczy)
}

// IDamageable: pozwala StatusEffectController (tiki zatrucia/podpalenia/krwawienia)
// zadawac obrazenia identycznie jak graczowi (PlayerStats) - patrz IDamageable.cs.
public class Creature : MonoBehaviour, IDamageable
{
    [Header("Identyfikacja")]
    public string creatureName = "Owieczka";
    public Disposition disposition = Disposition.Peaceful;

    [Header("Rozwoj i Nagrody")]
    public int level = 1;
    public int expReward = 15;
    public int moneyReward = 0;

    [Header("Statystyki Bazowe")]
    public int baseSTR = 2;
    public int baseWIT = 2;
    public int baseINT = 1;
    public int baseZR = 2;
    public int baseCHAR = 1;

    public int baseDmg = 2;
    public int baseMagicDmg = 0;

    public int baseDef = 1;
    public int baseMagicDef = 0;

    [Header("Stan Zycia")]
    public int maxHealth;
    public int currentHealth;
    [Tooltip("Ile HP daje 1 punkt Witalnosci. Boss moze miec wiecej niz zwykly dzik.")]
    public int healthPerVitality = 10;

    [Header("UI Walki")]
    public GameObject damagePopupPrefab;

    // ===============================================================
    // NOWE: EFEKT DODATKOWY PRZY TRAFIENIU (zwykly atak tego stworzenia,
    // np. szarza dzika). Bazowo 0% - podnies chancePercent na prefabie
    // "specjalnego" przeciwnika, zeby np. jego cios czasem zatruwal
    // albo ogluszal. Patrz OnHitStatusData.cs.
    // ===============================================================
    [Header("Efekt Dodatkowy przy Trafieniu (0% = brak)")]
    public OnHitStatusData onHitStatus = new OnHitStatusData();

    // Miganie przy trafieniu (kolor zalezny od typu obrazen) zostalo wydzielone
    // do OSOBNEGO komponentu - patrz HitFlashController.cs. Dodaj go obok tego
    // skryptu (Add Component -> Hit Flash Controller) i przypisz mu Twoj
    // dotychczasowy material (Hit Flash Material) - to on teraz o tym decyduje.
    private HitFlashController hitFlash;

    // ===============================================================
    // NOWE: obsluga smierci
    // ===============================================================
    [Header("Smierc")]
    [Tooltip("Odznacz dla bossa - wtedy o zniknieciu decyduje DeathFadeEffect.")]
    public bool destroyOnDeath = true;

    [Tooltip("Opoznienie zniszczenia obiektu (sekundy).")]
    public float destroyDelay = 0f;

    [Tooltip("Zaznacz dla stworzen postawionych w scenie RECZNIE (ent, drwale, bossowie). " +
             "Po zabiciu nie pojawia sie juz po ponownym wejsciu do lokacji ani po wczytaniu gry. " +
             "Wymaga komponentu UniqueId. NIE zaznaczaj dla stworzen ze SpawnZone.")]
    public bool rememberDeath = false;

    private UniqueId uniqueId;

    // Klucz znacznika w WorldState, np. "dead_3f2a9c..."
    private string DeathFlag
    {
        get { return uniqueId != null ? "dead_" + uniqueId.Id : null; }
    }

    // Czy juz nie zyje? Chroni przed podwojnym zabiciem i podwojnym lupem.
    public bool IsDead { get; private set; }

    // Tu podpinaja sie CreatureLoot i DeathFadeEffect
    public System.Action<Creature> onDeath;

    // Przydaje sie paskowi zycia bossa
    public System.Action<Creature> onHealthChanged;

    // NOWE: wolane w chwili, gdy NEUTRALNE stworzenie zostaje sprowokowane
    // (pierwszy cios przelacza Neutral -> Aggressive). Tylko RAZ na prowokacje -
    // kolejne ciosy w juz wsciekle stworzenie tego nie wywoluja.
    // Podpina sie tu np. NPCInteraction (kara do sympatii dla Enta).
    public System.Action<Creature> onProvoked;

    // Awake, a nie Start: martwe stworzenie znika, zanim AI, dialog czy pasek
    // zycia zdaza sie uruchomic (wylaczony obiekt nie wywola juz ich Start).
    void Awake()
    {
        if (!rememberDeath) return;

        uniqueId = GetComponent<UniqueId>();
        if (uniqueId == null)
        {
            Debug.LogWarning($"'{name}' ma zaznaczone Remember Death, ale nie ma komponentu UniqueId - " +
                             "smierc nie zostanie zapamietana. Dodaj UniqueId.");
            return;
        }

        if (WorldState.HasFlag(DeathFlag))
        {
            IsDead = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    void Start()
    {
        if (maxHealth <= 0) maxHealth = baseWIT * healthPerVitality;
        currentHealth = maxHealth;

        hitFlash = GetComponent<HitFlashController>();
    }

    // Smierc DOWOLNEGO stworzenia (statyczne - nie trzeba sie podpinac pod kazde z osobna)
    public static System.Action<Creature> OnAnyDeath;

    public void TakeDamage(int damage, bool isCrit, Vector2 hitDirection, HitFlashColor flashColor = HitFlashColor.Normal)
    {
        if (IsDead) return; // trup nie krwawi dwa razy

        int finalDamage = damage - baseDef;
        if (finalDamage < 1) finalDamage = 1;

        currentHealth -= finalDamage;

        if (hitFlash != null) hitFlash.Play(flashColor);

        if (damagePopupPrefab != null)
        {
            GameObject popup = Instantiate(damagePopupPrefab, transform.position + Vector3.up * 0.5f, Quaternion.identity);
            popup.GetComponent<DamagePopup>().Setup(finalDamage, isCrit, hitDirection);
        }

        if (onHealthChanged != null) onHealthChanged.Invoke(this);

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            Die();
        }
        else
        {
            if (disposition == Disposition.Neutral)
            {
                disposition = Disposition.Aggressive;
                if (onProvoked != null) onProvoked.Invoke(this);
            }
        }
    }

    protected virtual void Die()
    {
        if (IsDead) return;
        IsDead = true;

        // Zapamietaj smierc w stanie swiata (trafia do zapisu gry)
        if (rememberDeath && DeathFlag != null) WorldState.SetFlag(DeathFlag);

        Debug.Log($"{creatureName} umiera. Gracz zyskuje {expReward} EXP i {moneyReward} monet.");

        if (PlayerStats.instance != null)
        {
            PlayerStats.instance.AddLootMoney(moneyReward);
            PlayerStats.instance.AddExp(expReward);
        }

        // Zadania dowiaduja sie o zabiciu ZANIM obiekt zniknie -
        // menedzer potrzebuje jeszcze odczytac creatureName i UniqueId.
        QuestManager.ReportKill(this);

        // Dla umiejetnosci gracza (np. Szal bitewny liczy zabicia)
        if (OnAnyDeath != null) OnAnyDeath.Invoke(this);

        // WAZNE: lup wypada TERAZ, zanim obiekt zniknie
        if (onDeath != null) onDeath.Invoke(this);

        if (destroyOnDeath) Destroy(gameObject, destroyDelay);
    }
}
