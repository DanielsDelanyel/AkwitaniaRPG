using System.Collections.Generic;
using UnityEngine;

// WILK - poluje w stadzie.
// 1. KRAZY wokol gracza w bezpiecznej odleglosci (kazdy wilk ze stada ma swoje miejsce na okregu).
// 2. Co jakis czas jeden z nich (nigdy kilka naraz) PRZYCZAJA SIE (krotka zapowiedz)
// 3. i SKACZE na gracza - trafienie wywoluje KRWAWIENIE.
// 4. Zaraz po skoku szybko ODSKAKUJE i wraca do krazenia.
//
// Ustawienie prefabu: Rigidbody2D (Gravity 0, Freeze Rotation Z), Collider2D, Creature
// (Aggressive, np. WIT 4, baseDmg 6), StatusEffectController, ten skrypt.
// Animator opcjonalny: MoveX, MoveY, Speed, "Prep" (trigger), "Attack" (trigger).
public class WolfAI : EnemyBrain
{
    [Header("Krazenie")]
    public float runSpeed = 4.2f;
    [Tooltip("Promien okregu, po ktorym krazy wokol gracza.")]
    public float circleDistance = 3.4f;
    [Tooltip("Jak szybko przesuwa sie po okregu (stopnie na sekunde).")]
    public float circleDegreesPerSecond = 55f;

    [Header("Skok")]
    [Tooltip("Zapowiedz skoku (przyczajenie).")]
    public float windUpTime = 0.4f;
    public float lungeSpeed = 13f;
    [Tooltip("Maksymalna dlugosc skoku.")]
    public float lungeDistance = 5f;
    public float hitRadius = 0.75f;
    [Tooltip("Przerwa miedzy skokami tego wilka (min, max).")]
    public Vector2 attackCooldown = new Vector2(1.8f, 3.2f);
    [Tooltip("Najkrotszy odstep miedzy skokami DWOCH roznych wilkow ze stada.")]
    public float packAttackGap = 0.7f;

    [Header("Krwawienie")]
    public int bleedTickDamage = 2;
    public float bleedTickInterval = 0.5f;
    public float bleedDuration = 4f;

    [Header("Odwrot")]
    public float retreatSpeed = 7.5f;
    public float retreatTime = 0.5f;

    private enum State { Circle, WindUp, Lunge, Retreat }
    private State state;
    private float timer;
    private float cooldown;
    private float angle;
    private int circleSign = 1;
    private Vector2 lungeDir;
    private float lungeLeft;
    private bool hitThisLunge;

    // Stado: wszystkie zywe wilki dziela okrag i kolejke skokow
    private static readonly List<WolfAI> pack = new List<WolfAI>();
    private static float nextPackLunge;

    protected override void OnInit()
    {
        state = State.Circle;
        cooldown = Random.Range(0.6f, attackCooldown.y);
        circleSign = Random.value < 0.5f ? 1 : -1;
        angle = Random.Range(0f, 360f);
    }

    void OnEnable() { if (!pack.Contains(this)) pack.Add(this); }

    protected override void OnDisable()
    {
        base.OnDisable();
        pack.Remove(this);
    }

    protected override void OnDisengage()
    {
        state = State.Circle;
    }

    protected override void Think(float dt)
    {
        timer -= dt;
        cooldown -= dt;

        switch (state)
        {
            case State.Circle: DoCircle(dt); break;

            case State.WindUp:
                DesiredVelocity = Vector2.zero;
                AnimSpeedParam = 0f;
                Face(ToPlayer);
                if (timer <= 0f) StartLunge();
                break;

            case State.Lunge:
                DesiredVelocity = lungeDir * lungeSpeed;
                AnimSpeedParam = 2f;
                lungeLeft -= lungeSpeed * dt;

                if (!hitThisLunge && TryHitPlayer(Damage, hitRadius, Pos))
                {
                    hitThisLunge = true;
                    ApplyBleed();
                    Play(attackSounds);
                    StartRetreat();   // gryzie i od razu w tyl
                    break;
                }

                if (lungeLeft <= 0f || IsBlocked(lungeDir, 0.2f)) StartRetreat();
                break;

            case State.Retreat:
                Vector2 away = -ToPlayer.normalized;
                DesiredVelocity = Steer(away) * retreatSpeed;
                AnimSpeedParam = 2f;
                Face(ToPlayer);
                if (timer <= 0f)
                {
                    state = State.Circle;
                    cooldown = Random.Range(attackCooldown.x, attackCooldown.y);
                    angle = Mathf.Atan2(-ToPlayer.y, -ToPlayer.x) * Mathf.Rad2Deg;
                }
                break;
        }
    }

    private void DoCircle(float dt)
    {
        // Miejsce na okregu: kazdy wilk ze stada ma swoj kat, wiec nie tlocza sie w jednym punkcie
        int index = Mathf.Max(0, pack.IndexOf(this));
        int count = Mathf.Max(1, pack.Count);
        float slot = index * (360f / count);

        angle += circleSign * circleDegreesPerSecond * dt;
        float a = (angle + slot) * Mathf.Deg2Rad;
        Vector2 target = PlayerPos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * circleDistance;

        Vector2 to = target - Pos;
        if (to.magnitude > 0.2f)
        {
            Vector2 dir = Steer(to);
            DesiredVelocity = dir * Mathf.Min(runSpeed, to.magnitude * 4f);

            // Zaklinowany za drzewem? Zmien kierunek krazenia i przeskocz na druga strone okregu.
            if (StuckTime > 0.6f)
            {
                circleSign = -circleSign;
                angle += 120f * circleSign;
                ResetStuck();
            }
            AnimSpeedParam = 1.5f;
        }
        else
        {
            DesiredVelocity = Vector2.zero;
            AnimSpeedParam = 0f;
        }
        Face(ToPlayer);

        // Czas na skok? Tylko jeden wilk ze stada naraz.
        bool closeEnough = DistToPlayer <= lungeDistance * 0.95f;
        if (cooldown <= 0f && closeEnough && Time.time >= nextPackLunge)
        {
            nextPackLunge = Time.time + windUpTime + packAttackGap;
            state = State.WindUp;
            timer = windUpTime;
            DesiredVelocity = Vector2.zero;
            Tint(telegraphColor, windUpTime);
            AnimTrigger("Prep");
            Play(telegraphSounds);
        }
    }

    private void StartLunge()
    {
        Vector2 aim = PredictPlayer(0.15f) - Pos;
        if (aim.sqrMagnitude < 0.01f) aim = Facing;
        lungeDir = aim.normalized;
        lungeLeft = Mathf.Min(lungeDistance, aim.magnitude + 1f);
        hitThisLunge = false;
        state = State.Lunge;
        AnimTrigger("Attack");
        Face(lungeDir);
    }

    private void StartRetreat()
    {
        state = State.Retreat;
        timer = retreatTime;
    }

    private void ApplyBleed()
    {
        if (playerStatus == null) return;
        playerStatus.ApplyBleed(Scaled(bleedTickDamage), bleedTickInterval, bleedDuration);
    }

    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();
        Gizmos.color = new Color(0.6f, 0.8f, 1f);
        Gizmos.DrawWireSphere(transform.position, circleDistance);
    }
}
