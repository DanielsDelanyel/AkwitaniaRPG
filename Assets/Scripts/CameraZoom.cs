using UnityEngine;
using Cinemachine;

// Przyblizanie i oddalanie kamery klawiszami (domyslnie "=" i "-", plus i minus na klawiaturze numerycznej).
// Powies to na obiekcie z CinemachineVirtualCamera w scenie Bootstrap.
// Kamera i tak sledzi gracza, wiec przyblizenie zawsze jest "na gracza".
//
// Rozmiar kamery (Orthographic Size) = polowa wysokosci widoku w jednostkach swiata.
// MNIEJSZY rozmiar = WIEKSZE przyblizenie.
public class CameraZoom : MonoBehaviour
{
    [Header("Zakres")]
    [Tooltip("Najmniejszy rozmiar kamery = najwieksze mozliwe przyblizenie.")]
    public float minSize = 2.5f;

    [Tooltip("Najwiekszy rozmiar kamery = najwieksze mozliwe oddalenie.")]
    public float maxSize = 7f;

    [Header("Sterowanie")]
    [Tooltip("O ile zmienia sie rozmiar przy jednym nacisnieciu.")]
    public float step = 0.5f;

    [Tooltip("Jak szybko kamera dojezdza do nowego przyblizenia (jednostki na sekunde).")]
    public float smoothSpeed = 8f;

    [Tooltip("Czy zapamietywac przyblizenie miedzy uruchomieniami gry.")]
    public bool rememberZoom = true;

    private const string PREF_KEY = "opt_cameraZoom";

    private CinemachineVirtualCamera vcam;
    private Camera cam;
    private float targetSize;
    private KeyCode zoomInKey;
    private KeyCode zoomOutKey;

    void Awake()
    {
        vcam = GetComponent<CinemachineVirtualCamera>();
        if (vcam == null) vcam = FindAnyObjectByType<CinemachineVirtualCamera>();
        cam = Camera.main;

        float start = CurrentSize();
        if (rememberZoom) start = PlayerPrefs.GetFloat(PREF_KEY, start);
        targetSize = Mathf.Clamp(start, minSize, maxSize);
        SetSize(targetSize);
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
        zoomInKey = GameSettings.GetKey("ZoomIn");
        zoomOutKey = GameSettings.GetKey("ZoomOut");
    }

    void Update()
    {
        if (CanZoom())
        {
            if (Input.GetKeyDown(zoomInKey) || Input.GetKeyDown(KeyCode.KeypadPlus)) ChangeTarget(-step);
            if (Input.GetKeyDown(zoomOutKey) || Input.GetKeyDown(KeyCode.KeypadMinus)) ChangeTarget(step);
        }

        // Plynny dojazd do docelowego przyblizenia (dziala tez przy pauzie)
        float current = CurrentSize();
        if (!Mathf.Approximately(current, targetSize))
            SetSize(Mathf.MoveTowards(current, targetSize, smoothSpeed * Time.unscaledDeltaTime));
    }

    private bool CanZoom()
    {
        if (MapUI.instance != null && MapUI.instance.IsOpen) return false;
        if (PauseMenuUI.instance != null && PauseMenuUI.instance.IsOpen) return false;
        return true;
    }

    private void ChangeTarget(float delta)
    {
        targetSize = Mathf.Clamp(targetSize + delta, minSize, maxSize);
        if (rememberZoom) PlayerPrefs.SetFloat(PREF_KEY, targetSize);
    }

    private float CurrentSize()
    {
        if (vcam != null) return vcam.m_Lens.OrthographicSize;
        if (cam != null) return cam.orthographicSize;
        return 4f;
    }

    private void SetSize(float size)
    {
        if (vcam != null) vcam.m_Lens.OrthographicSize = size;
        else if (cam != null) cam.orthographicSize = size;
    }
}
