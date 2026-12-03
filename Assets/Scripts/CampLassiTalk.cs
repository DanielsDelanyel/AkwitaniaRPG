using System.Collections.Generic;
using UnityEngine;

// ROZMOWY Z LASSI W OBOZIE (tryb Wyniszczenie).
//
// Za kazdym razem, gdy gracz wraca do obozu, Lassi wybiera JEDEN temat:
//   1. pierwsze spotkanie (tylko raz w calej grze),
//   2. komentarz do ostatniej smierci (gdy jest co komentowac),
//   3. przepis na klase (kazdy tylko raz w calej grze; potem do notatnika bohatera),
//   4. ciekawostka o Akwitanii.
// Po tej rozmowie, w tej samej wizycie, mowi juz tylko krotkie "ruszaj w droge".
// Co uslyszal, zapisuje MetaProgress (meta.json), wiec przezywa smierc i wyjscie z gry.
//
// Ustawienie: dodaj na postac Lassi w scenie obozu (obok NPCInteraction i NPCStats),
// przypisz plik z tekstami (Lassi_Oboz). Pola "Starting Node" w NPCInteraction
// nie trzeba wypelniac - ten skrypt sam je podmienia.
[RequireComponent(typeof(NPCInteraction))]
public class CampLassiTalk : MonoBehaviour
{
    public LassiCampTalkData texts;

    [Header("Szanse (gdy nie ma pierwszego spotkania ani smierci do skomentowania)")]
    [Tooltip("Szansa (0-1), ze Lassi opowie przepis, o ile zostal jakis nieuslyszany.")]
    [Range(0f, 1f)] public float recipeChance = 0.4f;
    [Tooltip("Szansa (0-1), ze skomentuje ostatnia smierc, zamiast mowic o czyms innym.")]
    [Range(0f, 1f)] public float deathCommentChance = 0.8f;

    [Header("Znaczniki")]
    public string firstMeetingFlag = "Lassi_Oboz_poznana";

    private enum Topic { None, FirstMeeting, Death, Recipe, Lore }

    private NPCInteraction interaction;
    private NPCStats stats;
    private Topic topic;
    private CharacterClass recipeClass;
    private DialogueNode mainNode;
    private DialogueNode repeatNode;
    private bool talked;          // czy w tej wizycie juz rozmawiali
    private bool wasOpen;

    void Start()
    {
        interaction = GetComponent<NPCInteraction>();
        stats = GetComponent<NPCStats>();

        if (texts == null)
        {
            Debug.LogWarning("CampLassiTalk: brak pliku z tekstami (Lassi_Oboz).");
            return;
        }

        // Ten skrypt decyduje o rozmowie - wylaczamy przelaczanie po znaczniku
        interaction.startingNodeIfFlag = null;

        PickTopic();
        repeatNode = MakeNode(PickRandom(texts.repeatLines, "Las czeka, Wojciechu."), texts.repeatReply);
        interaction.startingNode = mainNode;
    }

    void OnDestroy()
    {
        if (mainNode != null) Destroy(mainNode);
        if (repeatNode != null) Destroy(repeatNode);
    }

    void Update()
    {
        if (DialogueManager.instance == null || talked) return;

        bool open = DialogueManager.instance.IsDialogueOpen
                    && stats != null && DialogueManager.instance.GetCurrentNPC() == stats;

        // Rozmowa sie zaczela - zapamietujemy, ze gracz to uslyszal
        if (open && !wasOpen) OnTalkStarted();

        // Rozmowa sie skonczyla - od teraz tylko krotkie pozegnanie
        if (!open && wasOpen)
        {
            talked = true;
            interaction.startingNode = repeatNode;
        }

        wasOpen = open;
    }

    // ===============================================================
    // WYBOR TEMATU
    // ===============================================================
    private void PickTopic()
    {
        topic = Topic.Lore;
        string text = null;

        MetaProgress.LastRunInfo last = MetaProgress.LastRun;
        List<LassiCampTalkData.Recipe> unheard = GetUnheardRecipes();

        if (!MetaProgress.HasFlag(firstMeetingFlag) && !string.IsNullOrEmpty(texts.firstMeeting))
        {
            topic = Topic.FirstMeeting;
            text = texts.firstMeeting;
        }
        else if (last.exists && last.died && !last.commentedByLassi
                 && texts.deathComments.Count > 0 && Random.value < deathCommentChance)
        {
            topic = Topic.Death;
            text = FillDeathTemplate(PickRandom(texts.deathComments, ""), last);
        }
        else if (unheard.Count > 0 && Random.value < recipeChance)
        {
            LassiCampTalkData.Recipe r = unheard[Random.Range(0, unheard.Count)];
            topic = Topic.Recipe;
            recipeClass = r.profession;
            text = r.text;
        }

        if (topic == Topic.Lore) text = PickLore();

        string reply = topic == Topic.FirstMeeting ? texts.firstMeetingReply
                     : topic == Topic.Death ? texts.deathReply
                     : topic == Topic.Recipe ? texts.recipeReply
                     : texts.loreReply;

        mainNode = MakeNode(text, reply);
    }

    private List<LassiCampTalkData.Recipe> GetUnheardRecipes()
    {
        List<LassiCampTalkData.Recipe> list = new List<LassiCampTalkData.Recipe>();
        foreach (LassiCampTalkData.Recipe r in texts.recipes)
            if (r != null && !string.IsNullOrEmpty(r.text) && !MetaProgress.HasHeardRecipe(r.profession))
                list.Add(r);
        return list;
    }

    private string PickLore()
    {
        int count = texts.loreLines.Count;
        if (count == 0) return "...";

        int index = Random.Range(0, count);
        if (count > 1 && index == MetaProgress.LastLoreIndex) index = (index + 1) % count;

        MetaProgress.LastLoreIndex = index;
        return texts.loreLines[index];
    }

    private string FillDeathTemplate(string template, MetaProgress.LastRunInfo last)
    {
        string killer = string.IsNullOrEmpty(last.killerName) ? "las" : last.killerName;
        return template
            .Replace("{poziom}", last.level.ToString())
            .Replace("{klasa}", texts.GetClassName((CharacterClass)last.professionIndex))
            .Replace("{komnaty}", last.roomsCleared.ToString())
            .Replace("{zabojca}", killer);
    }

    // ===============================================================
    // ZAPAMIETANIE
    // ===============================================================
    private void OnTalkStarted()
    {
        switch (topic)
        {
            case Topic.FirstMeeting: MetaProgress.SetFlag(firstMeetingFlag); break;
            case Topic.Death: MetaProgress.MarkLastRunCommented(); break;
            case Topic.Recipe: MetaProgress.MarkRecipeHeard(recipeClass); break;
        }
    }

    // ===============================================================
    // POMOCNICZE
    // ===============================================================
    // Wezel rozmowy tworzony w trakcie gry (nie jest zapisywany jako plik)
    private static DialogueNode MakeNode(string npcText, string reply)
    {
        DialogueNode node = ScriptableObject.CreateInstance<DialogueNode>();
        node.name = "Lassi_Oboz_runtime";
        node.npcText = npcText;
        node.options = new DialogueOption[]
        {
            new DialogueOption { text = string.IsNullOrEmpty(reply) ? "..." : reply, nextNode = null }
        };
        return node;
    }

    private static string PickRandom(List<string> list, string fallback)
    {
        if (list == null || list.Count == 0) return fallback;
        return list[Random.Range(0, list.Count)];
    }

    [ContextMenu("Test: wyczysc meta-postep (meta.json)")]
    private void ResetMetaForTests()
    {
        MetaProgress.ResetAll();
    }
}
