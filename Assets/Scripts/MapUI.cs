using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Mapa pod klawiszem M (zmiana w opcjach: akcja "ToggleMap").
// Dwa widoki, przelaczane klawiszem Tab (akcja "MapSwitchView"):
//  - LOKACJA: mapa aktualnej sceny z pozycja gracza. Domyslnie robiona automatycznie
//    (osobna kamera fotografuje Tilemapy), albo wlasna grafika z MapRegionInfo.customMap.
//  - SWIAT: Twoja grafika mapy swiata (World Map Sprite) z zaznaczonymi lokacjami
//    i ikona gracza w aktualnej lokacji.
//
// Ustawienie: pusty obiekt w scenie Bootstrap (najlepiej pod Canvas) + ten skrypt.
// Caly interfejs mapy buduje sie sam przy starcie - nic nie trzeba wyklikiwac.
public class MapUI : MonoBehaviour
{
    public static MapUI instance;

    [System.Serializable]
    public class WorldRegion
    {
        [Tooltip("Nazwa sceny dokladnie jak w Build Settings, np. 'Main_Village'.")]
        public string sceneName;
        [Tooltip("Napis na mapie swiata.")]
        public string displayName;
        [Tooltip("Polozenie na grafice mapy swiata: (0,0) lewy dolny rog, (1,1) prawy gorny.")]
        public Vector2 position01 = new Vector2(0.5f, 0.5f);
    }

    [Header("Ikona gracza")]
    public Sprite playerIcon;
    public Color playerIconColor = new Color(0.9f, 0.2f, 0.2f);
    public float playerIconSize = 28f;

    [Header("Mapa swiata")]
    [Tooltip("Twoja grafika mapy swiata (np. narysowana mapa Akwitanii).")]
    public Sprite worldMapSprite;
    public List<WorldRegion> worldRegions = new List<WorldRegion>();
    [Tooltip("Ikona lokacji na mapie swiata (pusta = maly kwadrat).")]
    public Sprite regionMarkerIcon;
    public Color regionMarkerColor = new Color(1f, 0.85f, 0.3f);

    [Header("Automatyczna mapa lokacji")]
    [Tooltip("Co ma byc widac na automatycznej mapie. Domyslnie bez gracza, NPC i przeciwnikow.")]
    public LayerMask mapLayers = ~0;
    [Tooltip("Najwiekszy bok tekstury mapy w pikselach.")]
    public int maxTextureSize = 2048;
    public Color backgroundColor = new Color(0.08f, 0.1f, 0.09f);
    [Tooltip("Zapas wokol lokacji, gdy scena nie ma MapRegionInfo.")]
    public float defaultPadding = 2f;

    [Header("Wyglad okna")]
    [Range(0.4f, 1f)] public float screenFraction = 0.85f;
    [Tooltip("Czcionka napisow (pusta = wezmie czcionke z innego napisu w UI).")]
    public TMP_FontAsset font;

    public bool IsOpen { get; private set; }
    public bool ShowingWorld { get; private set; }

    private Canvas canvas;
    private GameObject root;
    private RawImage mapImage;
    private AspectRatioFitter fitter;
    private RectTransform playerMarker;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI hintText;
    private TextMeshProUGUI emptyText;
    private readonly List<GameObject> worldLabels = new List<GameObject>();

    private Camera mapCamera;
    private RenderTexture renderTexture;
    private Rect localBounds;
    private bool localIsCustom;

    private KeyCode toggleKey;
    private KeyCode switchKey;

    void Reset()
    {
        // Domyslnie mapa nie pokazuje UI, gracza, NPC ani przeciwnikow
        mapLayers = ~LayerMask.GetMask("UI", "Player", "PlayerGora", "NPC", "Enemy");
    }

    void Awake()
    {
        instance = this;
        canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindOwnCanvas();

        if (font == null)
        {
            TextMeshProUGUI any = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (any != null) font = any.font;
        }

        BuildUI();
        BuildCamera();
        root.SetActive(false);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        ReleaseTexture();
    }

    void OnEnable()
    {
        RefreshKeyBindings();
        GameSettings.OnKeyBindingsChanged += RefreshKeyBindings;
    }

    void OnDisable()
    {
        GameSettings.OnKeyBindingsChanged -= RefreshKeyBindings;
    }

    private void RefreshKeyBindings()
    {
        toggleKey = GameSettings.GetKey("ToggleMap");
        switchKey = GameSettings.GetKey("MapSwitchView");
    }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            if (IsOpen) Close();
            else TryOpen();
        }

        if (!IsOpen) return;

        if (Input.GetKeyDown(switchKey)) ShowView(!ShowingWorld);

        UpdatePlayerMarker();
    }

    // ===============================================================
    // OTWIERANIE I ZAMYKANIE
    // ===============================================================
    public void TryOpen()
    {
        if (IsOpen) return;
        if (PauseMenuUI.instance != null && PauseMenuUI.instance.IsOpen) return;
        if (DeathScreenUI.instance != null && DeathScreenUI.instance.IsShowing) return;
        if (DialogueManager.instance != null && DialogueManager.instance.IsDialogueOpen) return;
        if (LocationManager.instance != null && LocationManager.instance.IsTransitioning) return;
        if (UILock.IsLocked) return; // otwarte inne okno (ekwipunek, statystyki...)

        IsOpen = true;
        root.SetActive(true);
        UILock.Set("Map", true);
        ShowView(false);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        root.SetActive(false);
        mapCamera.enabled = false;
        ReleaseTexture();
        UILock.Set("Map", false);
    }

    private void ShowView(bool world)
    {
        ShowingWorld = world;
        if (world) ShowWorld();
        else ShowLocal();
    }

    // ===============================================================
    // WIDOK LOKACJI
    // ===============================================================
    private void ShowLocal()
    {
        SetWorldLabelsActive(false);
        string sceneName = CurrentSceneName();
        MapRegionInfo info = MapRegionInfo.FindForScene(sceneName);

        titleText.text = info != null ? info.DisplayName : sceneName;
        hintText.text = "Tab - mapa swiata     M - zamknij";

        localBounds = info != null ? info.GetBounds()
                                   : MapRegionInfo.ComputeSceneBounds(SceneManager.GetSceneByName(sceneName), defaultPadding);

        localIsCustom = info != null && info.customMap != null;
        if (localIsCustom)
        {
            mapCamera.enabled = false;
            ShowSprite(info.customMap);
        }
        else
        {
            RenderLocalMap();
        }

        emptyText.gameObject.SetActive(false);
        playerMarker.gameObject.SetActive(true);
        UpdatePlayerMarker();
    }

    private void RenderLocalMap()
    {
        float aspect = localBounds.width / Mathf.Max(localBounds.height, 0.01f);
        int w = aspect >= 1f ? maxTextureSize : Mathf.Max(16, Mathf.RoundToInt(maxTextureSize * aspect));
        int h = aspect >= 1f ? Mathf.Max(16, Mathf.RoundToInt(maxTextureSize / aspect)) : maxTextureSize;

        ReleaseTexture();
        renderTexture = new RenderTexture(w, h, 16) { filterMode = FilterMode.Point, name = "MapaLokacji" };

        mapCamera.transform.position = new Vector3(localBounds.center.x, localBounds.center.y, -50f);
        mapCamera.orthographicSize = localBounds.height * 0.5f;
        mapCamera.aspect = aspect;
        mapCamera.cullingMask = mapLayers;
        mapCamera.targetTexture = renderTexture;
        mapCamera.enabled = true; // kamera mapy rysuje na zywo, dopoki mapa jest otwarta

        mapImage.texture = renderTexture;
        mapImage.uvRect = new Rect(0f, 0f, 1f, 1f);
        fitter.aspectRatio = aspect;
    }

    // ===============================================================
    // WIDOK SWIATA
    // ===============================================================
    private void ShowWorld()
    {
        mapCamera.enabled = false;
        titleText.text = "Mapa swiata";
        hintText.text = "Tab - mapa lokacji     M - zamknij";

        if (worldMapSprite == null)
        {
            mapImage.texture = null;
            emptyText.gameObject.SetActive(true);
            playerMarker.gameObject.SetActive(false);
            SetWorldLabelsActive(false);
            return;
        }

        emptyText.gameObject.SetActive(false);
        ShowSprite(worldMapSprite);
        BuildWorldLabels();
        SetWorldLabelsActive(true);

        WorldRegion current = FindWorldRegion(CurrentSceneName());
        playerMarker.gameObject.SetActive(current != null);
        if (current != null) PlaceMarker(playerMarker, current.position01);
    }

    private void BuildWorldLabels()
    {
        if (worldLabels.Count == worldRegions.Count) return;

        foreach (GameObject go in worldLabels) Destroy(go);
        worldLabels.Clear();

        foreach (WorldRegion region in worldRegions)
        {
            GameObject marker = new GameObject("Lokacja_" + region.sceneName, typeof(RectTransform), typeof(Image));
            marker.transform.SetParent(mapImage.transform, false);
            Image img = marker.GetComponent<Image>();
            img.sprite = regionMarkerIcon;
            img.color = regionMarkerColor;
            img.raycastTarget = false;
            RectTransform rt = (RectTransform)marker.transform;
            rt.sizeDelta = new Vector2(14f, 14f);
            PlaceMarker(rt, region.position01);

            TextMeshProUGUI label = CreateText(marker.transform, "Napis", 18, TextAlignmentOptions.Center);
            label.text = string.IsNullOrEmpty(region.displayName) ? region.sceneName : region.displayName;
            RectTransform lrt = label.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = new Vector2(0f, -4f);
            lrt.sizeDelta = new Vector2(220f, 28f);

            worldLabels.Add(marker);
        }

        playerMarker.SetAsLastSibling(); // gracz zawsze nad napisami
    }

    private void SetWorldLabelsActive(bool active)
    {
        foreach (GameObject go in worldLabels) if (go != null) go.SetActive(active);
    }

    private WorldRegion FindWorldRegion(string sceneName)
    {
        foreach (WorldRegion r in worldRegions) if (r.sceneName == sceneName) return r;
        return null;
    }

    // ===============================================================
    // POZYCJA GRACZA
    // ===============================================================
    private void UpdatePlayerMarker()
    {
        if (ShowingWorld || PlayerStats.instance == null) return;

        Vector2 p = PlayerStats.instance.transform.position;
        Vector2 n = new Vector2((p.x - localBounds.xMin) / localBounds.width,
                                (p.y - localBounds.yMin) / localBounds.height);
        PlaceMarker(playerMarker, n);
    }

    private static void PlaceMarker(RectTransform marker, Vector2 normalized)
    {
        normalized.x = Mathf.Clamp01(normalized.x);
        normalized.y = Mathf.Clamp01(normalized.y);
        marker.anchorMin = marker.anchorMax = normalized;
        marker.anchoredPosition = Vector2.zero;
    }

    // ===============================================================
    // ZAPIS DO PNG - podklad pod wlasna grafike mapy
    // ===============================================================
    [ContextMenu("Zapisz mape lokacji do PNG (Play Mode, otwarta mapa lokacji)")]
    public void SaveLocalMapToPng()
    {
        if (!IsOpen || ShowingWorld || localIsCustom || renderTexture == null)
        {
            Debug.LogWarning("Otworz w grze automatyczna mape lokacji (M), a potem uzyj tej opcji.");
            return;
        }

        mapCamera.Render();
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = renderTexture;
        Texture2D tex = new Texture2D(renderTexture.width, renderTexture.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, renderTexture.width, renderTexture.height), 0, 0);
        tex.Apply();
        RenderTexture.active = previous;

        string folder = Path.Combine(Application.dataPath, "Maps");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, CurrentSceneName() + "_mapa.png");
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Destroy(tex);

        Debug.Log($"Zapisano mape: {path}\nObszar w swiecie: {localBounds}. Wpisz go w MapRegionInfo -> Manual Bounds, " +
                  "jesli bedziesz zmieniac uklad sceny, zeby wlasna grafika dalej pasowala.");
#if UNITY_EDITOR
        UnityEditor.AssetDatabase.Refresh();
#endif
    }

    // ===============================================================
    // BUDOWA INTERFEJSU I KAMERY
    // ===============================================================
    private void BuildUI()
    {
        root = new GameObject("MapaOkno", typeof(RectTransform), typeof(Image));
        root.transform.SetParent(canvas.transform, false);
        RectTransform rootRt = (RectTransform)root.transform;
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);

        // Obszar na mape (srodek ekranu)
        GameObject area = new GameObject("ObszarMapy", typeof(RectTransform));
        area.transform.SetParent(root.transform, false);
        RectTransform areaRt = (RectTransform)area.transform;
        float margin = (1f - screenFraction) * 0.5f;
        areaRt.anchorMin = new Vector2(margin, margin);
        areaRt.anchorMax = new Vector2(1f - margin, 1f - margin);
        areaRt.offsetMin = new Vector2(0f, 0f);
        areaRt.offsetMax = new Vector2(0f, -60f); // miejsce na tytul

        GameObject mapGo = new GameObject("Mapa", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        mapGo.transform.SetParent(area.transform, false);
        mapImage = mapGo.GetComponent<RawImage>();
        mapImage.color = Color.white;
        mapImage.raycastTarget = false;
        fitter = mapGo.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 1f;

        // Ikona gracza
        GameObject markerGo = new GameObject("IkonaGracza", typeof(RectTransform), typeof(Image));
        markerGo.transform.SetParent(mapGo.transform, false);
        Image markerImg = markerGo.GetComponent<Image>();
        markerImg.sprite = playerIcon;
        markerImg.color = playerIconColor;
        markerImg.preserveAspect = true;
        markerImg.raycastTarget = false;
        playerMarker = (RectTransform)markerGo.transform;
        playerMarker.sizeDelta = new Vector2(playerIconSize, playerIconSize);

        // Napisy
        titleText = CreateText(root.transform, "Tytul", 36, TextAlignmentOptions.Center);
        RectTransform tRt = titleText.rectTransform;
        tRt.anchorMin = new Vector2(0f, 1f - margin);
        tRt.anchorMax = new Vector2(1f, 1f - margin);
        tRt.pivot = new Vector2(0.5f, 1f);
        tRt.anchoredPosition = Vector2.zero;
        tRt.sizeDelta = new Vector2(0f, 50f);

        hintText = CreateText(root.transform, "Podpowiedz", 20, TextAlignmentOptions.Center);
        RectTransform hRt = hintText.rectTransform;
        hRt.anchorMin = new Vector2(0f, margin);
        hRt.anchorMax = new Vector2(1f, margin);
        hRt.pivot = new Vector2(0.5f, 1f);
        hRt.anchoredPosition = new Vector2(0f, -8f);
        hRt.sizeDelta = new Vector2(0f, 30f);
        hintText.color = new Color(1f, 1f, 1f, 0.7f);

        emptyText = CreateText(area.transform, "BrakMapySwiata", 24, TextAlignmentOptions.Center);
        emptyText.text = "Brak grafiki mapy swiata.\nPrzypisz ja w MapUI -> World Map Sprite.";
        RectTransform eRt = emptyText.rectTransform;
        eRt.anchorMin = Vector2.zero;
        eRt.anchorMax = Vector2.one;
        eRt.offsetMin = eRt.offsetMax = Vector2.zero;
        emptyText.gameObject.SetActive(false);
    }

    private void BuildCamera()
    {
        GameObject camGo = new GameObject("KameraMapy");
        camGo.transform.SetParent(transform, false);
        mapCamera = camGo.AddComponent<Camera>();
        mapCamera.orthographic = true;
        mapCamera.clearFlags = CameraClearFlags.SolidColor;
        mapCamera.backgroundColor = backgroundColor;
        mapCamera.nearClipPlane = 0.01f;
        mapCamera.farClipPlane = 200f;
        mapCamera.enabled = false;
    }

    private TextMeshProUGUI CreateText(Transform parent, string name, float size, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    private void ShowSprite(Sprite sprite)
    {
        Texture tex = sprite.texture;
        Rect r = sprite.textureRect;
        mapImage.texture = tex;
        mapImage.uvRect = new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height);
        fitter.aspectRatio = r.width / Mathf.Max(r.height, 1f);
    }

    private void ReleaseTexture()
    {
        if (renderTexture == null) return;
        if (mapCamera != null) mapCamera.targetTexture = null;
        renderTexture.Release();
        Destroy(renderTexture);
        renderTexture = null;
    }

    private static string CurrentSceneName()
    {
        if (LocationManager.instance != null && !string.IsNullOrEmpty(LocationManager.instance.CurrentLocation))
            return LocationManager.instance.CurrentLocation;
        return SceneManager.GetActiveScene().name;
    }

    // Canvas z TEJ SAMEJ sceny (Bootstrap). FindAnyObjectByType potrafil zlapac
    // Canvas menu glownego, ktory znika po wejsciu do gry - razem z mapa.
    private Canvas FindOwnCanvas()
    {
        Canvas fallback = null;
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c == null || !c.isRootCanvas) continue;
            if (c.gameObject.scene == gameObject.scene || c.gameObject.scene.name == "DontDestroyOnLoad") return c;
            if (fallback == null) fallback = c;
        }
        return fallback;
    }
}
