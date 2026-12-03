using TMPro;
using UnityEngine;

// LICZNIK OKRUCHOW ESENCJI na ekranie (tryb Wyniszczenie).
// Ustawienie: obiekt z TextMeshProUGUI na Canvasie w Bootstrap (np. pod paskami zycia)
// + ten skrypt. W trybie fabularnym sam sie chowa.
[RequireComponent(typeof(TextMeshProUGUI))]
public class EssenceCounterUI : MonoBehaviour
{
    [Tooltip("{okruchy} = np. '12 okruchow esencji', {liczba} = sama liczba.")]
    public string format = "Okruchy esencji: {liczba}";
    [Tooltip("Pokazuj tylko w scenie obozu (puste = zawsze w trybie Endless).")]
    public string onlyInScene = "";

    private TextMeshProUGUI label;
    private int shown = int.MinValue;

    void Awake()
    {
        label = GetComponent<TextMeshProUGUI>();
    }

    void Update()
    {
        bool visible = GameSession.IsEndless
                       && (string.IsNullOrEmpty(onlyInScene)
                           || (LocationManager.instance != null && LocationManager.instance.CurrentLocation == onlyInScene));

        if (label.enabled != visible) label.enabled = visible;
        if (!visible) return;

        int value = MetaProgress.PermanentCurrency;
        if (value == shown) return;
        shown = value;

        label.text = format
            .Replace("{okruchy}", MetaProgress.EssenceText(value))
            .Replace("{liczba}", value.ToString());
    }
}
