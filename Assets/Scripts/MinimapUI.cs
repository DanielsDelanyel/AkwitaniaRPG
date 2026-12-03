using UnityEngine;
using UnityEngine.UI;

// Okragla minimapa w prawym gornym rogu ekranu.
// Osobna kamera leci nad graczem i rysuje okolice do tekstury, ktora jest
// wyswietlana w okraglej masce. Na wierzch mozna dac wlasna ramke (np. kompas).
//
// Ustawienie: pusty obiekt w scenie Bootstrap (najlepiej pod Canvas) + ten skrypt.
// Interfejs buduje sie sam przy starcie.
public class MinimapUI : MonoBehaviour
{
    public static MinimapUI instance;

    [Header("Rozmiar i polozenie")]
    [Tooltip("Srednica minimapy w pikselach (przy Canvas 1920x1080).")]
    public float diameter = 220f;
    [Tooltip("Odstep od prawego gornego rogu ekranu.")]
    public Vector2 cornerOffset = new Vector2(24f, 24f);

    [Header("Widok")]
    [Tooltip("Ile jednostek swiata widac od srodka do krawedzi minimapy. Mniej = wieksze przyblizenie.")]
    public float viewRadius = 12f;
    [Tooltip("Rozdzielczosc tekstury minimapy (bok w pikselach).")]
    public int textureSize = 256;
    [Tooltip("Co ma byc widac na minimapie. Domyslnie bez UI i gracza (gracz to ikona w srodku).")]
    public LayerMask mapLayers = ~0;
    public Color backgroundColor = new Color(0.08f, 0.1f, 0.09f);

    [Header("Ikona gracza (srodek minimapy)")]
    public Sprite playerIcon;
    public Color playerIconColor = new Color(0.9f, 0.2f, 0.2f);
    public float playerIconSize = 16f;

    [Header("Ramka (np. kompas)")]
    [Tooltip("Obrazek ramki rysowany NA minimapie. Pusta = cienki okrag.")]
    public Sprite frameSprite;
    public Color frameColor = Color.white;
    [Tooltip("Ramka wzgledem srednicy mapy. 1.2 = ramka o 20% wieksza od mapy, np. zeby kompas mial miejsce na litery N/E/S/W.")]
    public float frameScale = 1.2f;

    [Header("Zachowanie")]
    [Tooltip("Chowa minimape, gdy otwarta jest duza mapa (M).")]
    public bool hideWhenMapOpen = true;

    private Canvas canvas;
    private GameObject root;
    private Image frameImage;
    private Camera miniCamera;
    private RenderTexture renderTexture;

    void Reset()
    {
        mapLayers = ~LayerMask.GetMask("UI", "Player", "PlayerGora");
    }

    void Awake()
    {
        instance = this;
        canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindOwnCanvas();

        BuildCamera();
        BuildUI();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (renderTexture != null)
        {
            if (miniCamera != null) miniCamera.targetTexture = null;
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }

    void LateUpdate()
    {
        bool visible = PlayerStats.instance != null
                       && !(hideWhenMapOpen && MapUI.instance != null && MapUI.instance.IsOpen);

        if (root == null) return;   // Canvas zniknal razem ze scena - nic nie rysujemy
        if (root.activeSelf != visible) root.SetActive(visible);
        miniCamera.enabled = visible;
        if (!visible) return;

        Vector3 p = PlayerStats.instance.transform.position;
        miniCamera.transform.position = new Vector3(p.x, p.y, -50f);
        miniCamera.orthographicSize = viewRadius;
        miniCamera.cullingMask = mapLayers;
    }

    // Podmiana ramki w trakcie gry (np. inny kompas w innej lokacji)
    public void SetFrame(Sprite sprite)
    {
        frameSprite = sprite;
        ApplyFrame();
    }

    // ===============================================================
    // BUDOWA
    // ===============================================================
    private void BuildCamera()
    {
        renderTexture = new RenderTexture(textureSize, textureSize, 16) { filterMode = FilterMode.Point, name = "Minimapa" };

        GameObject camGo = new GameObject("KameraMinimapy");
        camGo.transform.SetParent(transform, false);
        miniCamera = camGo.AddComponent<Camera>();
        miniCamera.orthographic = true;
        miniCamera.orthographicSize = viewRadius;
        miniCamera.aspect = 1f;
        miniCamera.clearFlags = CameraClearFlags.SolidColor;
        miniCamera.backgroundColor = backgroundColor;
        miniCamera.nearClipPlane = 0.01f;
        miniCamera.farClipPlane = 200f;
        miniCamera.cullingMask = mapLayers;
        miniCamera.targetTexture = renderTexture;
    }

    private void BuildUI()
    {
        Sprite circle = CreateCircleSprite(128);

        // Korzen w prawym gornym rogu
        root = new GameObject("Minimapa", typeof(RectTransform));
        root.transform.SetParent(canvas.transform, false);
        RectTransform rootRt = (RectTransform)root.transform;
        rootRt.anchorMin = rootRt.anchorMax = new Vector2(1f, 1f);
        rootRt.pivot = new Vector2(1f, 1f);
        float outer = diameter * Mathf.Max(1f, frameScale);
        rootRt.sizeDelta = new Vector2(outer, outer);
        rootRt.anchoredPosition = new Vector2(-cornerOffset.x, -cornerOffset.y);

        // Okragla maska
        GameObject maskGo = new GameObject("Maska", typeof(RectTransform), typeof(Image), typeof(Mask));
        maskGo.transform.SetParent(root.transform, false);
        RectTransform maskRt = (RectTransform)maskGo.transform;
        maskRt.sizeDelta = new Vector2(diameter, diameter);
        Image maskImg = maskGo.GetComponent<Image>();
        maskImg.sprite = circle;
        maskImg.raycastTarget = false;
        maskGo.GetComponent<Mask>().showMaskGraphic = false;

        // Obraz z kamery
        GameObject mapGo = new GameObject("Obraz", typeof(RectTransform), typeof(RawImage));
        mapGo.transform.SetParent(maskGo.transform, false);
        RectTransform mapRt = (RectTransform)mapGo.transform;
        mapRt.anchorMin = Vector2.zero;
        mapRt.anchorMax = Vector2.one;
        mapRt.offsetMin = mapRt.offsetMax = Vector2.zero;
        RawImage raw = mapGo.GetComponent<RawImage>();
        raw.texture = renderTexture;
        raw.raycastTarget = false;

        // Ikona gracza w srodku
        GameObject iconGo = new GameObject("IkonaGracza", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(root.transform, false);
        ((RectTransform)iconGo.transform).sizeDelta = new Vector2(playerIconSize, playerIconSize);
        Image icon = iconGo.GetComponent<Image>();
        icon.sprite = playerIcon != null ? playerIcon : circle;
        icon.color = playerIconColor;
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        // Ramka na wierzchu
        GameObject frameGo = new GameObject("Ramka", typeof(RectTransform), typeof(Image));
        frameGo.transform.SetParent(root.transform, false);
        frameImage = frameGo.GetComponent<Image>();
        frameImage.raycastTarget = false;
        frameImage.preserveAspect = true;
        ApplyFrame();
    }

    private void ApplyFrame()
    {
        if (frameImage == null) return;
        RectTransform rt = frameImage.rectTransform;

        if (frameSprite != null)
        {
            frameImage.sprite = frameSprite;
            frameImage.color = frameColor;
            float size = diameter * frameScale;
            rt.sizeDelta = new Vector2(size, size);
        }
        else
        {
            // Bez wlasnej grafiki: cienki okrag dookola mapy
            frameImage.sprite = CreateRingSprite(128, 0.06f);
            frameImage.color = new Color(0.85f, 0.75f, 0.5f);
            rt.sizeDelta = new Vector2(diameter + 6f, diameter + 6f);
        }
    }

    // Kolo i okrag generowane w kodzie, zeby nie trzeba bylo dodawac zadnych plikow
    private static Sprite CreateCircleSprite(int size)
    {
        return CreateSprite(size, (d, r) => d <= r ? Mathf.Clamp01(r - d) : 0f);
    }

    private static Sprite CreateRingSprite(int size, float thickness)
    {
        return CreateSprite(size, (d, r) =>
        {
            float inner = r * (1f - thickness * 2f);
            if (d > r || d < inner) return 0f;
            return Mathf.Clamp01(Mathf.Min(r - d, d - inner));
        });
    }

    private static Sprite CreateSprite(int size, System.Func<float, float, float> alpha)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float r = size * 0.5f - 1f;
        Vector2 c = new Vector2(size * 0.5f - 0.5f, size * 0.5f - 0.5f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha(d, r)));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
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
