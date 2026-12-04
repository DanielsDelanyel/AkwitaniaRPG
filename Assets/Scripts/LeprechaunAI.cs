using UnityEngine;

// LEPREKAUN - tanczy na dystans i co jakis czas rzuca w gracza flaszka z trujacym gazem.
// 1. Trzyma sie w pierscieniu preferredRange wokol gracza, przemieszcza sie podskokami.
// 2. Co jakis czas TANCZY w miejscu (wtedy latwo go dopasc - okno na atak).
// 3. RZUCA gaz: zapowiedz (zielenieje), flaszka leci lukiem w miejsce, do ktorego gracz
//    biegnie, na ziemi rysuje sie kolo ostrzegawcze, potem zostaje trujaca chmura.
// 4. Gdy gracz podejdzie za blisko - odskakuje i czasem zostawia za soba chmure ("pierdnie").
//
// Ustawienie prefabu: Rigidbody2D (Gravity 0, Freeze Rotation Z), Collider2D, Creature
// (Aggressive, malo HP, np. WIT 2), StatusEffectController, ten skrypt.
// Gaz dziala bez grafiki (rysuje kolka). Wlasna grafika chmury: pole Gas Visual Prefab.
// Animator opcjonalny: MoveX, MoveY, Speed, "Dance" (bool), "Cast" (trigger).
public class LeprechaunAI : EnemyBrain
{
    [Header("Dystans")]
    public Vector2 preferredRange = new Vector2(3.5f, 7f);
    [Tooltip("Blizej niz to - ucieka.")]
    public float fleeRange = 2.2f;

    [Header("Podskoki")]
    public float hopSpeed = 5.5f;
    public float hopTime = 0.22f;
    public Vector2 hopPause = new Vector2(0.15f, 0.45f);

    [Header("Taniec")]
    public Vector2 danceTime = new Vector2(1.2f, 2.2f);
    [Range(0f, 1f)] public float danceChance = 0.35f;

    [Header("Gaz")]
    public Vector2 gasCooldown = new Vector2(3f, 5f);
    [Tooltip("Zapowiedz rzutu (leprekaun zielenieje).")]
    public float castTime = 0.5f;
    public Color castColor = new Color(0.5f, 1f, 0.4f, 1f);
    [Tooltip("Jak bardzo celuje tam, dokad gracz biegnie (sekundy).")]
    public float aimLead = 0.5f;
    [Tooltip("Ustawienia chmury: promien, czas lotu/zapowiedzi, jak dlugo wisi, trucizna.")]
    public EnemyAreaHazard.Settings gas = new EnemyAreaHazard.Settings
    {
        radius = 1.4f,
        warnTime = 0.9f,
        lobProjectile = true,
        lingerTime = 3.5f,
        tickInterval = 0.5f,
        applyStatus = true,
        status = StatusEffectType.Poison,
        statusTickDamage = 2,
        statusTickInterval = 0.5f,
        statusDuration = 3f,
        warnColor = new Color(0.4f, 1f, 0.3f, 0.3f),
        effectColor = new Color(0.45f, 0.85f, 0.25f, 0.5f)
    };
    public GameObject gasVisualPrefab;
    [Range(0f, 1f)] public float fartOnFleeChance = 0.4f;
    [Tooltip("Najkrotsza przerwa miedzy chmurami zostawianymi przy ucieczce.")]
    public float fartCooldown = 4f;
    [Tooltip("Ile chmur jednego leprekauna moze wisiec naraz. Kolejny rzut czeka, az ktoras zniknie.")]
    public int maxActiveClouds = 2;
    [Tooltip("Przerwa miedzy kolejnymi ucieczkami (zeby przyparty do drzewa nie panikowal co klatke).")]
    public float fleeCooldown = 0.8f;

    private enum State { Hop, Pause, Dance, Cast }
    private State state;
    private float timer;
    private float gasTimer;
    private Vector2 hopDir;
    private float danceFlipTimer;
    private float fartTimer;
    private float fleeTimer;
    private readonly System.Collections.Generic.List<EnemyAreaHazard> clouds = new System.Collections.Generic.List<EnemyAreaHazard>();

    protected override void OnInit()
    {
        state = State.Pause;
        timer = 0.5f;
        gasTimer = Random.Range(1.5f, gasCooldown.y);
    }

    protected override void OnDisengage()
    {
        AnimBool("Dance", false);
        state = State.Pause;
    }

    protected override void Think(float dt)
    {
        timer -= dt;
        gasTimer -= dt;
        fartTimer -= dt;
        fleeTimer -= dt;
        float d = DistToPlayer;

        // Ucieczka ma pierwszenstwo (poza samym rzutem). Raz na fleeCooldown, nie co klatke.
        if (d < fleeRange && fleeTimer <= 0f && state != State.Cast && state != State.Hop)
        {
            fleeTimer = fleeCooldown;
            AnimBool("Dance", false);

            if (fartTimer <= 0f && Random.value < fartOnFleeChance)
            {
                fartTimer = fartCooldown;
                ThrowGas(Pos, false);
            }

            // Ucieka od gracza, obchodzac drzewa; jak nie ma ktoredy - probuje w bok
            Vector2 away = Steer(-ToPlayer);
            if (away == Vector2.zero) away = Steer(Vector2.Perpendicular(ToPlayer));
            if (away == Vector2.zero) away = Steer(-Vector2.Perpendicular(ToPlayer));

            if (away != Vector2.zero) StartHop(away, 1.6f);
            else { state = State.Pause; timer = 0.4f; }   // przyparty: stoi i przyjmuje ciosy
            return;
        }

        switch (state)
        {
            case State.Hop:
                DesiredVelocity = hopDir * hopSpeed;
                AnimSpeedParam = 1f;
                if (timer <= 0f || IsBlocked(hopDir, 0.25f))
                {
                    state = State.Pause;
                    timer = Random.Range(hopPause.x, hopPause.y);
                }
                break;

            case State.Pause:
                DesiredVelocity = Vector2.zero;
                AnimSpeedParam = 0f;
                Face(ToPlayer);
                if (timer > 0f) break;

                if (gasTimer <= 0f && d <= preferredRange.y + 2f) { StartCast(); break; }
                if (d >= preferredRange.x && d <= preferredRange.y && Random.value < danceChance) { StartDance(); break; }
                StartHop(ChooseHopDir(d), 1f);
                break;

            case State.Dance:
                // Taniec w miejscu: podryguje i obraca sie w lewo-prawo
                DesiredVelocity = Vector2.zero;
                AnimSpeedParam = 0f;
                danceFlipTimer -= dt;
                if (danceFlipTimer <= 0f)
                {
                    danceFlipTimer = 0.25f;
                    Face(new Vector2(-Mathf.Sign(Facing.x == 0f ? 1f : Facing.x), 0f));
                }
                if (timer <= 0f)
                {
                    AnimBool("Dance", false);
                    if (gasTimer <= 1f) StartCast();
                    else { state = State.Pause; timer = 0.1f; }
                }
                break;

            case State.Cast:
                DesiredVelocity = Vector2.zero;
                AnimSpeedParam = 0f;
                Face(ToPlayer);
                if (timer <= 0f)
                {
                    ThrowGas(PredictPlayer(aimLead + gas.warnTime * 0.5f), true);
                    gasTimer = Random.Range(gasCooldown.x, gasCooldown.y);
                    state = State.Pause;
                    timer = 0.35f;
                }
                break;
        }
    }

    // Skacze tak, zeby zostac w pierscieniu wokol gracza, z odrobina przypadku
    private Vector2 ChooseHopDir(float d)
    {
        Vector2 toP = ToPlayer.normalized;
        Vector2 side = Vector2.Perpendicular(toP) * (Random.value < 0.5f ? 1f : -1f);
        Vector2 dir;
        if (d > preferredRange.y) dir = toP + side * 0.4f;
        else if (d < preferredRange.x) dir = -toP + side * 0.4f;
        else dir = side + Random.insideUnitCircle * 0.3f;
        dir.Normalize();
        if (IsBlocked(dir, hopSpeed * hopTime)) dir = -dir;
        return dir;
    }

    private void StartHop(Vector2 dir, float lengthMultiplier)
    {
        state = State.Hop;
        hopDir = dir.sqrMagnitude > 0.01f ? dir.normalized : Random.insideUnitCircle.normalized;
        timer = hopTime * lengthMultiplier;
        Face(hopDir);
    }

    private void StartDance()
    {
        state = State.Dance;
        timer = Random.Range(danceTime.x, danceTime.y);
        danceFlipTimer = 0.25f;
        AnimBool("Dance", true);
    }

    private void StartCast()
    {
        state = State.Cast;
        timer = castTime;
        Tint(castColor, castTime);
        AnimTrigger("Cast");
        Play(telegraphSounds);
    }

    private void ThrowGas(Vector2 at, bool lob)
    {
        // Limit chmur naraz - bez tego przyparty leprekaun zasnulby gazem cala komnate
        clouds.RemoveAll(c => c == null);
        if (clouds.Count >= Mathf.Max(1, maxActiveClouds)) return;

        EnemyAreaHazard.Settings s = gas.Copy();
        s.lobProjectile = lob && gas.lobProjectile;
        if (!lob) s.warnTime = 0.35f;   // chmura za soba - krotka zapowiedz
        s.statusTickDamage = Scaled(gas.statusTickDamage);
        s.tickDamage = gas.tickDamage > 0 ? Scaled(gas.tickDamage) : 0;
        clouds.Add(EnemyAreaHazard.Spawn(at, s, creature, Pos + Vector2.up * 0.4f, gasVisualPrefab));
        Play(attackSounds);
    }

    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();
        Gizmos.color = new Color(0.4f, 1f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, preferredRange.x);
        Gizmos.DrawWireSphere(transform.position, preferredRange.y);
    }
}
