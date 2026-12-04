using UnityEngine;

// OSA (ROJ OS) - mob do wkurzania. Kazda osa to osobne, slabe i szybkie stworzenie;
// w komnacie wstaw je grupka (np. Count = 5 w jednej fali).
// - Lata chaotycznie wokol gracza (kazda na swojej orbicie, z drganiem),
// - co chwile ktoras robi szybki ZRYW i kluje (male obrazenia),
// - po ukluciu odlatuje na orbite.
// Trudno w nie trafic, ale padaja od jednego-dwoch ciosow.
//
// Ustawienie prefabu: Rigidbody2D (Gravity 0, Freeze Rotation Z), maly Collider2D,
// Creature (Aggressive, maxHealth np. 6, baseDmg 2), ten skrypt. Status: opcjonalnie
// Creature -> On Hit Status (np. 15% na Poison), wtedy uklucia czasem zatruwaja.
// Wskazowka: osy nie powinny sie blokowac nawzajem - daj im warstwe, ktora nie koliduje sama ze soba.
public class SwarmAI : EnemyBrain
{
    [Header("Lot")]
    public float flySpeed = 5.5f;
    [Tooltip("Promien orbity wokol gracza (min, max) - kazda osa losuje swoj.")]
    public Vector2 orbitRadius = new Vector2(1.6f, 2.8f);
    public float orbitDegreesPerSecond = 140f;
    [Tooltip("Sila chaotycznego drgania.")]
    public float jitter = 1.2f;

    [Header("Uklucie")]
    public Vector2 dartCooldown = new Vector2(1.2f, 2.6f);
    [Tooltip("Krotka zapowiedz zrywu.")]
    public float windUpTime = 0.18f;
    public float dartSpeed = 11f;
    public float dartTime = 0.35f;
    public float hitRadius = 0.45f;

    private enum State { Orbit, WindUp, Dart }
    private State state;
    private float timer, cooldown;
    private float angle, radius, noiseSeed;
    private int dir = 1;
    private Vector2 dartDir;
    private bool hit;

    protected override void OnInit()
    {
        state = State.Orbit;
        angle = Random.Range(0f, 360f);
        radius = Random.Range(orbitRadius.x, orbitRadius.y);
        noiseSeed = Random.Range(0f, 100f);
        dir = Random.value < 0.5f ? 1 : -1;
        cooldown = Random.Range(0.5f, dartCooldown.y);
        wanderSpeed = flySpeed * 0.4f;
    }

    protected override void Think(float dt)
    {
        timer -= dt;
        cooldown -= dt;

        switch (state)
        {
            case State.Orbit:
            {
                angle += dir * orbitDegreesPerSecond * dt;
                float a = angle * Mathf.Deg2Rad;
                float t = Time.time * 3f + noiseSeed;
                Vector2 noise = new Vector2(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * jitter;
                Vector2 target = PlayerPos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius + noise;

                Vector2 to = target - Pos;
                DesiredVelocity = Vector2.ClampMagnitude(to * 5f, flySpeed);
                AnimSpeedParam = 1f;
                Face(DesiredVelocity);

                if (Random.value < 0.2f * dt) dir = -dir;   // czasem zmienia kierunek

                if (cooldown <= 0f && DistToPlayer < orbitRadius.y + 1.5f)
                {
                    state = State.WindUp;
                    timer = windUpTime;
                    Tint(telegraphColor, windUpTime);
                }
                break;
            }

            case State.WindUp:
                DesiredVelocity *= 0.3f;   // zawisa na moment
                Face(ToPlayer);
                if (timer <= 0f)
                {
                    dartDir = ToPlayer.normalized;
                    state = State.Dart;
                    timer = dartTime;
                    hit = false;
                    AnimTrigger("Attack");
                }
                break;

            case State.Dart:
                DesiredVelocity = dartDir * dartSpeed;
                AnimSpeedParam = 2f;
                if (!hit && TryHitPlayer(Damage, hitRadius, Pos))
                {
                    hit = true;
                    Play(attackSounds);
                    timer = Mathf.Min(timer, 0.1f);   // po ukluciu od razu odlatuje
                }
                if (timer <= 0f || IsBlocked(dartDir, 0.15f))
                {
                    state = State.Orbit;
                    cooldown = Random.Range(dartCooldown.x, dartCooldown.y);
                    radius = Random.Range(orbitRadius.x, orbitRadius.y);
                }
                break;
        }
    }
}
