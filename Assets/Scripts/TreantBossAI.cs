using UnityEngine;

// DRZEWIEC - miniboss Zaczarowanego Lasu. Wolny, ciezki, wszystko zapowiada na ziemi.
// Ataki:
// - UDERZENIE (gracz blisko): unosi konar, na ziemi przed nim czerwone kolo, potem wali
//   w ziemie - obrazenia + spowolnienie.
// - KORZENIE (gracz dalej): pod graczem i wokol niego wyrastaja korzenie (kola ostrzegawcze,
//   potem wybuch) - obrazenia + oplatanie (spowolnienie).
// - FALA KORZENI (od 2. fazy): linia korzeni biegnaca od drzewca do gracza.
// - DRUGA FAZA (ponizej 50% zycia): szybszy, czesciej atakuje, wiecej korzeni.
//
// Ustawienie prefabu: Rigidbody2D (Gravity 0, Freeze Rotation Z, Mass duza), Collider2D,
// Creature (Aggressive, duzo HP, baseDmg np. 10), StatusEffectController, ten skrypt,
// BossIntro (rozmowa przed walka). Animator opcjonalny: MoveX, MoveY, Speed,
// "Slam" (trigger), "Cast" (trigger), "Enrage" (trigger).
public class TreantBossAI : EnemyBrain
{
    [Header("Ruch")]
    public float walkSpeed = 1.3f;

    [Header("Uderzenie")]
    public float slamRange = 2.6f;
    public float slamWindUp = 0.9f;
    [Tooltip("Jak daleko przed drzewcem jest srodek uderzenia.")]
    public float slamOffset = 1.2f;
    public float slamRadius = 1.9f;
    public float slamDamageMultiplier = 1.6f;
    [Tooltip("Spowolnienie po uderzeniu (mnoznik, czas).")]
    public Vector2 slamSlow = new Vector2(0.6f, 1.5f);

    [Header("Korzenie")]
    public int rootCount = 3;
    public float rootRadius = 1.1f;
    public float rootWarnTime = 1f;
    [Tooltip("Rozrzut korzeni wokol gracza.")]
    public float rootSpread = 2.4f;
    public float rootDamageMultiplier = 1f;
    [Tooltip("Oplatanie przez korzenie (mnoznik predkosci, czas).")]
    public Vector2 rootSlow = new Vector2(0.4f, 2f);
    public float castTime = 0.6f;

    [Header("Rytm walki")]
    public Vector2 attackCooldown = new Vector2(1.6f, 2.6f);
    public float recoverTime = 0.9f;

    [Header("Druga faza (ponizej 50% zycia)")]
    [Range(0.1f, 0.9f)] public float enrageAtHealth = 0.5f;
    public float enragedSpeedMultiplier = 1.35f;
    public float enragedCooldownMultiplier = 0.65f;
    public int enragedExtraRoots = 2;
    public int rootWaveLength = 7;
    public Color enragedColor = new Color(1f, 0.75f, 0.6f, 1f);
    public string enrageNotice = "Drzewiec wpada w sza\u0142!";

    [Header("Grafika atakow (opcjonalnie)")]
    public GameObject slamVisualPrefab;
    public GameObject rootVisualPrefab;

    private enum State { Walk, SlamWindUp, CastRoots, Recover }
    private State state;
    private float timer, cooldown;
    private bool enraged;
    private Vector2 slamCenter;

    protected override void OnInit()
    {
        state = State.Walk;
        cooldown = 1f;
    }

    protected override void OnDisengage()
    {
        state = State.Walk;
    }

    protected override void Think(float dt)
    {
        timer -= dt;
        cooldown -= dt;
        CheckEnrage();

        float speed = walkSpeed * (enraged ? enragedSpeedMultiplier : 1f);
        float d = DistToPlayer;

        switch (state)
        {
            case State.Walk:
                Face(ToPlayer);
                if (d > slamRange * 0.8f)
                {
                    DesiredVelocity = Steer(ToPlayer) * speed;
                    AnimSpeedParam = 1f;
                }
                else
                {
                    DesiredVelocity = Vector2.zero;
                    AnimSpeedParam = 0f;
                }

                if (cooldown > 0f) break;
                if (d <= slamRange) StartSlam();
                else StartRoots();
                break;

            case State.SlamWindUp:
            case State.CastRoots:
                DesiredVelocity = Vector2.zero;
                AnimSpeedParam = 0f;
                if (timer <= 0f) { state = State.Recover; timer = recoverTime; }
                break;

            case State.Recover:
                DesiredVelocity = Vector2.zero;
                AnimSpeedParam = 0f;
                if (timer <= 0f)
                {
                    state = State.Walk;
                    float mul = enraged ? enragedCooldownMultiplier : 1f;
                    cooldown = Random.Range(attackCooldown.x, attackCooldown.y) * mul;
                }
                break;
        }
    }

    private void CheckEnrage()
    {
        if (enraged || creature.maxHealth <= 0) return;
        if ((float)creature.currentHealth / creature.maxHealth > enrageAtHealth) return;

        enraged = true;
        SetBaseColor(enragedColor);
        AnimTrigger("Enrage");
        if (!string.IsNullOrEmpty(enrageNotice)) PlayerNotice.Show(enrageNotice);
        cooldown = Mathf.Min(cooldown, 0.4f);
    }

    // --- Uderzenie: kolo ostrzegawcze przed nim, potem obrazenia ---
    private void StartSlam()
    {
        state = State.SlamWindUp;
        timer = slamWindUp + 0.1f;
        Face(ToPlayer);
        slamCenter = Pos + Facing * slamOffset;

        EnemyAreaHazard.Settings s = new EnemyAreaHazard.Settings
        {
            radius = slamRadius,
            warnTime = slamWindUp,
            burstDamage = Mathf.RoundToInt(Damage * slamDamageMultiplier),
            applyStatus = true,
            status = StatusEffectType.Slow,
            slowMultiplier = slamSlow.x,
            statusDuration = slamSlow.y,
            warnColor = new Color(1f, 0.2f, 0.15f, 0.3f),
            effectColor = new Color(0.55f, 0.4f, 0.25f, 0.7f)
        };
        EnemyAreaHazard.Spawn(slamCenter, s, creature, Pos, slamVisualPrefab);

        AnimTrigger("Slam");
        Play(telegraphSounds);
    }

    // --- Korzenie pod graczem i wokol niego (+ fala w 2. fazie) ---
    private void StartRoots()
    {
        state = State.CastRoots;
        timer = castTime + 0.2f;
        AnimTrigger("Cast");
        Play(telegraphSounds);

        EnemyAreaHazard.Settings s = RootSettings(rootWarnTime);
        int count = rootCount + (enraged ? enragedExtraRoots : 0);

        // Pierwszy korzen tam, dokad gracz biegnie; reszta losowo wokol
        EnemyAreaHazard.Spawn(PredictPlayer(0.4f), s, creature, Pos, rootVisualPrefab);
        for (int i = 1; i < count; i++)
        {
            Vector2 at = PlayerPos + Random.insideUnitCircle * rootSpread;
            EnemyAreaHazard.Settings si = s.Copy();
            si.warnTime = rootWarnTime + Random.Range(0f, 0.35f);
            EnemyAreaHazard.Spawn(at, si, creature, Pos, rootVisualPrefab);
        }

        // Druga faza: linia korzeni od drzewca w strone gracza, wyrastajaca po kolei
        if (enraged && rootWaveLength > 0)
        {
            Vector2 dir = ToPlayer.normalized;
            float step = rootRadius * 1.5f;
            for (int i = 1; i <= rootWaveLength; i++)
            {
                EnemyAreaHazard.Settings sw = RootSettings(0.5f + i * 0.12f);
                EnemyAreaHazard.Spawn(Pos + dir * step * i, sw, creature, Pos, rootVisualPrefab);
            }
        }
    }

    private EnemyAreaHazard.Settings RootSettings(float warn)
    {
        return new EnemyAreaHazard.Settings
        {
            radius = rootRadius,
            warnTime = warn,
            burstDamage = Mathf.RoundToInt(Damage * rootDamageMultiplier),
            applyStatus = true,
            status = StatusEffectType.Slow,
            slowMultiplier = rootSlow.x,
            statusDuration = rootSlow.y,
            warnColor = new Color(1f, 0.3f, 0.15f, 0.3f),
            effectColor = new Color(0.35f, 0.6f, 0.2f, 0.75f)
        };
    }

    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();
        Gizmos.color = new Color(1f, 0.4f, 0.1f);
        Gizmos.DrawWireSphere(transform.position, slamRange);
    }
}
