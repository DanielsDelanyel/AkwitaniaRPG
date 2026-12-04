using UnityEngine;

// DZIK (wersja 2, 2026-12-03) - madrzejszy niz "stoj, szarzuj w punkt, stoj".
//
// W walce:
// 1. PODCHODZI do gracza (a jesli gracz jest za blisko - odskakuje, zeby miec rozbieg).
// 2. ZAPOWIADA szarze: staje, grzebie racica i czerwienieje (prepTime) - czas na unik.
// 3. SZARZUJE w ustalonym kierunku (celuje tam, dokad gracz biegnie) i PRZEBIEGA dalej,
//    zamiast stawac w miejscu, gdzie gracz byl. Trafia raz na szarze.
// 4. Gdy wbije sie w sciane albo drzewo - jest OGLUSZONY (dazeTime) i latwo go bic.
// 5. Po szarzy naprawde ODPOCZYWA (recoverTime) - to okno na kontre.
//
// Pola i parametry Animatora jak wczesniej (MoveX, MoveY, Speed, Attack), wiec prefab Boar dziala bez zmian.
// Nowe opcjonalne parametry Animatora: "Prep" (trigger zapowiedzi), "Dazed" (bool).
public class CreatureAI : EnemyBrain
{
    [Header("Ruch")]
    [Tooltip("Predkosc chodu (podchodzenie do gracza).")]
    public float walkSpeed = 2f;

    [Header("Szarza")]
    public float runSpeed = 7f;
    [Tooltip("Zapowiedz szarzy - stoi, grzebie racica i czerwienieje.")]
    public float prepTime = 0.7f;
    public int attackDamage = 15;
    [Tooltip("Z jakiej odleglosci zaczyna szarze.")]
    public float chargeRange = 7f;
    [Tooltip("Gdy gracz jest blizej - dzik najpierw odskakuje, zeby wziac rozbieg.")]
    public float minChargeDistance = 2.2f;
    [Tooltip("O ile przebiega dalej za punktem, w ktory celowal.")]
    public float overshoot = 2.5f;
    [Tooltip("Jak bardzo celuje tam, dokad gracz biegnie (sekundy wyprzedzenia). 0 = w obecna pozycje.")]
    public float aimLead = 0.25f;
    [Tooltip("Promien trafienia w trakcie szarzy.")]
    public float hitRadius = 0.9f;

    [Header("Po szarzy")]
    [Tooltip("Odpoczynek po szarzy - okno na kontre gracza.")]
    public float recoverTime = 1.2f;
    [Tooltip("Ogluszenie po uderzeniu w sciane.")]
    public float dazeTime = 1.8f;
    public Color dazedColor = new Color(0.65f, 0.7f, 1f, 1f);
    [Tooltip("Losowa przerwa miedzy szarzami (min, max).")]
    public Vector2 chargeCooldown = new Vector2(0.4f, 1.2f);

    private enum State { Approach, BackOff, Prep, Charge, Recover, Dazed }
    private State state;
    private float timer;
    private float cooldown;
    private Vector2 chargeDir;
    private float chargeLeft;
    private bool hitThisCharge;

    protected override void Awake()
    {
        base.Awake();
        wanderSpeed = walkSpeed * 0.8f;
    }

    protected override void OnInit()
    {
        state = State.Approach;
    }

    protected override void OnDisengage()
    {
        state = State.Approach;
        AnimBool("Dazed", false);
    }

    protected override void Think(float dt)
    {
        timer -= dt;
        cooldown -= dt;
        Vector2 to = ToPlayer;
        float d = to.magnitude;

        switch (state)
        {
            case State.Approach:
                Face(to);
                if (cooldown <= 0f && d <= chargeRange)
                {
                    if (d < minChargeDistance) { state = State.BackOff; timer = 0.45f; break; }
                    StartPrep();
                    break;
                }
                // Za daleko albo jeszcze odpoczywa: podchodzi, ale trzyma lekki dystans
                if (d > minChargeDistance + 0.5f)
                {
                    DesiredVelocity = Steer(to) * walkSpeed;
                    AnimSpeedParam = 1f;
                }
                else
                {
                    DesiredVelocity = Vector2.zero;
                    AnimSpeedParam = 0f;
                }
                break;

            case State.BackOff:
                // Odskok tylem, zeby wziac rozbieg
                Face(to);
                DesiredVelocity = -to.normalized * walkSpeed * 1.6f;
                AnimSpeedParam = 1f;
                if (timer <= 0f || IsBlocked(-to, 0.3f)) StartPrep();
                break;

            case State.Prep:
                // Stoi i patrzy na gracza - kierunek ustala dopiero na koncu zapowiedzi
                DesiredVelocity = Vector2.zero;
                AnimSpeedParam = 0f;
                Face(to);
                if (timer <= 0f) StartCharge();
                break;

            case State.Charge:
                DesiredVelocity = chargeDir * runSpeed;
                AnimSpeedParam = 2f;
                Face(chargeDir);
                chargeLeft -= runSpeed * dt;

                if (!hitThisCharge && TryHitPlayer(Scaled(attackDamage), hitRadius, Pos))
                {
                    hitThisCharge = true;
                    AnimTrigger("Attack");
                    Play(attackSounds);
                }

                if (IsBlocked(chargeDir, 0.25f)) { StartDazed(); break; }
                if (chargeLeft <= 0f || timer <= 0f) StartRecover(recoverTime);
                break;

            case State.Recover:
                DesiredVelocity = Vector2.zero;
                AnimSpeedParam = 0f;
                if (timer <= 0f) EndRecover();
                break;

            case State.Dazed:
                DesiredVelocity = Vector2.zero;
                AnimSpeedParam = 0f;
                if (timer <= 0f) { AnimBool("Dazed", false); EndRecover(); }
                break;
        }
    }

    private void StartPrep()
    {
        state = State.Prep;
        timer = prepTime;
        DesiredVelocity = Vector2.zero;
        Tint(telegraphColor, prepTime);
        AnimTrigger("Prep");
        Play(telegraphSounds);
    }

    private void StartCharge()
    {
        Vector2 aim = PredictPlayer(aimLead);
        Vector2 dir = aim - Pos;
        if (dir.sqrMagnitude < 0.01f) dir = Facing;
        chargeDir = dir.normalized;
        chargeLeft = dir.magnitude + overshoot;
        hitThisCharge = false;
        state = State.Charge;
        timer = 2.5f;   // zabezpieczenie, gdyby w cos utknal
        ClearTint();
    }

    private void StartRecover(float time)
    {
        state = State.Recover;
        timer = time;
        DesiredVelocity = Vector2.zero;
        if (!hitThisCharge) AnimTrigger("Attack");
    }

    private void StartDazed()
    {
        state = State.Dazed;
        timer = dazeTime;
        DesiredVelocity = Vector2.zero;
        Tint(dazedColor, dazeTime, false);
        AnimBool("Dazed", true);
    }

    private void EndRecover()
    {
        state = State.Approach;
        cooldown = Random.Range(chargeCooldown.x, chargeCooldown.y);
    }

    // Stary dzik zadawal obrazenia przy zderzeniu - zostawiamy to jako zapas
    // (np. gdy gracz sam wbiegnie w szarzujacego dzika).
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (state != State.Charge || hitThisCharge) return;
        if (!collision.gameObject.CompareTag("Player")) return;
        if (TryHitPlayer(Scaled(attackDamage), 999f, Pos))
        {
            hitThisCharge = true;
            AnimTrigger("Attack");
            Play(attackSounds);
        }
    }

    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, chargeRange);
    }
}
