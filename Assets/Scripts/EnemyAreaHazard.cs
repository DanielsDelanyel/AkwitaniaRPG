using UnityEngine;

// OBSZAROWY ATAK PRZECIWNIKA Z ZAPOWIEDZIA NA ZIEMI.
// Najpierw rysuje kolo ostrzegawcze (gracz ma czas uciec), potem:
// - albo jednorazowy wybuch (korzenie drzewca, uderzenie o ziemie),
// - albo chmura, ktora wisi przez chwile i co tick truje (gaz leprekauna).
// Opcjonalnie "lot" pocisku po luku od rzucajacego do celu (leprekaun rzuca flaszka z gazem).
//
// Nie wymaga zadnego prefabu: bez grafiki sam rysuje kolka. Mozna podac prefab z wlasna
// grafika (Spawn z prefabem) - wtedy kolko-ostrzezenie i tak sie pojawia, a prefab
// wlacza sie w chwili wybuchu.
public class EnemyAreaHazard : MonoBehaviour
{
    [System.Serializable]
    public class Settings
    {
        [Tooltip("Promien obszaru w jednostkach swiata.")]
        public float radius = 1.3f;
        [Tooltip("Ile trwa zapowiedz (kolo ostrzegawcze) przed efektem.")]
        public float warnTime = 0.8f;
        [Tooltip("Czy pokazac lecacy pocisk od rzucajacego (luk).")]
        public bool lobProjectile = false;

        [Header("Wybuch (jednorazowo)")]
        public int burstDamage = 0;

        [Header("Chmura (0 = bez chmury)")]
        public float lingerTime = 0f;
        public float tickInterval = 0.5f;
        [Tooltip("Obrazenia bezposrednie co tick (zwykle 0 - truje status).")]
        public int tickDamage = 0;

        [Header("Status na graczu")]
        public StatusEffectType status = StatusEffectType.Poison;
        public bool applyStatus = false;
        public int statusTickDamage = 2;
        public float statusTickInterval = 0.5f;
        public float statusDuration = 3f;
        [Tooltip("Tylko dla Slow: mnoznik predkosci (0.5 = o polowe wolniej).")]
        public float slowMultiplier = 0.5f;

        [Header("Kolory (gdy brak wlasnej grafiki)")]
        public Color warnColor = new Color(1f, 0.25f, 0.2f, 0.35f);
        public Color effectColor = new Color(0.45f, 0.9f, 0.3f, 0.55f);

        public Settings Copy() { return (Settings)MemberwiseClone(); }
    }

    private Settings s;
    private Creature owner;
    private Vector2 from;
    private float age;
    private bool fired;
    private float tickTimer;
    private float lingerLeft;
    private SpriteRenderer warnFill, warnRing, effect, lob;
    private GameObject customVisual;
    private string sortingLayer;
    private int sortingOrder;

    private static Sprite discSprite, ringSprite;

    // ===============================================================
    // TWORZENIE
    // ===============================================================
    public static EnemyAreaHazard Spawn(Vector2 at, Settings settings, Creature owner, Vector2 from, GameObject visualPrefab = null)
    {
        GameObject go = new GameObject("EnemyHazard");
        go.transform.position = at;
        EnemyAreaHazard h = go.AddComponent<EnemyAreaHazard>();
        h.Init(settings.Copy(), owner, from, visualPrefab);
        return h;
    }

    private void Init(Settings settings, Creature who, Vector2 origin, GameObject visualPrefab)
    {
        s = settings;
        owner = who;
        from = origin;

        // Kolejnosc rysowania: tuz pod rzucajacym (zeby nie przykryc postaci)
        SpriteRenderer ownerSr = who != null ? who.GetComponentInChildren<SpriteRenderer>() : null;
        sortingLayer = ownerSr != null ? ownerSr.sortingLayerName : "Default";
        sortingOrder = ownerSr != null ? ownerSr.sortingOrder - 1 : 0;

        float d = s.radius * 2f;
        warnRing = MakeRenderer("Warn_Ring", RingSprite(), s.warnColor * new Color(1f, 1f, 1f, 2.2f), d, 0);
        warnFill = MakeRenderer("Warn_Fill", DiscSprite(), s.warnColor, 0.01f, 0);
        effect = MakeRenderer("Effect", DiscSprite(), s.effectColor, d, 1);
        effect.enabled = false;

        if (s.lobProjectile)
        {
            lob = MakeRenderer("Lob", DiscSprite(), new Color(s.effectColor.r, s.effectColor.g, s.effectColor.b, 1f), 0.35f, 3);
            lob.sortingOrder = sortingOrder + 5;
        }

        if (visualPrefab != null)
        {
            customVisual = Instantiate(visualPrefab, transform.position, Quaternion.identity, transform);
            customVisual.SetActive(false);
        }
    }

    private SpriteRenderer MakeRenderer(string n, Sprite sprite, Color c, float diameter, int orderOffset)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(transform, false);
        SpriteRenderer r = g.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.color = c;
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = sortingOrder + orderOffset;
        g.transform.localScale = Vector3.one * diameter;   // sprite ma 1 jednostke srednicy
        return r;
    }

    // ===============================================================
    // PRZEBIEG
    // ===============================================================
    void Update()
    {
        if (s == null) { Destroy(gameObject); return; }
        float dt = Time.deltaTime;
        age += dt;

        if (!fired)
        {
            float k = Mathf.Clamp01(age / Mathf.Max(0.01f, s.warnTime));
            warnFill.transform.localScale = Vector3.one * Mathf.Max(0.01f, s.radius * 2f * k);

            if (lob != null)
            {
                Vector2 p = Vector2.Lerp(from, transform.position, k);
                float h = Mathf.Sin(k * Mathf.PI) * Mathf.Min(2.5f, Vector2.Distance(from, transform.position) * 0.5f + 0.5f);
                lob.transform.position = new Vector3(p.x, p.y + h, 0f);
            }

            if (age >= s.warnTime) Fire();
            return;
        }

        // Chmura
        if (lingerLeft > 0f)
        {
            lingerLeft -= dt;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 6f);
            effect.transform.localScale = Vector3.one * s.radius * 2f * pulse;
            Color c = s.effectColor;
            c.a *= Mathf.Clamp01(lingerLeft / 0.5f);   // wygasa na koncu
            effect.color = c;

            tickTimer -= dt;
            if (tickTimer <= 0f)
            {
                tickTimer = s.tickInterval;
                if (PlayerInside()) HitPlayer(s.tickDamage, s.applyStatus);
            }

            if (lingerLeft <= 0f) Destroy(gameObject);
            return;
        }

        // Po wybuchu: krotki blysk i koniec
        Color e = effect.color;
        e.a -= dt * 2.5f;
        effect.color = e;
        if (e.a <= 0f) Destroy(gameObject);
    }

    private void Fire()
    {
        fired = true;
        warnFill.enabled = false;
        warnRing.enabled = false;
        if (lob != null) lob.enabled = false;
        if (customVisual != null) { customVisual.SetActive(true); effect.color = Color.clear; }
        else effect.enabled = true;

        if (PlayerInside())
        {
            bool statusNow = s.applyStatus && s.lingerTime <= 0f;
            HitPlayer(s.burstDamage, statusNow);
        }

        if (s.lingerTime > 0f)
        {
            lingerLeft = s.lingerTime;
            tickTimer = 0f;   // pierwszy tick od razu
        }
        else if (customVisual != null)
        {
            Destroy(gameObject, 1.5f);
        }
    }

    private bool PlayerInside()
    {
        if (PlayerStats.instance == null || PlayerStats.instance.IsDead) return false;
        return Vector2.Distance(PlayerStats.instance.transform.position, transform.position) <= s.radius;
    }

    private void HitPlayer(int damage, bool status)
    {
        PlayerStats ps = PlayerStats.instance;
        if (ps == null) return;

        if (damage > 0 && !ps.IsInvincible())
        {
            Vector2 dir = ((Vector2)ps.transform.position - (Vector2)transform.position).normalized;
            ps.TakeDamage(damage, false, dir);
            RunTracker.NoteAttacker(owner);
        }

        if (!status) return;
        StatusEffectController sec = ps.GetComponent<StatusEffectController>();
        if (sec == null) return;

        switch (s.status)
        {
            case StatusEffectType.Poison: sec.ApplyPoison(s.statusTickDamage, s.statusTickInterval, s.statusDuration); break;
            case StatusEffectType.Burn: sec.ApplyBurn(s.statusTickDamage, s.statusTickInterval, s.statusDuration); break;
            case StatusEffectType.Bleed: sec.ApplyBleed(s.statusTickDamage, s.statusTickInterval, s.statusDuration); break;
            case StatusEffectType.Slow: sec.ApplySlow(s.slowMultiplier, s.statusDuration); break;
            case StatusEffectType.Stun: sec.ApplyStun(s.statusDuration); break;
        }
        RunTracker.NoteAttacker(owner);
    }

    // ===============================================================
    // PROSTE GRAFIKI Z KODU (gdy grafik jeszcze nie narysowal)
    // ===============================================================
    private static Sprite DiscSprite()
    {
        if (discSprite == null) discSprite = MakeCircle(64, false);
        return discSprite;
    }

    private static Sprite RingSprite()
    {
        if (ringSprite == null) ringSprite = MakeCircle(64, true);
        return ringSprite;
    }

    private static Sprite MakeCircle(int size, bool ring)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a;
                if (ring) a = d <= 1f && d >= 0.86f ? 1f : 0f;
                else a = d <= 1f ? (d > 0.8f ? 1f : 0.75f) : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        // pixelsPerUnit = size -> sprite ma srednice 1 jednostki
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    void OnDrawGizmos()
    {
        if (s == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, s.radius);
    }
}
