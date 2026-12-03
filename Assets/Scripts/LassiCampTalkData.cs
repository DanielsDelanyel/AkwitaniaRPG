using System.Collections.Generic;
using UnityEngine;

// TEKSTY LASSI W OBOZIE (tryb Wyniszczenie).
// Osobny plik danych, zeby teksty dalo sie poprawiac w Inspektorze, bez ruszania kodu.
// Uzywa go CampLassiTalk (na postaci Lassi w scenie obozu).
//
// W tekstach komentarzy do smierci mozna wpisac:
//   {poziom}  - poziom bohatera w chwili smierci
//   {klasa}   - nazwa klasy (z listy przepisow ponizej, pole Display Name)
//   {komnaty} - ile komnat oczyscil (gdy bieg bedzie juz liczyl komnaty)
//   {zabojca} - kto go zabil (na razie puste - przyjdzie z zadaniem #63)
[CreateAssetMenu(fileName = "Lassi_Oboz", menuName = "System Dialogowy/Teksty Lassi w obozie")]
public class LassiCampTalkData : ScriptableObject
{
    [System.Serializable]
    public class Recipe
    {
        public CharacterClass profession;
        [Tooltip("Nazwa klasy po polsku, np. 'Lowca'. Uzywana tez w komentarzach do smierci ({klasa}).")]
        public string displayName;
        [TextArea(3, 8)] public string text;
    }

    [Header("Pierwsze spotkanie (tylko raz w calej grze)")]
    [TextArea(3, 8)] public string firstMeeting;
    public string firstMeetingReply = "Mi\u0142o ci\u0119 pozna\u0107, Lassi.";

    [Header("Przepisy na klasy (kazdy opowiada tylko raz w calej grze)")]
    public List<Recipe> recipes = new List<Recipe>();
    public string recipeReply = "Zapami\u0119tam.";

    [Header("Lore Akwitanii (losowo, nigdy dwa razy z rzedu ten sam)")]
    [TextArea(2, 6)] public List<string> loreLines = new List<string>();
    public string loreReply = "Ciekawe...";

    [Header("Komentarze do ostatniej smierci")]
    [TextArea(2, 6)] public List<string> deathComments = new List<string>();
    public string deathReply = "Nast\u0119pnym razem p\u00f3jdzie lepiej.";

    [Header("Ponowna rozmowa w tej samej wizycie")]
    [TextArea(2, 6)] public List<string> repeatLines = new List<string>();
    public string repeatReply = "Ruszam.";

    [Tooltip("Nazwa klasy Wloczega (nie ma przepisu, ale moze pojawic sie w komentarzu do smierci).")]
    public string travelerName = "W\u0142\u00f3cz\u0119ga";

    public string GetClassName(CharacterClass c)
    {
        foreach (Recipe r in recipes)
            if (r != null && r.profession == c && !string.IsNullOrEmpty(r.displayName)) return r.displayName;
        return c == CharacterClass.Traveler ? travelerName : c.ToString();
    }
}
