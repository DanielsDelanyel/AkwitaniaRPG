using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ROZMOWA PRZED WALKA Z BOSSEM (wymuszona).
// Boss stoi bez ruchu, dopoki gracz nie podejdzie na triggerRadius - wtedy sama otwiera sie
// rozmowa (zwykle okno dialogu). Po jej zamknieciu boss rusza do walki.
// Pierwszy raz (na cale zycie gry) leci pelna rozmowa, w kolejnych biegach krotka (repeatLines).
// Auto Walk (domyslnie wlaczone): zaraz po wejsciu do komnaty gra sama prowadzi Wojciecha
// do bossa (gracz nie ma sterowania) - jak krotka cutscenka - i wtedy startuje rozmowa.
//
// Ustawienie: dodaj na prefab bossa (drzewiec, Aztekowiec) obok jego AI. Wpisz imie,
// opcjonalnie portret i kwestie. Pole "Pause During Intro" mozesz zostawic puste -
// skrypt sam wylaczy AI (EnemyBrain, BossController, BanditAI, ArcherAI) na czas rozmowy.
public class BossIntro : MonoBehaviour
{
    [Header("Kto mowi")]
    public string speakerName = "Drzewiec";
    public Sprite portrait;

    [Header("Kwestie")]
    [Tooltip("Pierwsze spotkanie. Kazdy wpis to jedno okno rozmowy.")]
    [TextArea(2, 5)] public List<string> lines = new List<string>();
    [Tooltip("Kolejne biegi (puste = zawsze pelna rozmowa).")]
    [TextArea(2, 5)] public List<string> repeatLines = new List<string>();
    [Tooltip("Odpowiedz gracza miedzy kwestiami.")]
    public string continueText = "...";
    [Tooltip("Ostatnia odpowiedz gracza - zamyka rozmowe i zaczyna walke.")]
    public string fightText = "Do walki!";

    [Header("Uruchomienie")]
    [Tooltip("Z jakiej odleglosci od bossa startuje rozmowa.")]
    public float triggerRadius = 5f;
    [Tooltip("Znacznik w MetaProgress 'juz rozmawiali'. Puste = 'Intro_' + imie.")]
    public string seenFlag = "";
    [Header("Podejscie gracza (cutscenka)")]
    [Tooltip("Gra sama prowadzi gracza do bossa po wejsciu do komnaty. Gracz nie moze tego przerwac.")]
    public bool autoWalk = true;
    [Tooltip("Ile sekund po pojawieniu sie bossa rusza (czas na rozjasnienie ekranu).")]
    public float walkStartDelay = 0.8f;
    public float walkSpeed = 3f;
    [Tooltip("W jakiej odleglosci od bossa gracz sie zatrzymuje.")]
    public float walkStopDistance = 3f;
    [Tooltip("Zabezpieczenie: po tylu sekundach rozmowa startuje, nawet jesli gracz nie doszedl.")]
    public float walkTimeout = 6f;

    [Tooltip("AI wylaczone na czas rozmowy. Puste = znajdzie samo.")]
    public Behaviour[] pauseDuringIntro;

    public bool Finished { get; private set; }
    private bool started;
    private Rigidbody2D rb;
    private Creature creature;
    private bool walking;
    private const string LockReason = "BossIntro";
    private readonly List<DialogueNode> nodes = new List<DialogueNode>();

    private string Flag { get { return string.IsNullOrEmpty(seenFlag) ? "Intro_" + speakerName : seenFlag; } }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        if (pauseDuringIntro == null || pauseDuringIntro.Length == 0)
        {
            List<Behaviour> found = new List<Behaviour>();
            foreach (EnemyBrain b in GetComponents<EnemyBrain>()) found.Add(b);
            BossController boss = GetComponent<BossController>(); if (boss != null) found.Add(boss);
            BanditAI bandit = GetComponent<BanditAI>(); if (bandit != null) found.Add(bandit);
            ArcherAI archer = GetComponent<ArcherAI>(); if (archer != null) found.Add(archer);
            pauseDuringIntro = found.ToArray();
        }

        SetAI(false);

        // Gracz zaatakowal z daleka, zanim podszedl? Boss rusza od razu, bez gadania.
        creature = GetComponent<Creature>();
        if (creature != null) creature.onHealthChanged += OnHurtBeforeIntro;
    }

    private void OnHurtBeforeIntro(Creature c)
    {
        if (!started && !Finished) Finish();
    }

    void Start()
    {
        if (autoWalk) StartCoroutine(WalkPlayerToBoss());
    }

    // "Cutscenka": blokada sterowania, gracz idzie do bossa, potem rozmowa
    private IEnumerator WalkPlayerToBoss()
    {
        yield return new WaitForSeconds(walkStartDelay);

        PlayerStats ps = PlayerStats.instance;
        if (ps == null || ps.IsDead || Finished || started) yield break;

        Rigidbody2D prb = ps.GetComponent<Rigidbody2D>();
        Animator panim = ps.GetComponent<Animator>();
        walking = true;
        UILock.Set(LockReason, true);

        float time = 0f, stuck = 0f;
        Vector2 last = prb != null ? prb.position : (Vector2)ps.transform.position;

        while (!Finished && !started && !ps.IsDead)
        {
            Vector2 from = prb != null ? prb.position : (Vector2)ps.transform.position;
            Vector2 to = (Vector2)transform.position - from;
            if (to.magnitude <= walkStopDistance || time >= walkTimeout || stuck >= 0.5f) break;

            Vector2 dir = to.normalized;
            if (prb != null) prb.MovePosition(from + dir * walkSpeed * Time.fixedDeltaTime);
            else ps.transform.position = from + dir * walkSpeed * Time.fixedDeltaTime;

            if (panim != null)
            {
                panim.SetFloat("Horizontal", dir.x);
                panim.SetFloat("Vertical", dir.y);
                panim.SetFloat("Speed", 1f);
            }

            yield return new WaitForFixedUpdate();
            time += Time.fixedDeltaTime;

            // Utknal (np. na drzewie)? Po pol sekundy bez postepu po prostu zaczynamy rozmowe
            Vector2 now = prb != null ? prb.position : (Vector2)ps.transform.position;
            stuck = (now - last).magnitude < walkSpeed * Time.fixedDeltaTime * 0.2f ? stuck + Time.fixedDeltaTime : 0f;
            last = now;
        }

        if (panim != null) panim.SetFloat("Speed", 0f);
        if (!Finished && !started && !ps.IsDead) StartIntro();   // rozmowa ma swoja blokade
        ReleaseWalkLock();
    }

    private void ReleaseWalkLock()
    {
        if (!walking) return;
        walking = false;
        UILock.Set(LockReason, false);
    }

    void Update()
    {
        if (Finished) return;

        if (!started)
        {
            PlayerStats ps = PlayerStats.instance;
            if (ps == null || ps.IsDead) return;
            if (Vector2.Distance(ps.transform.position, transform.position) > triggerRadius) return;
            if (DialogueManager.instance == null) { Finish(); return; }
            if (DialogueManager.instance.IsDialogueOpen) return;   // inna rozmowa jeszcze trwa
            StartIntro();
            return;
        }

        // Rozmowa zamknieta (ostatnia opcja albo Escape) -> walka
        if (DialogueManager.instance == null || !DialogueManager.instance.IsDialogueOpen) Finish();
    }

    private void StartIntro()
    {
        List<string> text = (MetaProgress.HasFlag(Flag) && repeatLines.Count > 0) ? repeatLines : lines;
        if (text == null || text.Count == 0) { Finish(); return; }

        started = true;
        if (rb != null) rb.linearVelocity = Vector2.zero;

        // Lancuch wezlow: kwestia -> "..." -> kwestia -> ... -> "Do walki!"
        for (int i = 0; i < text.Count; i++)
        {
            DialogueNode n = ScriptableObject.CreateInstance<DialogueNode>();
            n.name = $"Intro_{speakerName}_{i}";
            n.npcText = text[i];
            nodes.Add(n);
        }
        for (int i = 0; i < nodes.Count; i++)
        {
            bool last = i == nodes.Count - 1;
            nodes[i].options = new DialogueOption[]
            {
                new DialogueOption { text = last ? fightText : continueText, nextNode = last ? null : nodes[i + 1] }
            };
        }

        DialogueManager dm = DialogueManager.instance;
        dm.StartDialogue(null, nodes[0], false);

        // Imie i portret bossa (StartDialogue bez NPCStats pokazuje "Nieznajomy")
        if (dm.nameText != null) dm.nameText.text = speakerName;
        if (dm.portraitImage != null)
        {
            dm.portraitImage.gameObject.SetActive(portrait != null);
            if (portrait != null) dm.portraitImage.sprite = portrait;
        }
        if (dm.giftButton != null) dm.giftButton.SetActive(false);
        if (dm.tradeButton != null) dm.tradeButton.SetActive(false);
    }

    private void Finish()
    {
        Finished = true;
        MetaProgress.SetFlag(Flag);
        SetAI(true);
    }

    private void SetAI(bool on)
    {
        if (pauseDuringIntro == null) return;
        foreach (Behaviour b in pauseDuringIntro) if (b != null) b.enabled = on;
    }

    void OnDisable()
    {
        ReleaseWalkLock();   // na wypadek zniszczenia komnaty w trakcie podejscia
    }

    void OnDestroy()
    {
        if (creature != null) creature.onHealthChanged -= OnHurtBeforeIntro;
        foreach (DialogueNode n in nodes) if (n != null) Destroy(n);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.6f, 0.4f, 1f);
        Gizmos.DrawWireSphere(transform.position, triggerRadius);
    }
}
