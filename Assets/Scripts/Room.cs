using System.Collections.Generic;
using UnityEngine;

// JEDNA KOMNATA trybu Wyniszczenie (prefab).
//
// Budowa prefabu (wszystko jako dzieci jednego obiektu z tym skryptem):
//   - Grid z Tilemapami komnaty (podloga, sciany z kolizja),
//   - EntryPoint       - pusty obiekt: tu staje gracz po wejsciu,
//   - SpawnPoints      - kilka pustych obiektow: tu pojawiaja sie wrogowie,
//   - RewardPoint      - tu pojawia sie nagroda po oczyszczeniu,
//   - CameraBounds     - PolygonCollider2D (Is Trigger) obejmujacy komnate: granice kamery,
//   - 1-3 wyjscia      - obiekty z RoomExit.
// Komnate projektuj wokol punktu (0, 0) - RunManager stawia ja zawsze w tym samym miejscu.
//
// Komnata bez fal (np. handlarz) jest od razu oczyszczona.
public class Room : MonoBehaviour
{
    [System.Serializable]
    public class SpawnEntry
    {
        public GameObject enemyPrefab;
        [Min(1)] public int count = 1;
    }

    [System.Serializable]
    public class Wave
    {
        public List<SpawnEntry> enemies = new List<SpawnEntry>();
        [Tooltip("Ile sekund po poprzedniej fali (gdy ta zostanie pokonana).")]
        public float delay = 0.8f;
    }

    [Header("Rodzaj")]
    public RoomType roomType = RoomType.Combat;

    [Header("Punkty")]
    public Transform entryPoint;
    public Transform rewardPoint;
    public Transform[] spawnPoints;

    [Header("Kamera")]
    [Tooltip("PolygonCollider2D (Is Trigger) na granicach komnaty. Kamera nie wyjedzie poza niego.")]
    public Collider2D cameraBounds;

    [Header("Wyjscia")]
    public RoomExit[] exits;

    [Header("Fale wrogow")]
    public List<Wave> waves = new List<Wave>();

    [Tooltip("Zasieg, z jakiego wrogowie w komnacie zauwazaja gracza (nadpisuje ustawienia AI).")]
    public float roomAggroRange = 25f;

    [Tooltip("Czarno-zielone czasteczki skazenia barona na kazdym wrogu komnaty (CorruptionAura).")]
    public bool addCorruption = true;

    public bool IsCleared { get; private set; }
    public System.Action<Room> onCleared;

    private readonly List<Creature> alive = new List<Creature>();
    private float difficulty = 1f;
    private bool started;

    void Reset()
    {
        exits = GetComponentsInChildren<RoomExit>(true);
    }

    // Wolane przez RunManager zaraz po postawieniu komnaty
    public void Begin(float difficultyMultiplier)
    {
        if (started) return;
        started = true;
        difficulty = Mathf.Max(0.1f, difficultyMultiplier);

        if (exits == null || exits.Length == 0) exits = GetComponentsInChildren<RoomExit>(true);
        foreach (RoomExit e in exits)
            if (e != null) e.SetState(RoomExit.ExitState.Closed);

        if (waves == null || waves.Count == 0) { Clear(); return; }

        StartCoroutine(RunWaves());
    }

    private System.Collections.IEnumerator RunWaves()
    {
        for (int w = 0; w < waves.Count; w++)
        {
            yield return new WaitForSeconds(waves[w].delay);
            SpawnWave(waves[w]);

            // Czekamy, az wszyscy z tej fali padna
            while (alive.Count > 0)
            {
                alive.RemoveAll(c => c == null || c.IsDead);
                yield return null;
            }
        }

        Clear();
    }

    private void SpawnWave(Wave wave)
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning($"Komnata '{name}' nie ma punktow spawnu - pomijam fale.");
            return;
        }

        int index = Random.Range(0, spawnPoints.Length);
        foreach (SpawnEntry entry in wave.enemies)
        {
            if (entry == null || entry.enemyPrefab == null) continue;

            for (int i = 0; i < entry.count; i++)
            {
                Transform point = spawnPoints[index % spawnPoints.Length];
                index++;

                Vector2 jitter = Random.insideUnitCircle * 0.4f;
                GameObject go = Instantiate(entry.enemyPrefab, point.position + (Vector3)jitter, Quaternion.identity, transform);
                PrepareEnemy(go);
            }
        }
    }

    // Wrog w komnacie: zawsze wrogi, widzi gracza z daleka, silniejszy z glebokoscia
    private void PrepareEnemy(GameObject go)
    {
        Creature c = go.GetComponent<Creature>();
        if (c == null) return;

        c.disposition = Disposition.Aggressive;
        c.rememberDeath = false;

        // Start stworzenia jeszcze sie nie wykonal, wiec ustawiamy wartosci bazowe
        int baseHp = c.maxHealth > 0 ? c.maxHealth : c.baseWIT * c.healthPerVitality;
        c.maxHealth = Mathf.Max(1, Mathf.RoundToInt(baseHp * difficulty));
        c.baseDmg = Mathf.Max(1, Mathf.RoundToInt(c.baseDmg * difficulty));

        CreatureAI boar = go.GetComponent<CreatureAI>();
        if (boar != null)
        {
            boar.aggroRange = Mathf.Max(boar.aggroRange, roomAggroRange);
            boar.deaggroRange = Mathf.Max(boar.deaggroRange, roomAggroRange * 2f);
        }

        BanditAI bandit = go.GetComponent<BanditAI>();
        if (bandit != null)
        {
            bandit.requireProvocation = false;
            bandit.aggroRange = Mathf.Max(bandit.aggroRange, roomAggroRange);
            bandit.deaggroRange = Mathf.Max(bandit.deaggroRange, roomAggroRange * 2f);
        }

        ArcherAI archer = go.GetComponent<ArcherAI>();
        if (archer != null)
        {
            archer.aggroRange = Mathf.Max(archer.aggroRange, roomAggroRange);
            archer.deaggroRange = Mathf.Max(archer.deaggroRange, roomAggroRange * 2f);
        }

        BossController boss = go.GetComponent<BossController>();
        if (boss != null)
        {
            boss.aggroRange = Mathf.Max(boss.aggroRange, roomAggroRange);
            boss.deaggroRange = Mathf.Max(boss.deaggroRange, roomAggroRange * 2f);
        }

        // Nowe AI (wilk, leprekaun, osy, drzewiec...) - wspolny interfejs
        foreach (IRoomEnemy e in go.GetComponents<IRoomEnemy>())
            e.EnterRoomMode(roomAggroRange);

        // Skazenie barona: odroznia wrogow Wyniszczenia od wersji fabularnych
        if (addCorruption && go.GetComponent<CorruptionAura>() == null) go.AddComponent<CorruptionAura>();

        // Licznik zabitych do podsumowania biegu
        c.onDeath += OnEnemyDied;

        alive.Add(c);
    }

    private void OnEnemyDied(Creature c)
    {
        if (RunTracker.instance != null) RunTracker.instance.RegisterKill(c);
    }

    private void Clear()
    {
        if (IsCleared) return;
        IsCleared = true;
        if (onCleared != null) onCleared.Invoke(this);
    }

    [ContextMenu("Test: oczysc komnate")]
    private void DebugClear()
    {
        foreach (Creature c in alive) if (c != null) Destroy(c.gameObject);
        alive.Clear();
        StopAllCoroutines();
        Clear();
    }

    void OnDrawGizmos()
    {
        if (entryPoint != null) { Gizmos.color = Color.green; Gizmos.DrawWireSphere(entryPoint.position, 0.4f); }
        if (rewardPoint != null) { Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(rewardPoint.position, 0.35f); }
        if (spawnPoints != null)
        {
            Gizmos.color = Color.red;
            foreach (Transform t in spawnPoints) if (t != null) Gizmos.DrawWireSphere(t.position, 0.3f);
        }
    }
}
