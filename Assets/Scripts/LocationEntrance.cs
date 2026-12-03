using UnityEngine;
using UnityEngine.EventSystems;

// Powies to na domku, jaskini albo na drzwiach w srodku (jako wyjscie).
// Dziala tak samo jak Twoja skrzynia: podejdz -> podswietla sie -> kliknij.
public class LocationEntrance : MonoBehaviour
{
    [Header("Dokad prowadzi")]
    [Tooltip("Nazwa sceny docelowej - dokladnie jak w Build Settings.")]
    public string targetLocation = "House_Interior";

    [Tooltip("ID punktu odrodzenia W SCENIE DOCELOWEJ, np. 'FrontDoor'.")]
    public string targetSpawnId = "FrontDoor";

    [Header("Interakcja")]
    [Tooltip("Promien kola, z ktorego mozna wejsc (uzywany, gdy 'Use Box Area' jest wylaczone).")]
    public float interactionRange = 2f;

    [Tooltip("Zaznacz, zeby zamiast kola uzyc prostokata o wlasnej szerokosci (X) i wysokosci (Y). " +
             "Dzieki temu wejscie dziala tylko np. przed drzwiami, a nie z dachu ani zza domu.")]
    public bool useBoxArea = false;

    [Tooltip("Szerokosc (X) i wysokosc (Y) prostokata w jednostkach swiata.")]
    public Vector2 interactionSize = new Vector2(2f, 1.5f);

    [Tooltip("Przesuniecie srodka prostokata wzgledem obiektu. Np. Y = -2 przesuwa obszar " +
             "pod dom, przed drzwi.")]
    public Vector2 interactionOffset = new Vector2(0f, -1f);

    public bool allowKeyEnter = true;
    public KeyCode enterKey = KeyCode.E;

    [Header("Podswietlenie (opcjonalne)")]
    [Tooltip("Dziecko: kopia sprite'a lub ramka, rysowana pod obiektem.")]
    public SpriteRenderer highlightRenderer;
    public Color highlightColor = new Color(1f, 0.95f, 0.6f);
    public float highlightMinAlpha = 0.1f;
    public float highlightMaxAlpha = 0.45f;
    public float highlightPulseSpeed = 2.5f;

    [Header("Dymek / Napis (opcjonalne)")]
    [Tooltip("Np. mala ikonka klawisza E nad drzwiami.")]
    public GameObject prompt;

    [Header("Blokada (np. zamkniete drzwi)")]
    public bool isLocked = false;
    [Tooltip("Klucz w ekwipunku, ktory otwiera te drzwi. Zostaw puste = nie da sie otworzyc.")]
    public ItemData requiredKey;
    public bool consumeKey = false;
    public string lockedMessage = "Drzwi sa zamkniete.";

    // ===============================================================
    // NOWE: BLOKADA WEJSCIA PODCZAS AKTYWNEJ WALKI
    // Gracz nie moze uciec do budynku/innej lokacji, dopoki jakis przeciwnik
    // go aktywnie goni/atakuje (patrz CombatTracker.cs oraz BanditAI/ArcherAI,
    // ktore sie tam zglaszaja przy pogoni i wypisuja po utracie agra/smierci).
    // ===============================================================
    [Header("Blokada Walki")]
    [Tooltip("Jesli zaznaczone, wejscie jest niemozliwe, dopoki gracz jest goniony " +
             "(CombatTracker.IsPlayerInCombat). Odznacz dla wejsc, ktore maja byc " +
             "zawsze dostepne (np. bezpieczna kryjowka na questa).")]
    public bool blockDuringCombat = true;
    public string combatBlockedMessage = "Nie mozesz teraz tam wejsc - najpierw zgub albo pokonaj przeciwnika!";

    private Transform playerTransform;
    private bool isPlayerClose;

    void Start()
    {
        if (highlightRenderer != null) highlightRenderer.gameObject.SetActive(false);
        if (prompt != null) prompt.SetActive(false);
    }

    void Update()
    {
        if (playerTransform == null) FindPlayer();
        if (playerTransform == null) return;

        isPlayerClose = IsInRange(playerTransform.position);

        UpdateVisuals();

        if (allowKeyEnter && isPlayerClose && Input.GetKeyDown(enterKey)) TryEnter();
    }

    // Czy podany punkt (pozycja gracza) jest w obszarze wejscia?
    public bool IsInRange(Vector2 point)
    {
        if (useBoxArea)
        {
            Vector2 center = (Vector2)transform.position + interactionOffset;
            Vector2 half = interactionSize * 0.5f;
            return Mathf.Abs(point.x - center.x) <= half.x
                && Mathf.Abs(point.y - center.y) <= half.y;
        }

        return Vector2.Distance(transform.position, point) <= interactionRange;
    }

    private void FindPlayer()
    {
        if (PlayerStats.instance != null)
        {
            playerTransform = PlayerStats.instance.transform;
            return;
        }
        GameObject go = GameObject.FindGameObjectWithTag("Player");
        if (go != null) playerTransform = go.transform;
    }

    private void UpdateVisuals()
    {
        if (prompt != null && prompt.activeSelf != isPlayerClose) prompt.SetActive(isPlayerClose);

        if (highlightRenderer == null) return;

        if (!isPlayerClose)
        {
            if (highlightRenderer.gameObject.activeSelf) highlightRenderer.gameObject.SetActive(false);
            return;
        }

        if (!highlightRenderer.gameObject.activeSelf) highlightRenderer.gameObject.SetActive(true);

        float pulse = (Mathf.Sin(Time.time * highlightPulseSpeed) + 1f) * 0.5f;
        Color c = highlightColor;
        c.a = Mathf.Lerp(highlightMinAlpha, highlightMaxAlpha, pulse);
        highlightRenderer.color = c;
    }

    private void OnMouseDown()
    {
        // Nie reagujemy przez otwarty ekwipunek, sklep czy dialog
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        if (!isPlayerClose)
        {
            Debug.Log("Musisz podejsc blizej!");
            return;
        }

        TryEnter();
    }

    public void TryEnter()
    {
        if (LocationManager.instance == null)
        {
            Debug.LogError("Brak LocationManagera! Czy scena Bootstrap jest zaladowana?");
            return;
        }

        if (LocationManager.instance.IsTransitioning) return;

        // NOWE: gracz jest w trakcie aktywnej walki (jakis przeciwnik go goni/atakuje)
        // - nie pozwalamy mu uciec do srodka, dopoki nie pokona przeciwnika albo
        // nie ucieknie na tyle daleko, zeby ten dal sobie spokoj (deaggro).
        if (blockDuringCombat && CombatTracker.IsPlayerInCombat)
        {
            Debug.Log(combatBlockedMessage);
            PlayerNotice.Show(combatBlockedMessage);
            return;
        }

        // Blokada na klucz
        if (isLocked)
        {
            if (requiredKey == null || !PlayerHasKey())
            {
                Debug.Log(lockedMessage);
                return;
            }

            if (consumeKey && InventoryUI.instance != null)
                InventoryUI.instance.RemoveItem(requiredKey);

            isLocked = false;
        }

        LocationManager.instance.GoTo(targetLocation, targetSpawnId);
    }

    private bool PlayerHasKey()
    {
        if (InventoryUI.instance == null || requiredKey == null) return false;

        foreach (ItemData item in InventoryUI.instance.GetAllItems())
        {
            // IsSameKindAs zamiast '==' - klucz z wylosowanym bonusem
            // to inna instancja, ale wciaz TEN SAM klucz.
            if (item != null && item.IsSameKindAs(requiredKey)) return true;
        }
        return false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = isLocked ? new Color(1f, 0.4f, 0.3f) : new Color(0.4f, 0.8f, 1f);
        if (useBoxArea)
        {
            Vector3 center = transform.position + (Vector3)interactionOffset;
            Gizmos.DrawWireCube(center, new Vector3(interactionSize.x, interactionSize.y, 0f));
        }
        else
        {
            Gizmos.DrawWireSphere(transform.position, interactionRange);
        }
    }
}
