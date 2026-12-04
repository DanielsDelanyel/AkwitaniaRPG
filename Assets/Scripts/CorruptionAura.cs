using System.Collections.Generic;
using UnityEngine;

// SKAZENIE BARONA - czarno-zielone czasteczki unoszace sie z wrogow Wyniszczenia.
// Fabularnie: baron wyssal esencje lasu i skazil jego stworzenia. Pokonany wrog zostaje
// oczyszczony: rozblysk + jasny okruch esencji, ktory leci do Wojciecha.
//
// Ustawienie: NIC. Room dokleja ten skrypt kazdemu wrogowi w komnacie.
// Chcesz inne ustawienia dla konkretnego wroga (np. wiecej czasteczek u bossa)?
// Dodaj skrypt recznie na prefab - Room go wtedy nie nadpisze.
// Grafika: pola Mote Frames / Shard Frames (klatki od grafika). Puste = kwadraciki z kodu.
// Czasteczki uzywaja tego samego materialu co sprite wroga, wiec swiatlo dziala tak samo.
[DisallowMultipleComponent]
public class CorruptionAura : MonoBehaviour
{
    [Header("Czasteczki skazenia")]
    [Tooltip("Ile czasteczek na sekunde.")]
    public float motesPerSecond = 7f;
    public Vector2 moteLifetime = new Vector2(0.9f, 1.6f);
    [Tooltip("Jak wysoko sie unosza (jednostki swiata).")]
    public Vector2 riseHeight = new Vector2(0.4f, 0.9f);
    [Tooltip("Rozmiar czasteczki w jednostkach (0.125 = 4 px przy 32 PPU).")]
    public Vector2 moteSize = new Vector2(0.09f, 0.16f);
    [Tooltip("Klatki animacji czasteczki od grafika (opcjonalnie).")]
    public Sprite[] moteFrames;
    public Color darkColor = new Color(0.05f, 0.07f, 0.05f, 0.9f);
    public Color greenColor = new Color(0.18f, 0.42f, 0.2f, 0.95f);
    [Range(0f, 1f)] public float greenShare = 0.55f;

    [Header("Oczyszczenie przy smierci")]
    public int burstCount = 14;
    public float burstSpeed = 2.2f;
    public Color purifyColor = new Color(0.75f, 1f, 0.8f, 1f);
    [Tooltip("Jasny okruch esencji, ktory leci do gracza (tylko ozdoba - okruchy liczy komnata).")]
    public bool showEssenceShard = true;
    public Sprite[] shardFrames;
    public Color shardColor = new Color(0.55f, 1f, 0.85f, 1f);

    private Creature creature;
    private SpriteRenderer source;
    private Transform holder;          // czasteczki nie sa dziecmi wroga - przezyja jego zniszczenie
    private List<Mote> motes;          // wspolna lista z MoteHolder
    private float spawnAcc;
    private Bounds localArea;

    private class Mote
    {
        public SpriteRenderer sr;
        public Vector2 start, velocity;
        public float age, life, rise, sway, phase;
        public Color color;
        public bool burst;
    }

    private static Sprite squareSprite;

    void Start()
    {
        creature = GetComponent<Creature>();
        source = GetComponentInChildren<SpriteRenderer>();
        if (creature != null) creature.onDeath += OnDeath;

        // Obszar wylotu: dolna polowa sprite'a (albo kolko wokol srodka, gdy brak sprite'a)
        if (source != null && source.sprite != null)
        {
            Bounds b = source.bounds;
            localArea = new Bounds(b.center - transform.position, new Vector3(b.size.x * 0.7f, b.size.y * 0.6f, 0f));
        }
        else localArea = new Bounds(Vector3.zero, new Vector3(0.6f, 0.6f, 0f));

        holder = new GameObject(name + "_Skazenie").transform;
        MoteHolder h = holder.gameObject.AddComponent<MoteHolder>();
        h.owner = this;
        h.frames = moteFrames;
        motes = h.motes;
    }

    void OnDestroy()
    {
        if (creature != null) creature.onDeath -= OnDeath;
    }

    void Update()
    {
        if (creature != null && creature.IsDead) return;
        if (source != null && !source.enabled) return;

        spawnAcc += motesPerSecond * Time.deltaTime;
        while (spawnAcc >= 1f)
        {
            spawnAcc -= 1f;
            Vector2 p = (Vector2)transform.position + (Vector2)localArea.center
                        + new Vector2(Random.Range(-localArea.extents.x, localArea.extents.x),
                                      Random.Range(-localArea.extents.y, localArea.extents.y * 0.3f));
            Color c = Random.value < greenShare ? greenColor : darkColor;
            AddMote(p, Vector2.zero, Random.Range(moteLifetime.x, moteLifetime.y), c,
                    Random.Range(riseHeight.x, riseHeight.y), false);
        }
    }

    // Wolane z MoteHolder - czasteczki zyja dalej, nawet gdy wrog juz zniknal
    private static void Tick(List<Mote> motes, Sprite[] moteFrames, float dt)
    {
        for (int i = motes.Count - 1; i >= 0; i--)
        {
            Mote m = motes[i];
            m.age += dt;
            float t = m.age / m.life;
            if (t >= 1f || m.sr == null)
            {
                if (m.sr != null) Object.Destroy(m.sr.gameObject);
                motes.RemoveAt(i);
                continue;
            }

            Vector2 pos;
            if (m.burst)
            {
                m.velocity *= 1f - 3f * dt;
                m.start += m.velocity * dt;
                pos = m.start;
            }
            else
            {
                float sway = Mathf.Sin((m.age + m.phase) * 5f) * m.sway;
                pos = m.start + new Vector2(sway, m.rise * t);
            }
            m.sr.transform.position = pos;

            Color c = m.color;
            c.a *= t < 0.15f ? t / 0.15f : 1f - Mathf.InverseLerp(0.6f, 1f, t);
            m.sr.color = c;

            if (moteFrames != null && moteFrames.Length > 1)
                m.sr.sprite = moteFrames[Mathf.Min(moteFrames.Length - 1, (int)(t * moteFrames.Length))];
        }
    }

    private void AddMote(Vector2 pos, Vector2 vel, float life, Color color, float rise, bool burst)
    {
        if (holder == null || motes == null) return;
        GameObject g = new GameObject("Mote");
        g.transform.SetParent(holder, false);
        g.transform.position = pos;
        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = moteFrames != null && moteFrames.Length > 0 ? moteFrames[0] : Square();
        if (source != null)
        {
            sr.sharedMaterial = source.sharedMaterial;
            sr.sortingLayerID = source.sortingLayerID;
            sr.sortingOrder = source.sortingOrder + 1;
        }
        float size = Random.Range(moteSize.x, moteSize.y);
        if (moteFrames == null || moteFrames.Length == 0) g.transform.localScale = Vector3.one * size / 0.125f;
        sr.color = new Color(color.r, color.g, color.b, 0f);

        motes.Add(new Mote
        {
            sr = sr, start = pos, velocity = vel, life = life, color = color,
            rise = rise, sway = Random.Range(0.03f, 0.08f), phase = Random.Range(0f, 6f), burst = burst
        });
    }

    // ===============================================================
    // OCZYSZCZENIE
    // ===============================================================
    private void OnDeath(Creature c)
    {
        Vector2 center = (Vector2)transform.position + (Vector2)localArea.center;

        for (int i = 0; i < burstCount; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            Color col = i % 3 == 0 ? greenColor : purifyColor;
            AddMote(center, dir * burstSpeed * Random.Range(0.5f, 1.2f), Random.Range(0.4f, 0.8f), col, 0f, true);
        }

        if (showEssenceShard && GameSession.IsEndless)
        {
            GameObject g = new GameObject("OkruchEsencji");
            g.transform.position = center;
            SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = shardFrames != null && shardFrames.Length > 0 ? shardFrames[0] : Square();
            if (source != null)
            {
                sr.sharedMaterial = source.sharedMaterial;
                sr.sortingLayerID = source.sortingLayerID;
                sr.sortingOrder = source.sortingOrder + 2;
            }
            if (shardFrames == null || shardFrames.Length == 0)
            {
                g.transform.localScale = Vector3.one * 1.4f;
                g.transform.rotation = Quaternion.Euler(0f, 0f, 45f);   // romb
            }
            sr.color = shardColor;
            EssenceShard shard = g.AddComponent<EssenceShard>();
            shard.frames = shardFrames;
        }
    }

    private static Sprite Square()
    {
        if (squareSprite != null) return squareSprite;
        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color[] px = new Color[16];
        for (int i = 0; i < 16; i++) px[i] = Color.white;
        tex.SetPixels(px);
        tex.Apply();
        squareSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 32f);   // 4 px = 0.125 jednostki
        return squareSprite;
    }

    // Trzyma czasteczki przy zyciu po smierci wroga i sam sie sprzata
    private class MoteHolder : MonoBehaviour
    {
        public CorruptionAura owner;
        public Sprite[] frames;
        public readonly List<Mote> motes = new List<Mote>();

        void Update()
        {
            Tick(motes, frames, Time.deltaTime);
            // Wrog zniknal i wszystkie czasteczki dogasly - sprzatamy
            if (owner == null && motes.Count == 0) Destroy(gameObject);
        }
    }

    // Okruch: podskakuje do gory, potem leci do gracza i znika
    private class EssenceShard : MonoBehaviour
    {
        public Sprite[] frames;
        private float age;
        private SpriteRenderer sr;
        private Vector3 start;

        void Start() { sr = GetComponent<SpriteRenderer>(); start = transform.position; }

        void Update()
        {
            age += Time.deltaTime;
            if (frames != null && frames.Length > 1)
                sr.sprite = frames[(int)(age * 10f) % frames.Length];

            if (age < 0.45f)
            {
                float k = age / 0.45f;
                transform.position = start + Vector3.up * Mathf.Sin(k * Mathf.PI * 0.5f) * 0.6f;
                return;
            }

            Transform p = PlayerStats.instance != null ? PlayerStats.instance.transform : null;
            if (p == null || age > 2.5f) { Destroy(gameObject); return; }

            Vector3 target = p.position + Vector3.up * 0.3f;
            float speed = Mathf.Lerp(3f, 14f, (age - 0.45f) / 0.8f);
            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
            if ((transform.position - target).sqrMagnitude < 0.04f) Destroy(gameObject);
        }
    }
}
