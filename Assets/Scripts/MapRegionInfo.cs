using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Opis lokacji dla mapy (klawisz M). Powies na dowolnym obiekcie w scenie regionu
// (np. na Grid). Nie jest obowiazkowy - bez niego mapa sama policzy obszar z Tilemap
// i uzyje nazwy sceny.
public class MapRegionInfo : MonoBehaviour
{
    [Tooltip("Nazwa lokacji wyswietlana nad mapa, np. 'Wies Podgaje'.")]
    public string displayName = "";

    [Header("Wlasna grafika (opcjonalnie)")]
    [Tooltip("Narysowana recznie mapa tej lokacji. Musi obejmowac DOKLADNIE ten sam obszar co " +
             "zolta ramka (Map Bounds). Najprosciej: zapisz automatyczna mape do PNG " +
             "(MapUI -> menu kontekstowe) i rysuj na niej.")]
    public Sprite customMap;

    [Header("Obszar mapy")]
    [Tooltip("Zostaw szerokosc 0, a obszar zostanie policzony sam z Tilemap tej sceny.")]
    public Rect manualBounds;

    [Tooltip("Zapas wokol automatycznie policzonego obszaru (jednostki swiata).")]
    public float padding = 2f;

    public string DisplayName
    {
        get { return string.IsNullOrEmpty(displayName) ? gameObject.scene.name : displayName; }
    }

    public Rect GetBounds()
    {
        if (manualBounds.width > 0f && manualBounds.height > 0f) return manualBounds;
        return ComputeSceneBounds(gameObject.scene, padding);
    }

    // Obszar wszystkich widocznych Tilemap w danej scenie (pomija niewidoczne tilemapy kolizji)
    public static Rect ComputeSceneBounds(Scene scene, float pad)
    {
        bool found = false;
        Bounds total = new Bounds();

        foreach (TilemapRenderer tr in FindObjectsByType<TilemapRenderer>(FindObjectsSortMode.None))
        {
            if (tr == null || !tr.enabled || tr.gameObject.scene != scene) continue;

            Tilemap tm = tr.GetComponent<Tilemap>();
            if (tm == null || tm.GetUsedTilesCount() == 0) continue;

            if (!found) { total = tr.bounds; found = true; }
            else total.Encapsulate(tr.bounds);
        }

        if (!found) return new Rect(-10f, -10f, 20f, 20f);

        return new Rect(total.min.x - pad, total.min.y - pad,
                        total.size.x + pad * 2f, total.size.y + pad * 2f);
    }

    // Znajdz opis lokacji dla podanej sceny (null, jesli scena go nie ma)
    public static MapRegionInfo FindForScene(string sceneName)
    {
        foreach (MapRegionInfo info in FindObjectsByType<MapRegionInfo>(FindObjectsSortMode.None))
            if (info.gameObject.scene.name == sceneName) return info;
        return null;
    }

    void OnDrawGizmosSelected()
    {
        Rect r = GetBounds();
        Gizmos.color = new Color(1f, 0.85f, 0.1f, 0.9f);
        Gizmos.DrawWireCube(r.center, new Vector3(r.width, r.height, 0f));
    }
}
