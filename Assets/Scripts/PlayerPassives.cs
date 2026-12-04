using System.Collections.Generic;
using UnityEngine;

// UMIEJETNOSCI PASYWNE GRACZA - dzialaja same, gdy sa odblokowane w drzewku.
// Kazda to zwykly SkillData z Effect Type = Passive i wybranym Passive Kind
// (opis pol w SkillData.cs, przy enumie PassiveKind).
//
// Ustawienie: NIC. PlayerSkills sam dokleja ten skrypt do gracza.
public class PlayerPassives : MonoBehaviour
{
    public static PlayerPassives instance;

    [Tooltip("Napisy nad glowa przy zadzialaniu (Drugi oddech, Cien po dashu).")]
    public bool showNotices = true;

    private PlayerStats stats;
    private TopDownMovement movement;
    private readonly List<SkillData> active = new List<SkillData>();

    // Szal bitewny
    private int frenzyStacks;
    private float frenzyTimer;
    // Drugi oddech
    private bool secondWindUsed;
    // Cien po dashu
    private bool wasDashing;
    private float dashCritTimer;

    void Awake()
    {
        instance = this;
        stats = GetComponent<PlayerStats>();
        movement = GetComponent<TopDownMovement>();
    }

    void OnEnable()
    {
        Creature.OnAnyDeath += OnCreatureDied;
        if (stats != null) stats.onAfterDamage += OnPlayerDamaged;
    }

    void Start()
    {
        if (PlayerSkills.instance != null) PlayerSkills.instance.onSkillsChanged += Refresh;
        Refresh();
    }

    void OnDisable()
    {
        Creature.OnAnyDeath -= OnCreatureDied;
        if (stats != null) stats.onAfterDamage -= OnPlayerDamaged;
    }

    void OnDestroy()
    {
        if (PlayerSkills.instance != null) PlayerSkills.instance.onSkillsChanged -= Refresh;
        if (instance == this) instance = null;
    }

    // ===============================================================
    // LISTA ODBLOKOWANYCH PASYWNYCH
    // ===============================================================
    public void Refresh()
    {
        active.Clear();
        SkillDatabase db = SkillDatabase.Instance;
        PlayerSkills ps = PlayerSkills.instance;
        if (db != null && db.allSkills != null && ps != null)
        {
            foreach (SkillData s in db.allSkills)
                if (s != null && s.effectType == SkillEffectType.Passive && s.passiveKind != PassiveKind.None && ps.IsUnlocked(s))
                    active.Add(s);
        }

        // Nowy bieg = umiejetnosci wyczyszczone -> Drugi oddech znow gotowy
        if (Get(PassiveKind.SecondWind) == null) secondWindUsed = false;
        if (Get(PassiveKind.BattleFrenzy) == null) frenzyStacks = 0;

        ApplyStaticBonuses();
    }

    public SkillData Get(PassiveKind kind)
    {
        foreach (SkillData s in active) if (s.passiveKind == kind) return s;
        return null;
    }

    // Ulepszenie konkretnej umiejetnosci (Koscana horda -> Powstanie Szkieletow itd.)
    public SkillData GetUpgrade(SkillData target, PassiveKind kind)
    {
        if (target == null) return null;
        foreach (SkillData s in active)
            if (s.passiveKind == kind && (s.upgradesSkill == null || s.upgradesSkill == target)) return s;
        return null;
    }

    private void ApplyStaticBonuses()
    {
        if (stats == null) return;
        SkillData gold = Get(PassiveKind.GoldenTongue);
        stats.goldGainMultiplier = 1f + (gold != null ? gold.passiveValue / 100f : 0f);
        stats.bonusDiscount = gold != null ? gold.passiveValue2 / 100f : 0f;
    }

    // ===============================================================
    // DZIALANIE
    // ===============================================================
    void Update()
    {
        if (stats == null) return;
        float dt = Time.deltaTime;

        // --- Szal bitewny: stosy wygasaja razem po czasie od ostatniego zabicia ---
        SkillData frenzy = Get(PassiveKind.BattleFrenzy);
        if (frenzyStacks > 0)
        {
            frenzyTimer -= dt;
            if (frenzyTimer <= 0f || frenzy == null) frenzyStacks = 0;
        }
        stats.bonusDamagePercent = frenzy != null ? frenzyStacks * frenzy.passiveValue : 0f;

        // --- Cien po dashu: koniec dasha daje bonus do krytyka na jeden cios ---
        SkillData dashCrit = Get(PassiveKind.DashCrit);
        bool dashing = movement != null && movement.IsDashing;
        if (dashCrit != null && wasDashing && !dashing)
        {
            stats.tempCritBonus = dashCrit.passiveValue;
            dashCritTimer = dashCrit.passiveDuration > 0f ? dashCrit.passiveDuration : 3f;
        }
        wasDashing = dashing;

        if (dashCritTimer > 0f)
        {
            dashCritTimer -= dt;
            if (dashCritTimer <= 0f) stats.tempCritBonus = 0f;   // nie uderzyl na czas - bonus przepada
        }
    }

    private void OnCreatureDied(Creature c)
    {
        if (c == null || c.GetComponent<SummonedCreature>() != null) return;   // wlasne szkielety sie nie licza

        SkillData frenzy = Get(PassiveKind.BattleFrenzy);
        if (frenzy == null) return;

        frenzyStacks = Mathf.Min(frenzy.passiveMaxStacks, frenzyStacks + 1);
        frenzyTimer = frenzy.passiveDuration > 0f ? frenzy.passiveDuration : 5f;
    }

    private void OnPlayerDamaged()
    {
        SkillData sw = Get(PassiveKind.SecondWind);
        if (sw == null || secondWindUsed || stats == null) return;

        int max = stats.maxHealth;
        if (max <= 0) return;
        float threshold = (sw.passiveValue > 0f ? sw.passiveValue : 25f) / 100f;
        if (stats.currentHealth > max * threshold) return;

        // Ratuje tez przed smiercia: leczy od zera albo od obecnego zdrowia
        secondWindUsed = true;
        int heal = Mathf.RoundToInt(max * (sw.passiveValue2 > 0f ? sw.passiveValue2 : 30f) / 100f);
        stats.currentHealth = Mathf.Min(max, Mathf.Max(0, stats.currentHealth) + heal);
        if (stats.onHealthChangedCallback != null) stats.onHealthChangedCallback.Invoke();

        if (showNotices) PlayerNotice.Show(sw.skillName + "!");
    }
}
