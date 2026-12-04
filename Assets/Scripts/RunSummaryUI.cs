using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// PODSUMOWANIE BIEGU (tryb Wyniszczenie) - pokazuje sie po smierci zamiast starego panelu.
// Komnaty, zabici, poziom i klasa, okruchy esencji, czas, rekord, kto zabil.
// Przycisk "Wroc do ogniska" (albo E / Enter) = powrot do obozu z czysta postacia.
//
// Ustawienie: NIC. DeathScreenUI sam dobudowuje ten panel na swoim Canvasie.
// Opcjonalnie mozesz dodac ten skrypt recznie na Canvas w Bootstrap, zeby podpiac
// wlasna czcionke albo grafiki ramki/przycisku (9-slice).
public class RunSummaryUI : MonoBehaviour
{
    public static RunSummaryUI instance;

    [Header("Wyglad (opcjonalnie)")]
    [Tooltip("Czcionka (pusta = wezmie czcionke z innego napisu w UI).")]
    public TMP_FontAsset font;
    [Tooltip("Grafika ramki panelu (najlepiej 9-slice). Pusta = ciemny prostokat.")]
    public Sprite panelSprite;
    [Tooltip("Grafika przyciskow (najlepiej 9-slice). Pusta = prostokat.")]
    public Sprite buttonSprite;
    public Vector2 panelSize = new Vector2(760f, 740f);
    public Color panelColor = new Color(0.09f, 0.07f, 0.06f, 0.96f);
    public Color accentColor = new Color(0.93f, 0.78f, 0.45f, 1f);
    public Color textColor = new Color(0.92f, 0.89f, 0.82f, 1f);
    public Color dimTextColor = new Color(0.7f, 0.66f, 0.6f, 1f);

    [Header("Teksty")]
    public string title = "Lassi ci\u0119 odnalaz\u0142a";
    [TextArea] public string subtitle = "Las ci\u0119 pokona\u0142. Wszystko z tego biegu przepad\u0142o \u2013 poza okruchami esencji.";
    public string continueLabel = "Wr\u00f3\u0107 do ogniska  [E]";
    public string menuLabel = "Menu g\u0142\u00f3wne";
    [Tooltip("{zabojca} = nazwa przeciwnika.")]
    public string killerFormat = "Pokona\u0142 ci\u0119: {zabojca}";
    public string recordText = "Nowy rekord!";

    [Header("Zachowanie")]
    [Tooltip("Po ilu sekundach klawisz E / Enter zadziala (chroni przed przypadkowym kliknieciem).")]
    public float inputDelay = 0.8f;
    [Tooltip("Jak dlugo licza sie liczby przy pokazaniu.")]
    public float countUpTime = 0.9f;

    public bool IsShowing { get { return root != null && root.activeSelf; } }

    private GameObject root;
    private CanvasGroup group;
    private TextMeshProUGUI titleText, subtitleText, runText, recordLabel, killerLabel;
    private TextMeshProUGUI roomsValue, killsValue, levelValue, essenceValue, totalValue, timeValue;
    private System.Action onContinue, onMenu;
    private float shownAt;
    private bool chosen;

    // Wolane przez DeathScreenUI: znajdz panel albo dobuduj go na Canvasie
    public static RunSummaryUI GetOrCreate(Transform canvas)
    {
        if (instance != null) return instance;
        RunSummaryUI found = canvas != null ? canvas.GetComponentInChildren<RunSummaryUI>(true) : null;
        if (found != null) return found;

        GameObject go = new GameObject("RunSummaryUI", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        Stretch(go.GetComponent<RectTransform>());
        return go.AddComponent<RunSummaryUI>();
    }

    void Awake()
    {
        instance = this;
        if (font == null)
        {
            TextMeshProUGUI any = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (any != null) font = any.font;
        }
        BuildUI();
        root.SetActive(false);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ===============================================================
    // POKAZ / SCHOWAJ
    // ===============================================================
    public void Show(RunSummaryData d, System.Action continueAction, System.Action menuAction)
    {
        if (d == null) d = new RunSummaryData();
        onContinue = continueAction;
        onMenu = menuAction;
        chosen = false;
        shownAt = Time.unscaledTime;

        root.SetActive(true);
        root.transform.SetAsLastSibling();

        titleText.text = title;
        subtitleText.text = subtitle;
        runText.text = d.runNumber > 0 ? $"Bieg #{d.runNumber}" : "";
        levelValue.text = $"{d.level} \u2013 {ClassName(d.profession)}";
        timeValue.text = FormatTime(d.seconds);

        recordLabel.gameObject.SetActive(d.newRecord);
        recordLabel.text = recordText;

        bool hasKiller = !string.IsNullOrEmpty(d.killer);
        killerLabel.gameObject.SetActive(hasKiller);
        if (hasKiller) killerLabel.text = killerFormat.Replace("{zabojca}", d.killer);

        StopAllCoroutines();
        StartCoroutine(Animate(d));
    }

    public void Hide()
    {
        StopAllCoroutines();
        if (root != null) root.SetActive(false);
    }

    void Update()
    {
        if (!IsShowing || chosen) return;
        if (Time.unscaledTime - shownAt < inputDelay) return;

        KeyCode interact = GameSettings.GetKey("Interact");
        if (Input.GetKeyDown(interact) || Input.GetKeyDown(KeyCode.E)
            || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            Choose(true);
    }

    private void Choose(bool continueRun)
    {
        if (chosen) return;
        if (Time.unscaledTime - shownAt < 0.25f) return;
        chosen = true;

        System.Action a = continueRun ? onContinue : onMenu;
        Hide();
        if (a != null) a.Invoke();
    }

    private IEnumerator Animate(RunSummaryData d)
    {
        group.alpha = 0f;
        roomsValue.text = killsValue.text = essenceValue.text = "0";
        totalValue.text = MetaProgress.EssenceText(d.essenceTotal);

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.35f;
            group.alpha = Mathf.Clamp01(t);
            yield return null;
        }

        t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, countUpTime);
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);   // ease-out
            roomsValue.text = Mathf.RoundToInt(d.rooms * k).ToString();
            killsValue.text = Mathf.RoundToInt(d.kills * k).ToString();
            essenceValue.text = "+" + Mathf.RoundToInt(d.essenceEarned * k);
            yield return null;
        }

        roomsValue.text = d.rooms + (d.bestRooms > 0 ? $"   <size=70%><color=#{ColorUtility.ToHtmlStringRGB(dimTextColor)}>(rekord {d.bestRooms})</color></size>" : "");
        killsValue.text = d.kills.ToString();
        essenceValue.text = "+" + MetaProgress.EssenceText(d.essenceEarned);
    }

    // ===============================================================
    // BUDOWA UI
    // ===============================================================
    private void BuildUI()
    {
        root = new GameObject("Summary", typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(transform, false);
        Stretch(root.GetComponent<RectTransform>());
        group = root.GetComponent<CanvasGroup>();

        // Lekkie przyciemnienie (czerwien z DeathScreenUI zostaje pod spodem)
        Image dim = NewImage(root.transform, "Dim", new Color(0f, 0f, 0f, 0.45f), null);
        Stretch(dim.rectTransform);

        Image panel = NewImage(root.transform, "Panel", panelColor, panelSprite);
        RectTransform pr = panel.rectTransform;
        pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
        pr.sizeDelta = panelSize;
        if (panelSprite == null) AddOutline(panel.gameObject, accentColor);

        float y = -40f;
        titleText = NewText(panel.transform, "Title", 46f, accentColor, TextAlignmentOptions.Center);
        Place(titleText.rectTransform, y, 60f); y -= 62f;

        subtitleText = NewText(panel.transform, "Subtitle", 22f, dimTextColor, TextAlignmentOptions.Center);
        Place(subtitleText.rectTransform, y, 60f, 60f); y -= 66f;

        runText = NewText(panel.transform, "RunNo", 20f, dimTextColor, TextAlignmentOptions.Center);
        Place(runText.rectTransform, y, 28f); y -= 44f;

        roomsValue = Row(panel.transform, "Komnaty", ref y);
        killsValue = Row(panel.transform, "Pokonani wrogowie", ref y);
        levelValue = Row(panel.transform, "Poziom i klasa", ref y);
        timeValue = Row(panel.transform, "Czas biegu", ref y);
        essenceValue = Row(panel.transform, "Zdobyte okruchy", ref y);
        totalValue = Row(panel.transform, "Okruchy przy ognisku", ref y);

        y -= 6f;
        recordLabel = NewText(panel.transform, "Record", 26f, accentColor, TextAlignmentOptions.Center);
        recordLabel.fontStyle = FontStyles.Bold;
        Place(recordLabel.rectTransform, y, 32f); y -= 34f;

        killerLabel = NewText(panel.transform, "Killer", 20f, dimTextColor, TextAlignmentOptions.Center);
        killerLabel.fontStyle = FontStyles.Italic;
        Place(killerLabel.rectTransform, y, 28f);

        // Przyciski na dole panelu
        Button cont = NewButton(panel.transform, "Continue", continueLabel, 26f, new Vector2(420f, 64f), new Vector2(0f, 104f));
        cont.onClick.AddListener(() => Choose(true));
        Button menu = NewButton(panel.transform, "Menu", menuLabel, 20f, new Vector2(260f, 44f), new Vector2(0f, 40f));
        menu.onClick.AddListener(() => Choose(false));
    }

    private TextMeshProUGUI Row(Transform parent, string label, ref float y)
    {
        TextMeshProUGUI l = NewText(parent, "L_" + label, 24f, dimTextColor, TextAlignmentOptions.Left);
        RectTransform lr = l.rectTransform;
        lr.anchorMin = new Vector2(0f, 1f); lr.anchorMax = new Vector2(0.5f, 1f);
        lr.pivot = new Vector2(0f, 1f);
        lr.offsetMin = new Vector2(80f, y - 36f); lr.offsetMax = new Vector2(0f, y);
        l.text = label;

        TextMeshProUGUI v = NewText(parent, "V_" + label, 26f, textColor, TextAlignmentOptions.Right);
        RectTransform vr = v.rectTransform;
        vr.anchorMin = new Vector2(0.4f, 1f); vr.anchorMax = new Vector2(1f, 1f);
        vr.pivot = new Vector2(1f, 1f);
        vr.offsetMin = new Vector2(0f, y - 36f); vr.offsetMax = new Vector2(-80f, y);
        v.richText = true;

        y -= 40f;
        return v;
    }

    private Button NewButton(Transform parent, string name, string label, float size, Vector2 sizeDelta, Vector2 bottomOffset)
    {
        Image img = NewImage(parent, name, buttonSprite != null ? Color.white : new Color(0.22f, 0.17f, 0.12f, 1f), buttonSprite);
        img.raycastTarget = true;
        RectTransform r = img.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
        r.pivot = new Vector2(0.5f, 0f);
        r.sizeDelta = sizeDelta;
        r.anchoredPosition = bottomOffset;
        if (buttonSprite == null) AddOutline(img.gameObject, accentColor * 0.8f);

        Button b = img.gameObject.AddComponent<Button>();
        ColorBlock cb = b.colors;
        cb.highlightedColor = new Color(1.25f, 1.2f, 1.1f, 1f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        b.colors = cb;

        TextMeshProUGUI t = NewText(img.transform, "Label", size, accentColor, TextAlignmentOptions.Center);
        Stretch(t.rectTransform);
        t.text = label;
        return b;
    }

    private TextMeshProUGUI NewText(Transform parent, string name, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    private static Image NewImage(Transform parent, string name, Color color, Sprite sprite)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
        return img;
    }

    private static void AddOutline(GameObject go, Color c)
    {
        Outline o = go.AddComponent<Outline>();
        o.effectColor = c;
        o.effectDistance = new Vector2(3f, -3f);
    }

    // Pasek tekstu na cala szerokosc panelu, y liczone od gory
    private static void Place(RectTransform r, float y, float height, float sidePadding = 40f)
    {
        r.anchorMin = new Vector2(0f, 1f); r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.offsetMin = new Vector2(sidePadding, y - height);
        r.offsetMax = new Vector2(-sidePadding, y);
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
    }

    private static string FormatTime(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return s >= 3600 ? $"{s / 3600}:{(s / 60) % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }

    public static string ClassName(CharacterClass c)
    {
        switch (c)
        {
            case CharacterClass.Hunter: return "\u0141owca";
            case CharacterClass.Mage: return "Mag";
            case CharacterClass.Barbarian: return "Barbarzy\u0144ca";
            case CharacterClass.Juggernaut: return "Obro\u0144ca";
            case CharacterClass.Bard: return "Bard";
            case CharacterClass.Assassin: return "Skrytob\u00f3jca";
            case CharacterClass.Paladin: return "Paladyn";
            case CharacterClass.Nekromancer: return "Nekromanta";
            case CharacterClass.Ilusionist: return "Iluzjonista";
            case CharacterClass.Monk: return "Mnich";
            default: return "W\u0142\u00f3cz\u0119ga";
        }
    }
}
