using System.Collections.Generic;
using UnityEngine;

// Wrog, ktory umie wejsc w "tryb komnaty" (Wyniszczenie): Room wola to zaraz po
// postawieniu wroga - ma od razu widziec gracza i nigdy nie odpuszczac.
public interface IRoomEnemy
{
    void EnterRoomMode(float aggroRange);
}

// WSPOLNA BAZA DLA NOWYCH PRZECIWNIKOW (dzik, wilk, leprekaun, osy, drzewiec).
// Zalatwia rzeczy, ktore kazdy wrog robi tak samo:
// - szukanie gracza, agro i gubienie agro, zglaszanie sie do CombatTracker,
// - ogluszenie (Stun) i spowolnienie (Slow) ze StatusEffectController,
// - ruch przez Rigidbody2D (klasa pochodna ustawia tylko DesiredVelocity),
// - obracanie sprite'a i parametry Animatora (MoveX, MoveY, Speed) - tylko te, ktore istnieja,
// - zabarwienie sprite'a przy zapowiedzi ataku (telegraf),
// - trafienie gracza (obrazenia, efekt z Creature.onHitStatus, "kto zabil" w podsumowaniu biegu),
// - spacerek, gdy nie walczy.
// Klasy pochodne pisza tylko Think() - czyli co robic w walce.
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Creature))]
public abstract class EnemyBrain : MonoBehaviour, IRoomEnemy
{
    [Header("Agro")]
    [Tooltip("Z jakiej odleglosci zauwaza gracza (tylko z natury agresywne). W komnacie i tak widzi z daleka.")]
    public float aggroRange = 7f;
    [Tooltip("Gdy gracz jest dalej niz tyle, zaczyna tracic zainteresowanie.")]
    public float deaggroRange = 14f;
    [Tooltip("Ile sekund gracz musi byc poza deaggroRange, zeby wrog odpuscil.")]
    public float loseAggroTime = 3f;

    [Header("Spacer (poza walka)")]
    public float wanderSpeed = 1.5f;
    public float wanderRadius = 3f;
    public Vector2 wanderPause = new Vector2(1.5f, 4f);

    [Header("Obrazenia")]
    [Tooltip("Obrazenia = Creature.baseDmg x ten mnoznik (baseDmg rosnie z glebokoscia biegu).")]
    public float damageMultiplier = 1f;

    [Header("Omijanie przeszkod")]
    [Tooltip("Jak daleko przed soba wrog sprawdza drzewa i sciany.")]
    public float avoidProbe = 0.45f;
    [Tooltip("Jak dlugo trzyma sie raz wybranej strony obchodzenia (zeby nie drgal lewo-prawo).")]
    public float detourCommitTime = 0.5f;

    [Header("Wyglad")]
    [Tooltip("Pusty = pierwszy SpriteRenderer na obiekcie lub dzieciach.")]
    public SpriteRenderer spriteRenderer;
    [Tooltip("Czy grafika patrzy w prawo (do odbijania w poziomie). Gdy Animator ma parametr MoveX, odbijanie wylacza sie samo.")]
    public bool spriteFacesRight = true;
    public bool flipSprite = true;
    [Tooltip("Kolor zapowiedzi ataku - gracz ma zdazyc zareagowac.")]
    public Color telegraphColor = new Color(1f, 0.45f, 0.35f, 1f);

    [Header("Dzwieki (opcjonalnie)")]
    public AudioClip[] attackSounds;
    public AudioClip[] telegraphSounds;
    [Range(0f, 1f)] public float soundVolume = 0.7f;

    // --- dla klas pochodnych ---
    protected Rigidbody2D rb;
    protected Animator anim;
    protected Creature creature;
    protected StatusEffectController status;
    protected Transform player;
    protected StatusEffectController playerStatus;

    protected bool IsEngaged { get; private set; }
    protected bool RoomMode { get; private set; }
    protected Vector2 DesiredVelocity;          // ustawiane w Think, wykonywane w FixedUpdate
    protected Vector2 Facing = Vector2.down;
    protected float AnimSpeedParam;             // 0 stoi, 1 idzie, 2 biegnie

    // Pomocnicze
    protected Vector2 Pos { get { return rb != null ? rb.position : (Vector2)transform.position; } }
    protected Vector2 PlayerPos { get { return player != null ? (Vector2)player.position : Pos; } }
    protected Vector2 ToPlayer { get { return PlayerPos - Pos; } }
    protected float DistToPlayer { get { return ToPlayer.magnitude; } }
    protected Vector2 PlayerVelocity { get; private set; }

    // Mnoznik trudnosci z komnaty: Room podnosi baseDmg przed Start, wiec stosunek
    // obecnego baseDmg do tego z Awake mowi, o ile wrog jest silniejszy.
    protected float DifficultyScale { get; private set; } = 1f;
    protected int Damage { get { return Mathf.Max(1, Mathf.RoundToInt(creature.baseDmg * damageMultiplier)); } }

    private Disposition originalDisposition;
    private float outOfRangeTimer;
    private Vector2 home;
    private Vector2 wanderTarget;
    private float wanderTimer;
    private bool wandering;
    private Color baseColor = Color.white;
    private float tintTimer;
    private Color tintColor;
    private bool tintPulse;
    private Vector2 lastPlayerPos;
    private int baseDmgAtAwake;
    private HashSet<int> animParams;
    private int detourSide;
    private float detourTimer;
    private Vector2 lastFixedPos;
    private float expectedStep;

    // Ile sekund wrog chce isc, a stoi w miejscu (zaklinowany). Klasy pochodne moga na to reagowac.
    protected float StuckTime { get; private set; }

    // ===============================================================
    // CYKL ZYCIA
    // ===============================================================
    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        if (anim == null) anim = GetComponentInChildren<Animator>();
        creature = GetComponent<Creature>();
        status = GetComponent<StatusEffectController>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        baseDmgAtAwake = Mathf.Max(1, creature.baseDmg);

        if (anim != null)
        {
            animParams = new HashSet<int>();
            foreach (AnimatorControllerParameter p in anim.parameters) animParams.Add(p.nameHash);
        }

        // Animacje w 4 kierunkach (MoveX/MoveY) same obracaja postac - nie odbijamy sprite'a
        if (HasParam("MoveX")) flipSprite = false;
    }

    protected virtual void Start()
    {
        originalDisposition = creature.disposition;
        home = Pos;
        wanderTarget = home;
        wanderTimer = Random.Range(wanderPause.x, wanderPause.y);
        DifficultyScale = Mathf.Max(0.1f, (float)creature.baseDmg / baseDmgAtAwake);
        if (spriteRenderer != null) baseColor = spriteRenderer.color;
        FindPlayer();
        OnInit();
    }

    // Wolane raz po Start - tu klasa pochodna ustawia swoj stan poczatkowy
    protected virtual void OnInit() { }

    // Co robic w walce. dt = Time.deltaTime. Ustaw DesiredVelocity i AnimSpeedParam.
    protected abstract void Think(float dt);

    // Wolane, gdy wrog przestaje walczyc (gracz uciekl albo zginal) - przerwij ataki
    protected virtual void OnDisengage() { }

    public virtual void EnterRoomMode(float range)
    {
        RoomMode = true;
        aggroRange = Mathf.Max(aggroRange, range);
        deaggroRange = Mathf.Max(deaggroRange, range * 2f);
    }

    protected virtual void Update()
    {
        if (creature.IsDead)
        {
            SetEngaged(false);
            DesiredVelocity = Vector2.zero;
            return;
        }

        if (player == null) FindPlayer();
        if (player == null) return;

        float dt = Time.deltaTime;
        if (dt > 0f) PlayerVelocity = Vector2.Lerp(PlayerVelocity, ((Vector2)player.position - lastPlayerPos) / dt, 0.25f);
        lastPlayerPos = player.position;

        UpdateAggro(dt);
        UpdateTint(dt);

        if (status != null && status.IsStunned)
        {
            DesiredVelocity = Vector2.zero;
            UpdateAnimator();
            return;
        }

        bool playerDead = PlayerStats.instance != null && PlayerStats.instance.IsDead;
        if (IsEngaged && !playerDead) Think(dt);
        else Wander(dt);

        UpdateFacingSprite();
        UpdateAnimator();
    }

    protected virtual void FixedUpdate()
    {
        if (creature.IsDead) return;
        if (status != null && status.IsStunned) return;

        // Wykrywanie zaklinowania: chcial przejsc expectedStep, a przeszedl duzo mniej
        float moved = (rb.position - lastFixedPos).magnitude;
        if (expectedStep > 0.01f && moved < expectedStep * 0.25f) StuckTime += Time.fixedDeltaTime;
        else StuckTime = 0f;
        lastFixedPos = rb.position;

        float slow = status != null ? status.MoveSpeedMultiplier : 1f;
        Vector2 step = DesiredVelocity * slow * Time.fixedDeltaTime;
        expectedStep = step.magnitude;
        if (expectedStep > 0.0001f) rb.MovePosition(rb.position + step);
    }

    protected void ResetStuck() { StuckTime = 0f; }

    // Kierunek ruchu omijajacy przeszkody: najpierw prosto, potem coraz mocniej w bok.
    // Raz wybrana strona obchodzenia trzyma sie przez detourCommitTime, wiec wrog
    // slizga sie wzdluz drzewa zamiast drgac lewo-prawo. Zero = nie ma ktoredy.
    private static readonly float[] detourAngles = { 35f, 70f, 105f, 140f };
    protected Vector2 Steer(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return Vector2.zero;
        dir.Normalize();

        detourTimer -= Time.deltaTime;
        if (detourTimer <= 0f) detourSide = 0;
        if (detourSide == 0 && !IsBlocked(dir, avoidProbe)) return dir;

        int first = detourSide != 0 ? detourSide : (Random.value < 0.5f ? 1 : -1);
        for (int pass = 0; pass < 2; pass++)
        {
            int side = pass == 0 ? first : -first;
            foreach (float a in detourAngles)
            {
                Vector2 d = Rotate(dir, a * side);
                if (IsBlocked(d, avoidProbe)) continue;
                detourSide = side;
                detourTimer = detourCommitTime;
                return d;
            }
        }
        detourSide = 0;
        return Vector2.zero;
    }

    protected static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(c * v.x - s * v.y, s * v.x + c * v.y);
    }

    protected virtual void OnDisable()
    {
        CombatTracker.Unregister(this);
        IsEngaged = false;
        ClearTint();
    }

    protected virtual void OnDestroy()
    {
        CombatTracker.Unregister(this);
    }

    private void FindPlayer()
    {
        if (PlayerStats.instance != null) player = PlayerStats.instance.transform;
        else
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (player != null)
        {
            playerStatus = player.GetComponent<StatusEffectController>();
            lastPlayerPos = player.position;
        }
    }

    // ===============================================================
    // AGRO
    // ===============================================================
    private void UpdateAggro(float dt)
    {
        float d = DistToPlayer;
        if (!IsEngaged)
        {
            if (creature.disposition != Disposition.Aggressive) return;
            bool provoked = originalDisposition != Disposition.Aggressive;
            if (RoomMode || provoked || d <= aggroRange)
            {
                SetEngaged(true);
                outOfRangeTimer = 0f;
            }
            return;
        }

        if (RoomMode) return;   // w komnacie nie odpuszcza

        if (d > deaggroRange)
        {
            outOfRangeTimer += dt;
            if (outOfRangeTimer >= loseAggroTime)
            {
                SetEngaged(false);
                creature.disposition = originalDisposition;
                outOfRangeTimer = 0f;
            }
        }
        else outOfRangeTimer = 0f;
    }

    private void SetEngaged(bool engaged)
    {
        if (IsEngaged == engaged) return;
        IsEngaged = engaged;
        if (engaged) CombatTracker.Register(this);
        else
        {
            CombatTracker.Unregister(this);
            ClearTint();
            DesiredVelocity = Vector2.zero;
            OnDisengage();
        }
    }

    // Spacer wokol miejsca startu, gdy nie walczy
    private void Wander(float dt)
    {
        if (wandering)
        {
            Vector2 to = wanderTarget - Pos;
            if (to.magnitude < 0.15f)
            {
                wandering = false;
                wanderTimer = Random.Range(wanderPause.x, wanderPause.y);
                DesiredVelocity = Vector2.zero;
                AnimSpeedParam = 0f;
            }
            else
            {
                DesiredVelocity = to.normalized * wanderSpeed;
                Face(to);
                AnimSpeedParam = 1f;
            }
            return;
        }

        DesiredVelocity = Vector2.zero;
        AnimSpeedParam = 0f;
        wanderTimer -= dt;
        if (wanderTimer <= 0f && wanderRadius > 0f)
        {
            wanderTarget = home + Random.insideUnitCircle * wanderRadius;
            wandering = true;
        }
    }

    // ===============================================================
    // POMOCNICZE DLA KLAS POCHODNYCH
    // ===============================================================
    protected void Face(Vector2 dir)
    {
        if (dir.sqrMagnitude > 0.0001f) Facing = dir.normalized;
    }

    // Trafienie gracza, jesli jest w promieniu od punktu. Zwraca true przy trafieniu.
    protected bool TryHitPlayer(int damage, float radius, Vector2 from, bool applyOnHitStatus = true)
    {
        PlayerStats ps = PlayerStats.instance;
        if (ps == null || ps.IsDead || player == null) return false;
        if (Vector2.Distance(from, PlayerPos) > radius) return false;
        if (ps.IsInvincible()) return false;   // dash daje nietykalnosc

        Vector2 dir = (PlayerPos - from).normalized;
        if (dir.sqrMagnitude < 0.01f) dir = Facing;
        ps.TakeDamage(damage, false, dir);
        RunTracker.NoteAttacker(creature);
        if (applyOnHitStatus && playerStatus != null) creature.onHitStatus.TryProc(playerStatus);
        return true;
    }

    // Czy po drodze jest sciana/przeszkoda (nie gracz i nie inne stworzenie)?
    private static readonly RaycastHit2D[] castHits = new RaycastHit2D[8];
    protected bool IsBlocked(Vector2 dir, float distance)
    {
        if (rb == null || dir.sqrMagnitude < 0.0001f) return false;
        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = false;
        filter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
        int n = rb.Cast(dir.normalized, filter, castHits, distance);
        for (int i = 0; i < n; i++)
        {
            Collider2D c = castHits[i].collider;
            if (c == null) continue;
            if (c.CompareTag("Player")) continue;
            if (c.GetComponentInParent<Creature>() != null) continue;
            return true;
        }
        return false;
    }

    // Gdzie bedzie gracz za 'seconds' (proste przewidywanie ruchu)
    protected Vector2 PredictPlayer(float seconds)
    {
        return PlayerPos + Vector2.ClampMagnitude(PlayerVelocity, 8f) * seconds;
    }

    protected int Scaled(int value)
    {
        return Mathf.Max(1, Mathf.RoundToInt(value * DifficultyScale));
    }

    protected void Play(AudioClip[] clips)
    {
        if (clips != null && clips.Length > 0) SoundManager.Play(clips, soundVolume);
    }

    // --- telegraf (zabarwienie) ---
    protected void Tint(Color c, float duration, bool pulse = true)
    {
        tintColor = c;
        tintTimer = duration;
        tintPulse = pulse;
    }

    // Nowy "normalny" kolor (np. drzewiec w 2. fazie) - telegraf wraca potem do niego
    protected void SetBaseColor(Color c)
    {
        baseColor = c;
        if (spriteRenderer != null && tintTimer <= 0f) spriteRenderer.color = c;
    }

    protected void ClearTint()
    {
        tintTimer = 0f;
        if (spriteRenderer != null) spriteRenderer.color = baseColor;
    }

    private void UpdateTint(float dt)
    {
        if (spriteRenderer == null || tintTimer <= 0f) return;
        tintTimer -= dt;
        if (tintTimer <= 0f) { spriteRenderer.color = baseColor; return; }
        float k = tintPulse ? 0.55f + 0.45f * Mathf.Sin(Time.time * 28f) : 1f;
        spriteRenderer.color = Color.Lerp(baseColor, tintColor, k);
    }

    // --- Animator: ustawiamy tylko parametry, ktore istnieja ---
    protected bool HasParam(string name)
    {
        return animParams != null && animParams.Contains(Animator.StringToHash(name));
    }

    protected void AnimTrigger(string name) { if (HasParam(name)) anim.SetTrigger(name); }
    protected void AnimBool(string name, bool v) { if (HasParam(name)) anim.SetBool(name, v); }
    protected void AnimFloat(string name, float v) { if (HasParam(name)) anim.SetFloat(name, v); }

    private void UpdateAnimator()
    {
        if (anim == null) return;
        AnimFloat("MoveX", Facing.x);
        AnimFloat("MoveY", Facing.y);
        AnimFloat("Speed", AnimSpeedParam);
    }

    private void UpdateFacingSprite()
    {
        if (!flipSprite || spriteRenderer == null) return;
        if (Mathf.Abs(Facing.x) < 0.05f) return;
        bool lookLeft = Facing.x < 0f;
        spriteRenderer.flipX = spriteFacesRight ? lookLeft : !lookLeft;
    }

    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, aggroRange);
        Gizmos.color = new Color(1f, 0.8f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, deaggroRange);
    }
}
