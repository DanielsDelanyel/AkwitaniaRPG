using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager instance;

    private DialogueNode currentNode;
    private NPCStats currentNPC;

    [Header("Panel Prezentow")]
    public GameObject giftOverlay;

    public GameObject[] elementsToHide;

    [Header("Glowne Okno")]
    public GameObject dialogueWindow;
    public Image portraitImage;
    public TextMeshProUGUI nameText;
    public TextMeshProUGUI greetingText;

    [Header("Sklep")]
    public GameObject shopPanel;

    [Header("Opcje Dialogowe")]
    public GameObject[] optionButtons;
    public TextMeshProUGUI[] optionTexts;

    [Header("Przewijanie opcji")]
    [Tooltip("Gdy opcje nie mieszcza sie w OptionsArea, mozna je przewijac kolkiem myszy " +
             "albo przeciagajac. Przewijanie buduje sie samo przy starcie gry - nie trzeba " +
             "niczego zmieniac w scenie.")]
    public bool scrollableOptions = true;
    [Tooltip("Ile pikseli na jeden 'zabek' kolka myszy.")]
    public float scrollSensitivity = 40f;
    [Tooltip("Pasek przewijania po prawej stronie (widoczny tylko, gdy jest co przewijac).")]
    public bool showScrollbar = true;
    public float scrollbarWidth = 8f;
    public Color scrollbarColor = new Color(0.85f, 0.75f, 0.5f, 0.8f);
    public Color scrollbarTrackColor = new Color(0f, 0f, 0f, 0.25f);

    private ScrollRect optionsScroll;

    [Header("Przyciski Akcji")]
    public GameObject tradeButton;
    public GameObject giftButton;

    [Header("Blokady")]
    public TopDownMovement playerMovement;

    void Awake()
    {
        instance = this;

        if (scrollableOptions) BuildOptionsScroll();
    }

    // ===============================================================
    // PRZEWIJANIE OPCJI
    // Owijamy OptionsArea w okno przewijania (ScrollRect) w trakcie gry:
    //   [Viewport w miejscu starego OptionsArea, przycina to, co wystaje]
    //       OptionsArea (rosnie w dol razem z liczba opcji)
    //       Pasek przewijania
    // Dzieki temu scena zostaje bez zmian, a OptionsArea dalej ustawiasz
    // w edytorze jak dotad.
    // ===============================================================
    private void BuildOptionsScroll()
    {
        if (optionButtons == null || optionButtons.Length == 0 || optionButtons[0] == null) return;

        RectTransform content = optionButtons[0].transform.parent as RectTransform;
        if (content == null) return;

        // Juz owiniete (np. drugi Awake) - nic nie rob
        if (content.GetComponentInParent<ScrollRect>() != null) return;

        RectTransform parent = content.parent as RectTransform;

        // 1. Viewport: dokladnie to samo miejsce i rozmiar co OptionsArea w scenie
        GameObject viewportGo = new GameObject("OptionsViewport",
            typeof(RectTransform), typeof(RectMask2D), typeof(Image), typeof(ScrollRect));
        viewportGo.layer = content.gameObject.layer;

        RectTransform viewport = (RectTransform)viewportGo.transform;
        viewport.SetParent(parent, false);
        viewport.SetSiblingIndex(content.GetSiblingIndex());
        viewport.anchorMin = content.anchorMin;
        viewport.anchorMax = content.anchorMax;
        viewport.pivot = content.pivot;
        viewport.anchoredPosition = content.anchoredPosition;
        viewport.sizeDelta = content.sizeDelta;
        viewport.localScale = content.localScale;

        // Przezroczyste tlo - tylko po to, zeby kolko i przeciaganie dzialaly
        // tez nad pustym miejscem miedzy przyciskami
        Image catcher = viewportGo.GetComponent<Image>();
        catcher.color = new Color(0f, 0f, 0f, 0f);

        // 2. OptionsArea do srodka: przyklejone do gory, wysokosc liczona z przyciskow
        float width = content.rect.width;
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(width, content.sizeDelta.y);

        ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
        if (fitter == null) fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 3. Samo przewijanie
        optionsScroll = viewportGo.GetComponent<ScrollRect>();
        optionsScroll.content = content;
        optionsScroll.viewport = viewport;
        optionsScroll.horizontal = false;
        optionsScroll.vertical = true;
        optionsScroll.movementType = ScrollRect.MovementType.Clamped;
        optionsScroll.inertia = true;
        optionsScroll.decelerationRate = 0.1f;
        optionsScroll.scrollSensitivity = scrollSensitivity;

        // 4. Pasek przewijania
        if (showScrollbar)
        {
            optionsScroll.verticalScrollbar = BuildScrollbar(viewport);
            optionsScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }
    }

    private Scrollbar BuildScrollbar(RectTransform viewport)
    {
        GameObject barGo = new GameObject("OptionsScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        barGo.layer = viewport.gameObject.layer;

        RectTransform bar = (RectTransform)barGo.transform;
        bar.SetParent(viewport, false);
        bar.anchorMin = new Vector2(1f, 0f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(1f, 0.5f);
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = new Vector2(scrollbarWidth, 0f);
        barGo.GetComponent<Image>().color = scrollbarTrackColor;

        GameObject areaGo = new GameObject("Sliding Area", typeof(RectTransform));
        RectTransform area = (RectTransform)areaGo.transform;
        area.SetParent(bar, false);
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = area.offsetMax = Vector2.zero;

        GameObject handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        RectTransform handle = (RectTransform)handleGo.transform;
        handle.SetParent(area, false);
        handle.offsetMin = handle.offsetMax = Vector2.zero;
        Image handleImg = handleGo.GetComponent<Image>();
        handleImg.color = scrollbarColor;

        Scrollbar scrollbar = barGo.GetComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleImg;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        return scrollbar;
    }

    // Po zmianie wezla wracamy na gore listy
    private void ResetOptionsScroll()
    {
        if (optionsScroll == null) return;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(optionsScroll.content);
        optionsScroll.StopMovement();
        optionsScroll.verticalNormalizedPosition = 1f;
    }

    // ===============================================================
    // STAN OKIEN - czyta to UIEscapeHandler oraz InventoryUI i StatsUI,
    // zeby nie otwierac swoich okien w trakcie rozmowy.
    // ===============================================================
    public bool IsDialogueOpen { get { return dialogueWindow != null && dialogueWindow.activeSelf; } }
    public bool IsGiftPanelOpen { get { return giftOverlay != null && giftOverlay.activeSelf; } }
    public bool IsShopOpen { get { return shopPanel != null && shopPanel.activeSelf; } }

    // Mapowanie: przycisk nr X -> ktora opcja w wezle.
    // Potrzebne, bo czesc opcji moze byc UKRYTA przez warunki zadan,
    // wiec numery przyciskow nie odpowiadaja juz indeksom w tablicy.
    private readonly System.Collections.Generic.List<int> visibleOptions
        = new System.Collections.Generic.List<int>();

    private void DisplayNode(DialogueNode node)
    {
        currentNode = node;
        greetingText.text = node.npcText;

        // 1. Zbieramy opcje, ktore spelniaja swoje warunki
        visibleOptions.Clear();

        if (node.options != null)
        {
            for (int i = 0; i < node.options.Length; i++)
            {
                if (node.options[i] != null && node.options[i].IsVisible())
                    visibleOptions.Add(i);
            }
        }

        // NOWE: jesli widocznych opcji jest wiecej niz przyciskow w scenie,
        // dorabiamy brakujace przyciski (kopie ostatniego). Wczesniej nadmiarowe
        // opcje po cichu znikaly - np. "Odchodze..." u Lassi przy 6 opcjach i 5 przyciskach.
        EnsureButtonCount(visibleOptions.Count);

        // 2. Rozdajemy je po przyciskach
        for (int b = 0; b < optionButtons.Length; b++)
        {
            if (b < visibleOptions.Count)
            {
                optionButtons[b].SetActive(true);
                optionTexts[b].text = (b + 1) + ". " + node.options[visibleOptions[b]].text;
            }
            else
            {
                optionButtons[b].SetActive(false);
            }
        }

        ResetOptionsScroll();
    }

    // Dorabia przyciski opcji, gdy jest ich za malo. Kopia ostatniego przycisku
    // trafia do tego samego rodzica (OptionsArea), wiec Vertical Layout Group
    // sam ustawi ja pod pozostalymi, a przewijanie obejmie ja automatycznie.
    private void EnsureButtonCount(int needed)
    {
        if (optionButtons == null || optionButtons.Length == 0) return;
        if (needed <= optionButtons.Length) return;

        GameObject template = optionButtons[optionButtons.Length - 1];
        if (template == null) return;

        int oldCount = optionButtons.Length;
        System.Array.Resize(ref optionButtons, needed);
        System.Array.Resize(ref optionTexts, needed);

        for (int i = oldCount; i < needed; i++)
        {
            GameObject clone = Instantiate(template, template.transform.parent);
            clone.name = "OptionButton_" + (i + 1);

            optionButtons[i] = clone;
            optionTexts[i] = clone.GetComponentInChildren<TextMeshProUGUI>(true);

            // Kopia dziedziczy klikniecie ustawione w Inspektorze (z numerem
            // ostatniego przycisku) - zastepujemy je wlasnym, z wlasciwym numerem.
            Button btn = clone.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick = new Button.ButtonClickedEvent();
                int index = i;
                btn.onClick.AddListener(() => OnOptionClicked(index));
            }
        }

        Debug.Log($"DialogueManager: dorobiono przyciski opcji do {needed} " +
                  "(warto dodac je na stale w scenie, patrz OptionsArea).");
    }

    public void StartDialogue(NPCStats npc, DialogueNode startNode, bool canTrade)
    {
        currentNPC = npc;
        dialogueWindow.SetActive(true);

        // Rozmowa zaklada wlasna blokade ruchu. Zdejmie ja dopiero CloseDialogue,
        // wiec otwarcie i zamkniecie plecaka w miedzyczasie jej nie skasuje.
        UILock.Set("Dialogue", true);

        string npcName = npc != null ? npc.npcName : "Nieznajomy";
        nameText.text = npcName;

        if (npc != null && npc.portrait != null)
        {
            portraitImage.sprite = npc.portrait;
            portraitImage.gameObject.SetActive(true);
        }
        else
        {
            portraitImage.gameObject.SetActive(false);
        }

        tradeButton.SetActive(canTrade);
        giftButton.SetActive(true);

        // ZADANIA: rozmowa moze byc celem sama w sobie, a takze
        // momentem dostarczenia przedmiotu tej postaci.
        ReportQuestTalk(npc);

        DisplayNode(startNode);
    }

    public void CloseDialogue()
    {
        if (dialogueWindow != null) dialogueWindow.SetActive(false);
        currentNode = null;
        currentNPC = null;

        UILock.Set("Dialogue", false);
    }

    // UWAGA: parametr to numer PRZYCISKU, nie pozycja w tablicy opcji.
    public void OnOptionClicked(int buttonIndex)
    {
        if (currentNode == null) return;
        if (buttonIndex < 0 || buttonIndex >= visibleOptions.Count) return;

        int optionIndex = visibleOptions[buttonIndex];
        if (optionIndex >= currentNode.options.Length) return;

        DialogueOption selectedOption = currentNode.options[optionIndex];

        // --- PAMIEC ROZMOWY ---
        // Ustawiamy znacznik PRZED przejsciem do nastepnego wezla, zeby ten
        // wezel juz "wiedzial", ze np. gracz sie przedstawil.
        if (!string.IsNullOrEmpty(selectedOption.setFlag))
        {
            WorldState.SetFlag(selectedOption.setFlag);
            Debug.Log($"Dialog: zapamietano znacznik '{selectedOption.setFlag}'.");
        }

        // --- ZADANIA ---
        if (selectedOption.questToStart != null)
            QuestManager.StartQuest(selectedOption.questToStart);

        if (selectedOption.questToComplete != null)
            QuestManager.CompleteQuest(selectedOption.questToComplete);

        if (selectedOption.affinityChange != 0 && currentNPC != null)
        {
            currentNPC.ModifyAffinity(selectedOption.affinityChange);
            Debug.Log($"Sympatia zmienia sie o {selectedOption.affinityChange}. Wynosi teraz: {currentNPC.affinity}");
        }

        // Opcje zbudowane w kodzie (np. zakupy w obozie) moga cos zrobic przy wyborze
        if (selectedOption.onChosen != null) selectedOption.onChosen.Invoke();

        if (selectedOption.nextNode != null) DisplayNode(selectedOption.nextNode);
        else CloseDialogue();
    }

    // Zglasza zadaniom, ze gracz rozmawia z ta postacia
    private void ReportQuestTalk(NPCStats npc)
    {
        if (npc == null) return;

        UniqueId uid = npc.GetComponent<UniqueId>();
        if (uid == null) return;

        QuestManager.ReportTalk(uid.Id);
        QuestManager.ReportDelivery(uid.Id);
    }

    public NPCStats GetCurrentNPC()
    {
        return currentNPC;
    }

    public void OpenGiftPanel()
    {
        if (InventoryUI.instance != null) InventoryUI.instance.inventoryWindow.SetActive(true);
        if (giftOverlay != null) giftOverlay.SetActive(true);
        dialogueWindow.SetActive(false);

        foreach (GameObject obj in elementsToHide)
        {
            if (obj != null) obj.SetActive(false);
        }
    }

    public void CloseGiftPanel()
    {
        if (giftOverlay != null) giftOverlay.SetActive(false);
        if (InventoryUI.instance != null) InventoryUI.instance.inventoryWindow.SetActive(false);

        if (InventoryUI.instance != null && InventoryUI.instance.draggedItem != null)
        {
            InventoryUI.instance.Add(InventoryUI.instance.draggedItem, InventoryUI.instance.draggedAmount);
            InventoryUI.instance.ClearDraggedItem();
        }

        if (currentNPC != null) dialogueWindow.SetActive(true);

        foreach (GameObject obj in elementsToHide)
        {
            if (obj != null) obj.SetActive(true);
        }
    }

    public void TriggerGiftReaction(int affinityChange)
    {
        CloseGiftPanel();

        DialogueNode nextNode = null;

        if (affinityChange >= 5) nextNode = currentNPC.reactionLove;
        else if (affinityChange <= -5) nextNode = currentNPC.reactionHate;
        else nextNode = currentNPC.reactionNeutral;

        if (nextNode != null)
        {
            DisplayNode(nextNode);
        }
        else
        {
            Debug.LogWarning("Brakuje przypisanego wezla reakcji u NPC!");
            CloseDialogue();
        }
    }

    // --- TU BYL BLAD: panel sie wlaczal, ale nikt nie mowil ShopManagerowi, z kim handlujemy ---
    public void OpenShopPanel()
    {
        // ShopManager sam sie odnajduje, nawet gdy jego obiekt jest wylaczony
        ShopManager shop = ShopManager.instance;

        if (shop == null)
        {
            Debug.LogError("Nie znaleziono ShopManagera w scenie! " +
                           "Sprawdz, czy skrypt ShopManager wisi na obiekcie ShopPanel.");
            return;
        }

        // TU BYL CICHY BLAD: gdy pole 'Shop Panel' bylo puste, kod po prostu
        // pomijal aktywacje i szedl dalej, a potem dziwil sie brakiem menedzera.
        if (shopPanel == null)
        {
            Debug.LogWarning("DialogueManager: pole 'Shop Panel' jest puste! " +
                             "Uzywam obiektu ShopManagera. Uzupelnij te referencje w Inspektorze.");
            shopPanel = shop.gameObject;
        }

        shopPanel.SetActive(true);
        shop.OpenShop(currentNPC);

        if (InventoryUI.instance != null) InventoryUI.instance.inventoryWindow.SetActive(true);

        dialogueWindow.SetActive(false);

        foreach (GameObject obj in elementsToHide)
        {
            if (obj != null) obj.SetActive(false);
        }
    }

    public void CloseShopPanel()
    {
        // Najpierw zamykamy sklep - odda gracz owi przedmiot lezacy na stole
        if (ShopManager.instance != null) ShopManager.instance.CloseShop();

        if (shopPanel != null) shopPanel.SetActive(false);

        if (InventoryUI.instance != null && InventoryUI.instance.draggedItem != null)
        {
            InventoryUI.instance.Add(InventoryUI.instance.draggedItem, InventoryUI.instance.draggedAmount);
            InventoryUI.instance.ClearDraggedItem();
        }

        if (InventoryUI.instance != null) InventoryUI.instance.inventoryWindow.SetActive(false);

        if (currentNPC != null) dialogueWindow.SetActive(true);

        foreach (GameObject obj in elementsToHide)
        {
            if (obj != null) obj.SetActive(true);
        }
    }
}