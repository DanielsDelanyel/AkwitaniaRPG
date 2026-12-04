using TMPro;
using UnityEngine;

// INFORMACJE O BIEGU NA EKRANIE (tryb Wyniszczenie): poziom, EXP, komnata.
// Kazde pole jest opcjonalne - podepnij tylko te napisy, ktore chcesz pokazac.
//
// Ustawienie: na Canvasie w Bootstrap zrob napisy TextMeshPro (np. "PoziomText" na
// portrecie, "KomnataText" pod licznikiem okruchow), dodaj ten skrypt na dowolny
// obiekt UI i przeciagnij napisy w pola. W trybie fabularnym wszystko sie chowa
// (chyba ze odznaczysz Only In Endless przy poziomie).
//
// Znaczniki w formatach:
//   {poziom}  {exp}  {max}           - poziom i EXP gracza
//   {nr}  {z}  {okrazenie}  {typ}    - numer komnaty, dlugosc trasy, okrazenie, rodzaj komnaty
public class RunInfoUI : MonoBehaviour
{
    [Header("Poziom (np. plakietka na portrecie)")]
    public TextMeshProUGUI levelText;
    public string levelFormat = "{poziom}";
    public bool levelOnlyInEndless = true;

    [Header("EXP (opcjonalnie)")]
    public TextMeshProUGUI expText;
    public string expFormat = "EXP {exp}/{max}";

    [Header("Komnata")]
    public TextMeshProUGUI roomText;
    public string roomFormat = "Komnata {nr}/{z}{typ}";
    [Tooltip("Doklejane od 2. okrazenia lasu.")]
    public string loopSuffix = " \u00b7 okr\u0105\u017cenie {okrazenie}";
    [Tooltip("Napis w obozie (puste = schowaj).")]
    public string campText = "Ob\u00f3z";
    public string typeMiniBoss = " \u00b7 minibos";
    public string typeBoss = " \u00b7 boss";
    public string typeShop = " \u00b7 handlarz";

    private string lastLevel, lastExp, lastRoom;

    void Update()
    {
        bool endless = GameSession.IsEndless;
        PlayerStats p = PlayerStats.instance;

        // --- poziom ---
        if (levelText != null)
        {
            bool show = p != null && (endless || !levelOnlyInEndless);
            SetVisible(levelText, show);
            if (show) SetText(levelText, ref lastLevel, levelFormat.Replace("{poziom}", p.level.ToString()));
        }

        // --- EXP ---
        if (expText != null)
        {
            bool show = p != null && endless;
            SetVisible(expText, show);
            if (show) SetText(expText, ref lastExp, expFormat
                .Replace("{exp}", p.currentExp.ToString())
                .Replace("{max}", p.expToNextLevel.ToString())
                .Replace("{poziom}", p.level.ToString()));
        }

        // --- komnata ---
        if (roomText != null)
        {
            RunManager rm = RunManager.instance;
            string text = "";
            if (endless && rm != null)
            {
                string typ = rm.CurrentRoomType == RoomType.MiniBoss ? typeMiniBoss
                           : rm.CurrentRoomType == RoomType.Boss ? typeBoss
                           : rm.CurrentRoomType == RoomType.Shop ? typeShop : "";
                text = roomFormat
                    .Replace("{nr}", (rm.RouteIndex + 1).ToString())
                    .Replace("{z}", rm.RouteLength.ToString())
                    .Replace("{okrazenie}", (rm.Loop + 1).ToString())
                    .Replace("{typ}", typ);
                if (rm.Loop > 0) text += loopSuffix.Replace("{okrazenie}", (rm.Loop + 1).ToString());
            }
            else if (endless) text = campText;

            SetVisible(roomText, !string.IsNullOrEmpty(text));
            if (!string.IsNullOrEmpty(text)) SetText(roomText, ref lastRoom, text);
        }
    }

    private static void SetVisible(TextMeshProUGUI t, bool on)
    {
        if (t.enabled != on) t.enabled = on;
    }

    private static void SetText(TextMeshProUGUI t, ref string last, string value)
    {
        if (value == last) return;
        last = value;
        t.text = value;
    }
}
