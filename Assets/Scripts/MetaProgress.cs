using System.Collections.Generic;
using System.IO;
using UnityEngine;

// TRWALY POSTEP TRYBU WYNISZCZENIE (meta-postep).
//
// Wszystko, co przetrwa smierc w biegu: uslyszane przepisy Lassi, znaczniki
// rozmow w obozie, waluta stala (pozniej), dane o ostatnim biegu.
// Osobny plik "meta.json" - NIE miesza sie z zapisem trybu fabularnego
// (save01.json) i nie znika przy "Nowej grze".
//
// Uzycie: MetaProgress.HasFlag("..."), MetaProgress.SetFlag("..."), MetaProgress.Save().
// Wczytuje sie samo przy pierwszym uzyciu.
public static class MetaProgress
{
    [System.Serializable]
    public class LastRunInfo
    {
        public bool exists;
        public bool died;
        public int level;
        public int professionIndex;     // CharacterClass jako liczba
        public int roomsCleared;
        public string killerName = "";
        public bool commentedByLassi;   // czy Lassi juz to skomentowala
    }

    [System.Serializable]
    private class UpgradeLevel
    {
        public string id;
        public int level;
    }

    [System.Serializable]
    private class MetaData
    {
        public int version = 1;
        public List<string> flags = new List<string>();
        public List<int> heardRecipes = new List<int>();   // CharacterClass jako liczby
        public int permanentCurrency;
        public int runsStarted;
        public int deaths;
        public int lastLoreIndex = -1;
        public LastRunInfo lastRun = new LastRunInfo();
        public List<UpgradeLevel> upgrades = new List<UpgradeLevel>();
        // Rekordy i liczniki (podsumowanie biegu, pozniej osiagniecia)
        public int bestRooms;
        public int bestLevel;
        public int totalKills;
        public int totalRoomsCleared;
        public int totalEssenceEarned;
        public int bossesKilled;
        public int miniBossesKilled;
    }

    private static MetaData data;

    private static string FilePath
    {
        get { return Path.Combine(Application.persistentDataPath, "meta.json"); }
    }

    private static MetaData Data
    {
        get
        {
            if (data == null) Load();
            return data;
        }
    }

    // ===============================================================
    // ODCZYT I ZAPIS
    // ===============================================================
    public static void Load()
    {
        data = null;
        try
        {
            if (File.Exists(FilePath))
                data = JsonUtility.FromJson<MetaData>(File.ReadAllText(FilePath));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("MetaProgress: nie udalo sie wczytac meta.json - zaczynam od zera. " + e.Message);
        }

        if (data == null) data = new MetaData();
        if (data.flags == null) data.flags = new List<string>();
        if (data.heardRecipes == null) data.heardRecipes = new List<int>();
        if (data.lastRun == null) data.lastRun = new LastRunInfo();
        if (data.upgrades == null) data.upgrades = new List<UpgradeLevel>();
    }

    public static void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true));
        }
        catch (System.Exception e)
        {
            Debug.LogError("MetaProgress: blad zapisu meta.json: " + e.Message);
        }
    }

    // Kasuje caly meta-postep (do testow)
    public static void ResetAll()
    {
        data = new MetaData();
        Save();
        Debug.Log("MetaProgress: meta-postep wyczyszczony.");
    }

    // ===============================================================
    // ZNACZNIKI (np. "Lassi_Oboz_poznana")
    // ===============================================================
    public static bool HasFlag(string id)
    {
        return !string.IsNullOrEmpty(id) && Data.flags.Contains(id);
    }

    public static void SetFlag(string id)
    {
        if (string.IsNullOrEmpty(id) || Data.flags.Contains(id)) return;
        Data.flags.Add(id);
        Save();
    }

    // ===============================================================
    // PRZEPISY NA KLASY (pozniej: notatnik bohatera)
    // ===============================================================
    public static bool HasHeardRecipe(CharacterClass c)
    {
        return Data.heardRecipes.Contains((int)c);
    }

    public static void MarkRecipeHeard(CharacterClass c)
    {
        if (Data.heardRecipes.Contains((int)c)) return;
        Data.heardRecipes.Add((int)c);
        Save();
    }

    public static List<CharacterClass> GetHeardRecipes()
    {
        List<CharacterClass> list = new List<CharacterClass>();
        foreach (int i in Data.heardRecipes) list.Add((CharacterClass)i);
        return list;
    }

    // ===============================================================
    // WALUTA STALA: OKRUCHY ESENCJI
    // ===============================================================
    public static int PermanentCurrency { get { return Data.permanentCurrency; } }

    public static void AddPermanentCurrency(int amount)
    {
        Data.permanentCurrency = Mathf.Max(0, Data.permanentCurrency + amount);
        Save();
    }

    // Zaplac okruchami. Zwraca false (i nic nie zabiera), gdy jest ich za malo.
    public static bool TrySpendCurrency(int amount)
    {
        if (amount < 0 || Data.permanentCurrency < amount) return false;
        Data.permanentCurrency -= amount;
        Save();
        return true;
    }

    // "1 okruch", "3 okruchy", "5 okruchow" - z poprawna polska koncowka
    public static string EssenceText(int n)
    {
        int last = Mathf.Abs(n) % 10;
        int lastTwo = Mathf.Abs(n) % 100;
        string word;
        if (n == 1) word = "okruch";
        else if (last >= 2 && last <= 4 && (lastTwo < 12 || lastTwo > 14)) word = "okruchy";
        else word = "okruch\u00f3w";
        return n + " " + word + " esencji";
    }

    // ===============================================================
    // STALE ULEPSZENIA (kupowane u handlarza w obozie)
    // ===============================================================
    public static int GetUpgradeLevel(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0;
        foreach (UpgradeLevel u in Data.upgrades) if (u.id == id) return u.level;
        return 0;
    }

    public static void SetUpgradeLevel(string id, int level)
    {
        if (string.IsNullOrEmpty(id)) return;
        foreach (UpgradeLevel u in Data.upgrades)
            if (u.id == id) { u.level = level; Save(); return; }
        Data.upgrades.Add(new UpgradeLevel { id = id, level = level });
        Save();
    }

    // ===============================================================
    // BIEGI
    // ===============================================================
    public static int RunsStarted { get { return Data.runsStarted; } }
    public static int Deaths { get { return Data.deaths; } }
    public static LastRunInfo LastRun { get { return Data.lastRun; } }
    public static int BestRooms { get { return Data.bestRooms; } }
    public static int BestLevel { get { return Data.bestLevel; } }
    public static int TotalKills { get { return Data.totalKills; } }
    public static int TotalRoomsCleared { get { return Data.totalRoomsCleared; } }
    public static int TotalEssenceEarned { get { return Data.totalEssenceEarned; } }
    public static int BossesKilled { get { return Data.bossesKilled; } }
    public static int MiniBossesKilled { get { return Data.miniBossesKilled; } }

    // Liczniki na cale zycie gry (pod przyszle osiagniecia). Zapis przy koncu biegu.
    public static void CountBossKill(bool miniBoss)
    {
        if (miniBoss) Data.miniBossesKilled++; else Data.bossesKilled++;
        Save();
    }

    // Zwraca true, gdy to nowy rekord komnat
    public static bool RecordRunTotals(int rooms, int level, int kills, int essence)
    {
        bool newRecord = rooms > Data.bestRooms;
        if (newRecord) Data.bestRooms = rooms;
        if (level > Data.bestLevel) Data.bestLevel = level;
        Data.totalKills += Mathf.Max(0, kills);
        Data.totalRoomsCleared += Mathf.Max(0, rooms);
        Data.totalEssenceEarned += Mathf.Max(0, essence);
        Save();
        return newRecord;
    }

    public static int LastLoreIndex
    {
        get { return Data.lastLoreIndex; }
        set { Data.lastLoreIndex = value; Save(); }
    }

    public static void RecordRunStarted()
    {
        Data.runsStarted++;
        Save();
    }

    // Koniec biegu (na razie tylko smierc). Lassi skomentuje go przy nastepnej rozmowie.
    public static void RecordRunEnd(bool died, int level, CharacterClass profession, int roomsCleared, string killerName)
    {
        if (died) Data.deaths++;

        Data.lastRun = new LastRunInfo
        {
            exists = true,
            died = died,
            level = level,
            professionIndex = (int)profession,
            roomsCleared = roomsCleared,
            killerName = killerName ?? "",
            commentedByLassi = false
        };
        Save();
    }

    public static void MarkLastRunCommented()
    {
        Data.lastRun.commentedByLassi = true;
        Save();
    }
}
