# Akwitania – notatki współpracy z Claude

Ten plik prowadzi Claude. Zbiera, co już zrobiliśmy, jak zbudowany jest projekt i co zostało do zrobienia.
**Claude aktualizuje go po każdej sesji pracy nad grą.** Opis gry dla innych ludzi jest w `README.md`.

Ostatnia aktualizacja: **2026-12-04** (skażenie barona, kwestie bossów, zamknięte zadania)

---

## Projekt w skrócie
- **Akwitania** to Action-RPG 2D top-down w pixel arcie, Unity 6 + URP 2D, C#.
- Repozytorium: https://github.com/DanielsDelanyel/AkwitaniaRPG
- Folder lokalny: `P:\Unity Projects\Projekt_Akwitania`
- Skrypty: `Assets/Scripts` (płasko, ok. 100 plików), narzędzia edytora w `Assets/Scripts/Editor`
- Sceny: patrz „Spis zawartości projektu” niżej.
- **Od 2026-12-01 najpierw tryb Wyniszczenie** (Hades + RPG, opis w sekcji „Wyniszczenie” niżej). Tryb fabularny (docelowo 2–3 h) powstaje potem i odblokowuje się za dojście do wybranego piętra Wyniszczenia.
- Ostatnie commity: V0.5.3 (2026-10-11), V0.5.4 (2026-10-25)

## Architektura i konwencje (trzymać się ich)
- **Bootstrap + additive loading:** lokacje są ładowane i podmieniane przez `LocationManager`. Gracz i menedżery żyją w Bootstrap.
- **Menedżery jako singletony** z `DontDestroyOnLoad` (`LocationManager`, `SoundManager`, `MusicPlayer`, `QuestManager`…).
- **Dane w ScriptableObjectach:** `ItemData`, `Quest`, `LootTable`, `SkillData`, `DialogueNode`. Bazy są w `Resources` (`ItemDatabase`, `QuestDatabase`, `SkillDatabase`). Nowy przedmiot trzeba dodać do bazy: ⋮ → „Znajdz wszystkie przedmioty w projekcie”.
- **Stan świata:** `WorldState` przechowuje znaczniki (flags) i dane NPC, a `SaveManager` zapisuje go do JSON. Obiekty w scenie mają `UniqueId`.
- **Zadania:** gra tylko *zgłasza* zdarzenia (`QuestManager.ReportKill` itd.), a menedżer sam sprawdza, których zadań dotyczą.
- **Blokady ruchu:** `UILock` (licznik powodów). **Walka:** `CombatTracker` (czy ktoś goni gracza). **Komunikaty nad głową:** `PlayerNotice.Show("...")`.
- **Klawisze:** `GameSettings.GetKey("Akcja")` i zdarzenie `OnKeyBindingsChanged`. Nową akcję dodaje się w `DefaultKeyBindings`.
- **Obrażenia:** interfejs `IDamageable` (gracz i stworzenia). **Statusy:** `StatusEffectController` obok `Creature`/`PlayerStats`.
- **Komentarze w kodzie po polsku, BEZ polskich znaków** (ą → a itd.). Część starszych plików ma zepsute kodowanie (`�`), m.in. `NPCStats.cs` i `NPCInteraction.cs`. Przy edycji nie ruszać tych linii.
- Canvas: **Scale With Screen Size, 1920×1080**, Screen Space – Overlay (Bootstrap i MainMenu).

## Jak pracujemy
- Rozmowa po polsku, na luzie.
- Claude edytuje skrypty bezpośrednio w projekcie. **Nie ma Unity, więc nie kompiluje.** Każdą zmianę trzeba sprawdzić w edytorze.
- Sceny i prefaby otwarte w Unity Claude zmienia tylko instrukcjami do wyklikania w Inspektorze, bo jego zmiana mogłaby się pogryźć z niezapisanymi zmianami.
- Gdy prośba brzmi „oceń, nie rób za mnie”, Claude tylko ocenia i podpowiada kierunek, bez gotowych rozwiązań.
- **Zanim Claude zacznie przeglądać pliki, sprawdza „Spis zawartości projektu” niżej.** Po dodaniu nowej mechaniki, przedmiotu, postaci czy sceny dopisuje je do spisu.
- Plan pracy (od 2026-12-01): demo Wyniszczenia (kamienie milowe W1–W6 na GitHubie) → pełne Wyniszczenie (W7) → tryb fabularny (M2–M8). Najpierw kod na placeholderach, grafiki dochodzą równolegle.

---

## Spis zawartości projektu (stan na 2026-11-03)
Szybka mapa tego, co już jest w grze. Ścieżki względem `Assets/`.

### Sceny (`Scenes/`)
| Scena | Co zawiera |
|---|---|
| `Bootstrap` | gracz, kamera, Canvas z całym UI, menedżery (zostają przez całą grę) |
| `MainMenu` | menu główne, opcje (prefab `OptionsPanel`) |
| `World` | świat zewnętrzny: wieś, zamek z murami i bramą, rzeka, las. **~80 MB**, w trakcie podziału na regiony |
| `Main_Village`, `Forest`, `Castle_and_area` | nowe regiony (2026-11-03), jeszcze puste |
| `VillageHouse_Interior` | wnętrze domu we wsi |
| `MysteriousCave_interior` | prawie pusta (3 KB) |
| `SampleCave` | przeniesiona do `Scenes/`, 0,5 MB – jaskinia z bossem? do sprawdzenia/uporządkowania |
| `SampleScene` | pozostałość, do usunięcia |

### Skrypty (`Scripts/`, 101 plików + 3 w `Editor/`)
- **Gracz:** `TopDownMovement` (ruch, dash), `PlayerStats` (statystyki, poziomy/EXP, klasy), `PlayerCombat`, `PlayerMeleeAttack` (hitbox broni), `PlayerSkills`, `PlayerEquipment`, `PlayerElevation` (mury), `PlayerAudio`, `PlayerHUD`, `PlayerNotice` (napisy nad głową), `HitFlashController` + shader `SpriteHitFlash`, `DamagePopup`, `DeathFadeEffect`
- **Walka i efekty:** `IDamageable`, `StatusEffectController`, `OnHitStatusData`, `CombatTracker`, `Projectile`, `WandSpell`, `FireSparkProjectile`, `PoisonCloudSpell`, `Shockwave`, `WindVortexEffect`, `ActiveSkillEffect`
- **Stworzenia i wrogowie:** `Creature` (HP, nastawienie Neutral/Aggressive…, `onProvoked`), `EnemyBrain` (wspólna baza nowych AI + interfejs `IRoomEnemy`), `CreatureAI` (dzik v2: zapowiedź, szarża z wyprzedzeniem, ogłuszenie o ścianę, odpoczynek), `WolfAI` (wilk, stado, skok + krwawienie), `LeprechaunAI` (leprekaun, taniec, gaz), `SwarmAI` (osa), `TreantBossAI` (drzewiec, miniboss), `BossIntro` (wymuszona rozmowa przed walką), `EnemyAreaHazard` (atak obszarowy z kołem ostrzegawczym: gaz, korzenie, uderzenie), `CorruptionAura` (skażenie barona: cząsteczki + oczyszczenie przy śmierci), `CreatureWander` (owca), `BanditAI` (wręcz, prowokacja/wybaczanie), `ArcherAI` (łucznik), `BossController` (Aztekowiec), `EnemyMeleeAttack`, `EnemyProjectile`, `SummonedCreature` + `SummonedCreatureAI` (przyzwane szkielety), `SpawnZone`, `CreatureLoot` + `LootTable`, `CreatureHoverInfo`, `CreatureStatusIndicator`
- **NPC i dialogi:** `NPCInteraction` (rozmowa, warunki startu dialogu, kara za prowokację), `NPCStats` (sympatia), `DialogueManager`, `DialogueNode` (opcje z flagami), `GiftSlot` (prezenty)
- **Przedmioty, ekwipunek, handel:** `ItemData`, `ItemDatabase`, `ItemFactory`, `ItemPickup`, `RarityUtils`, `InventoryUI`, `InventorySlot`, `InventoryTooltip`, `ContextMenuUI`, `SplitAmountUI`, `ShopManager`, `ShopItemSlot`, `TradeCenterSlot`, `TreasureChest`, `ChestRayEffect`, `LootArcMotion`
- **Zadania:** `Quest`, `QuestDatabase`, `QuestManager`, `QuestProgress`, `QuestLogUI`, `QuestLogEntry`
- **Umiejętności:** `PlayerPassives` (pasywne: Szał bitewny, Drugi oddech, Cień po dashu, Złoty język, Kościana horda, Podwójny młyniec), `DashStrike` (dash-cios z kijem, odblokowanie znacznikiem), `SkillData`, `SkillDatabase`, `SkillTreeUI`, `SkillNodeUI`, `SkillTreeArrow`, `PanZoomContent`, `PanZoomInputArea`, `SkillBarUI`, `SkillBarSlot`, `SkillHUD`, `SkillHUDSlot`
- **Kamera i mapa:** `CameraZoom` (przybliżanie =/-, na wirtualnej kamerze Cinemachine), `MapUI` (mapa pod M, widok lokacji/świata pod Tab, sama buduje UI), `MapRegionInfo` (opis lokacji dla mapy, opcjonalna własna grafika), `MinimapUI` (okrągła minimapa w prawym górnym rogu, ramka-obrazek np. kompas w polu Frame Sprite)
- **Wyniszczenie:** `MetaProgress` (meta.json), `RunTracker`, `CampLassiTalk` + `LassiCampTalkData`, `CampMerchantTalk` + `CampMerchantData`, `EssenceCounterUI`, `RunSummaryUI` (podsumowanie biegu po śmierci), `RunMerchantStock` (towar handlarza między komnatami), `RunInfoUI` (poziom, EXP i komnata na ekranie), `RunManager`, `Room`, `RoomExit`, `RunStartGate`
- **Świat, lokacje, zapis:** `LocationManager`, `RegionBorder`, `LocationEntrance`, `LocationSpawnPoint`, `RespawnPoint`, `ScreenFader`, `WorldState`, `UniqueId`, `SaveManager`, `SaveData`, `ElevationZone`, `TunnelOverlay`, `FadeWhenPlayerBehind`
- **Menu i ustawienia:** `MainMenuUI`, `PauseMenuUI`, `DeathScreenUI`, `OptionsMenu`, `OptionsTabsUI`, `GameSettings`, `KeyRebindButton`, `KeyRebindPopup`, `StatsUI`, `FeedbackPanel`, `UIEscapeHandler`, `UILock`
- **Dźwięk:** `SoundManager`, `MusicPlayer`
- **Edytor:** `PixelArtImporterTool`, `PlayFromMainMenu`, `RandomizableStatDrawer`

### Mechaniki w liczbach
- **Statystyki:** Siła, Witalność, Inteligencja, Zręczność, Charyzma. Obrażenia/obrona fizyczne i magiczne, krytyki, mana.
- **Klasy (11, liczone z % podziału statystyk, w tej kolejności):** Łowca ZR>50%, Mag INT>40%, Barbarzyńca SIŁ>45%, Obrońca WIT>45%, Bard CHAR>40%, Skrytobójca SIŁ+ZR, Paladyn SIŁ+INT, Nekromanta INT+WIT, Iluzjonista INT+CHAR, Mnich INT+ZR (hybrydy: suma >65% i różnica ≤15 pkt), Włóczęga (reszta).
- **Statusy:** Poison, Burn, Bleed, Slow, Stun.
- **Typy przedmiotów:** General, Consumable, Ring, Necklace, Weapon1h, Weapon2h, Bow, Second_Hand, Helmet, Armor, Legs, Boots, Ammo, Gift, Wand1h, Wand2h. **Rzadkość:** Common, Rare, Epic, Legendary (losowane statystyki).
- **Cele zadań:** TalkToNpc, KillCreature, KillNamed, CollectItem, DeliverItem, ReachLocation, OpenChest, Custom. **Kategorie:** główne, poboczne, zlecenia.
- **Klawisze domyślne:** Spacja dash, E interakcja, I ekwipunek, V statystyki, L dziennik, G drzewko, H pasek umiejętności, 1–8 hotbar, = / - przybliżenie, M mapa, Tab przełączanie widoku mapy.

### Treść
- **Przedmioty (`Items/`, 21):** mikstury leczenia (mała, zwykła, duża, wielka), piwo, truskawka, ciastko, truskawka-prezent; pierścienie (z rubinem, z szafirami); Fine Coat, Fine Hood, Simple Hood, Poor Duckin foottrooper's padded armor, Wizard's hat, Worn Wizard's hat; tarcze Viking's shield i Viking's chief shield; Ifrit's heart, Life essence, Scroll of death.
- **Broń (`Equipment/`, 16):** miecze Iron, Steel, Fencer's, Templar's, Exorcist's, Richard's, Syrius's, GodsSword; kije QuaterStaff, Wukong's Staff; łuk **HunterBow**; strzały Arrow i **MysticArrow** (pasują do „zestawu mistycznego łowcy” z fabuły); różdżki Novice's Fire Wand, Adept's Strange Wand; Ents_hand (łup z enta).
- **Umiejętności (`Resources/`, 2):** Powstanie Szkieletów (przyzwanie, 35% many), Wietrzny Młyniec (wir, 20 many). Czary różdżek: iskry ognia, trujący obłok.
- **Postacie i stworzenia (`Beings/`):** Aztekowiec (boss), BanditMeele1, BanditRange2 (łucznik), Boar, Sheep, Elder_Ent, Lassi, ShopKeeper (Shulu), Skeleton_0 (przyzwanie), sprite manekina treningowego (bez prefabu). Stare duplikaty `Prefabs/Boar` i `Prefabs/Sheep`.
- **Dialogi (`Dialogues/`):** Lassi 14 węzłów (start, znajoma, przedstawienie, flirt, pytania, prezenty, zadanie testowe), Shulu 2, Ent 1.
- **Zadania:** 1 testowe („przynieś truskawki” dla Lassi).
- **Tilesety (`Tiles/`):** placeholder 32 px, mury 3/4 + nakładka, kafle kolizji murów.

---

## Dziennik zmian

### Do 2026-09-20 (wcześniejsze sesje)
Handel i sklepy, bonusy klas, dash, skrzynie z łupem po łuku, lokacje (additive), tooltip ekwipunku, losowane statystyki przedmiotów, boss Aztekowiec, uniwersalny łup, walka wręcz z hitboxem broni, menu kontekstowe, `UIEscapeHandler`, pauza, panel feedbacku, menu główne, ekran śmierci i respawn, zapis stanu świata, AI bandyty i łucznika, strefy spawnu, `SoundManager`, bazy przedmiotów i zadań, system zadań, opcje ze zmianą klawiszy, `CombatTracker` i blokada wejść podczas walki.

### 2026-10-11
- **Dzik (`CreatureAI`):** zasięg agro, gubienie agro z uspokojeniem (`deaggroRange`, `loseAggroTime`), zgłaszanie się do `CombatTracker`. Z natury agresywny dzik reaguje dopiero w `aggroRange`.
- **Ent (Elder_Ent):** neutralny NPC-stworzenie. Po uderzeniu wpada w szał, traci 15 sympatii, nie da się z nim rozmawiać i blokuje drzwi. Po zgubieniu agro wybacza.
  - `BanditAI`: sekcja „Prowokacja” (`requireProvocation`, `forgiveAfterLosingAggro`, `loseAggroTime`)
  - `Creature`: zdarzenie `onProvoked`
  - `NPCInteraction`: `affinityPenaltyOnProvoke`
- **`NPCStats`:** sympatia od razu trafia do `WorldState`. Wcześniej ginęła po zmianie lokacji, jeśli gra nie została zapisana.
- **Prefab szkieleta** (`Skeleton_0`) przepięty na aktualne skrypty `SummonedCreature` i `SummonedCreatureAI`, które miały zerwane odwołania.

### 2026-10-12
- **Pamięć w dialogach:** opcje mają pola `setFlag`, `hideIfFlag` i `showOnlyIfFlag` (znaczniki w `WorldState`). `NPCInteraction` ma `startingNodeIfFlag` i `startingNodeFlag`.
- **Lassi:** przedstawienie się jest jednorazowe (znacznik `Lassi_przedstawiony`). Koniec z farmieniem +5 sympatii.

### 2026-10-24 – 2026-10-26
- Canvas Scaler przestawiony na Scale With Screen Size (zrobił użytkownik).
- **`InventoryTooltip`:** okno nie wychodzi poza ekran (`KeepOnScreen`, pole `screenMargin`). To samo dotyczy przypiętych „Szczegółów”.
- **Drzewko umiejętności:** przeciąganie i zoom działają na pustym tle (nowy `PanZoomInputArea`, doklejany automatycznie przez `PanZoomContent`).
- **Opcje → Controls:** lista przebudowana na wiersze `Row_...` (zrobił użytkownik). `KeyRebindButton` sam odświeża napis po zmianie lub resecie. Okno opcji jest prefabem (`Prefabs/OptionsPanel .prefab`) używanym w Bootstrap i MainMenu.
- **`SkillBarUI`:** po zmianie klawisza hotbara odświeża też pasek na dole ekranu (HUD pokazywał stary klawisz).
- **Nowy `FadeWhenPlayerBehind`:** obiekt robi się półprzezroczysty, gdy gracz za nim stoi. Do dodania na prefabie `Trees_shadow_source_0`.

### 2026-10-28
- Powstał ten plik (`CLAUDE.md`).
- **`DialogueManager`:** gdy widocznych opcji jest więcej niż przycisków w scenie, brakujące przyciski są dorabiane w trakcie gry (`EnsureButtonCount`). W scenie było tylko 5 przycisków (`OptionButton_1..5`), więc 6. opcja Lassi („Odchodzę…”) znikała.
- Lassi: użytkownik dodał jednorazowy flirt (znacznik `Lassi_flirt`).

### 2026-10-29
- **Placeholder tilesetu:** `Assets/Tiles/tileset_32_placeholder.png`, 512×256, 16×8 kafli po 32 px, przezroczyste tło. Przerobiony z grafiki z Gemini, tymczasowy, bo docelowy tileset robi grafik. Import: Sprite Mode Multiple, PPU 32, Filter Point, Compression None, Slice Grid By Cell Size 32×32.
- **Korony murów (chodnik z blankami):** `Assets/Tiles/wall_tops_32.png`, 256×128, 8×4 kafli po 32 px. Zbudowane z faktur placeholdera: zwieńczenie blanków z ramki muru, chodnik z bruku (wersja 2, pierwsza była rysowana od zera i nie pasowała stylem). Zestaw autotile: krawędzie, rogi, narożniki wewnętrzne, wąski chodnik (proste, zakręty, T, skrzyżowanie, końce) i warianty podłogi.
- **Mury 3/4 (wersja docelowa placeholdera):** `Assets/Tiles/wall_3q_32.png`, 36 kafli 32×32. Zrenderowane jako bryły w widoku 3/4 z faktur placeholdera: tylne blanki, chodnik z bruku, przednie blanki i ściana z cegieł wysoka na 1 kafel. Ściąga ułożenia jest w `sciaga_ukladania.png` (wysłana w czacie). `wall_tops_32.png` (płaski rzut z góry) jest nieaktualny i do usunięcia. Nakładka `wall_3q_front_32.png` (te same numery kafli, same przednie blanki) jest na Tilemapę `Mury_przod` nad graczem. Kafle z blankami mają numery 3, 4, 5, 10, 11, 17, 18, 19, 20, 22, 31–35.
- **Wchodzenie na mury (2026-10-30):** nowe `PlayerElevation` (na graczu, przełącza warstwę fizyki `Player`/`PlayerGora`, sam koryguje poziom na podstawie obrysu muru) i `ElevationZone` (trigger na górze schodów). Kolizje murów na 2 niewidocznych tilemapach: `MuryDol` (obrys muru, blokuje z ziemi) i `MuryGora` (krawędzie chodnika). Composite Collider z Geometry Type = Polygons. Kafle pomocnicze `Assets/Tiles/kolizje_gora_32.png` (pasy 6 px po stronach z blankami, 16 kombinacji N/E/S/W i pełny) służą do malowania `Kolizje_MuryGora`. `Kolizje_MuryDol` najprościej zrobić z kopii Tilemapy `castle` z wyłączonym rendererem. Brama: `TunnelOverlay` na Tilemapie `Tunel_wierzch` (kopia kafli muru nad przejściem, warstwa in front) chowa się, gdy gracz jest na murach. Przejście ma trigger na MuryDol (żeby gracz na murze nad bramą nie „spadał”) i boczne ścianki tunelu. Na mur wchodzi się TYLKO strefą schodów. Kolizje murów ostatecznie z Box Colliderów, a MuryDol z Geometry Type = Polygons. Do zrobienia przez użytkownika w Unity: warstwy, macierz kolizji, tilemapy kolizji, schody.
- **Brama działa (2026-10-30):** słupki `Gate` na warstwie MuryDol; trigger `Tunel_obrys` powiększony na cały wycięty fragment muru (ściana + chodnik + tylne blanki), bo przy 1 kaflu gracz przy przedniej krawędzi „spadał” do tunelu.
- **Mosty (plan):** pomost z kafli na osobnej Tilemapie nad `Water`; woda blokuje przez niewidoczną Tilemapę kolizji, w której pod mostem kafli nie ma; barierki jako cienkie Box Collidery. Prefab tylko dla mostów z logiką (zwodzony, zniszczalny) albo gdy pod mostem da się przejść (wtedy system z murów).
- **Podział świata na regiony (2026-11-03):** nowe sceny `Main_Village`, `Forest`, `Castle_and_area` (puste). Nowy skrypt `RegionBorder` (trigger na krawędzi regionu, przejście bez klawisza E, blokada w walce). Spawny przez istniejące `LocationSpawnPoint` (kilka ID na scenę). `World.unity` urosła do ~80 MB.
- Zadania i milestone'y są w GitHub Issues repo `AkwitaniaRPG` (#1–#53 i #57, M1–M8). Od 2026-11-22 kolejność pracy: numer w tytule („01 · …”) + etykiety `priorytet: 1 – teraz` (porządki i świat), `2 – wycinek` (mechaniki i treść prologu i aktu 1), `3 – przy okazji` (drobne poprawki), `4 – później` (zamek, akt 2–3, oprawa, wydanie). W opisie każdego zadania „Najpierw: #…”. Przebudowa dialogów to #57 (kolejność 09). Lista grafik w dokumencie „Grafiki do Akwitanii”.
- **Zoom i mapa (2026-11-23):** `CameraZoom`, `MapUI`, `MapRegionInfo`; nowe akcje `ZoomIn`, `ZoomOut`, `ToggleMap`, `MapSwitchView` w `GameSettings`; Escape zamyka mapę (`UIEscapeHandler`). Mapa lokacji robiona na żywo osobną kamerą (bez warstw UI/Player/PlayerGora/NPC/Enemy) albo z własnej grafiki; PNG podkładu przez menu kontekstowe MapUI w Play Mode (zapis do `Assets/Maps`).
- **Ciemny obraz przy rozdzielczości innej niż natywna (2026-11-23):** build uruchomiony w pełnym ekranie z portretową rozdzielczością (1080×1920 na monitorze 1920×1080) renderuje kwadrat 1080×1080 z dodatkowo nałożoną gammą (kolory = oryginał^2.2). To nie post-processing (kamera MainMenu ma go wyłączonego, `Fader` nieaktywny). Projekt: Linear, DX12 (Auto Graphics API), Unity 6000.3.5f2. Układ pod telefon testować w **Device Simulator** albo w oknie (`-screen-fullscreen 0`). Test teorii: wyłączyć Auto Graphics API for Windows i dać Direct3D11 na górę. MainMenu nie jest gotowe na pion: przyciski kotwiczone w lewym dolnym rogu, `Background` i `LogoGroup` rozciągnięte (0–1), więc ściskane.
- Plan mapy świata: Azgaar (planowanie), potem Wonderdraft/Inkarnate (grafika), potem Krita (postarzenie w stylu mapy Królestw Północy).

### 2026-11-27
- **Porządki z GitHuba:** prefaby `Prefabs/Boar` i `Prefabs/Sheep` już usunięte; `Tiles/wall_tops_32.png` nieużywany w paletach ani w sprawdzonych scenach, do usunięcia w Unity (#3). Lista `keyRebindButtons` pusta w prefabie i w MainMenu (#6 zrobione). Lassi: `Quest To Start` zostaje tylko w `Lassi_TestQuestIntro`, opcja zlecenia w `Start` i `Start_known` już nie startuje zadania; dodana odmowa „Może później…” (#7). `Lassi_Introduced` prowadzi do `Lassi_Start_known`, więc opcja zadania jest.
- **Zapis śmierci (`Creature`):** pole `rememberDeath` (domyślnie wyłączone). Przy śmierci ustawia znacznik `dead_<UniqueId>` w `WorldState`; w `Awake` stworzenie z tym znacznikiem od razu się wyłącza i niszczy. Wymaga `UniqueId` na obiekcie w scenie. Tylko dla ręcznie postawionych (ent, drwale, bossowie), nie dla `SpawnZone`. Sprawdzone w Unity, działa (#8).
- **Przewijanie opcji dialogu (`DialogueManager`, #9):** przy starcie gry `OptionsArea` jest owijane w `OptionsViewport` (ScrollRect + RectMask2D, to samo miejsce i rozmiar), dostaje `ContentSizeFitter` i rośnie w dół; kółko myszy i przeciąganie, pasek po prawej (AutoHide). Pola `scrollableOptions`, `scrollSensitivity`, `showScrollbar`, kolory paska. Po każdym węźle lista wraca na górę. Scena bez zmian.

### 2026-11-29
- **Ramki UI 9-slice (#10):** instrukcja dla użytkownika (Sprite Editor → Border, Image Type: Sliced, Pixels Per Unit Multiplier). Główne grafiki ram: `UI/Action_panel.png` (10 okien `Background…`), `UI/Gemini_Generated_Image_dqgth…-export.png` (`SkillBar`, `SkillsPanel`, `Stats`, `TooltipWindow`, `SplitPanel`), `UI/dialog template.jpg` (`MenuBox`, `ContextMenuArea`), `UI/dialogue_background.png` (`DialogueWindow`), plus nierozpoznany arkusz paneli (`MainPanel`, `DeathPanel`, `QuestLogWindow`…) i arkusz przycisków. `Action_panel` i `dialog template` mają Filter Mode Bilinear (do zmiany na Point).
- **`LocationEntrance`: prostokątny obszar wejścia.** Pola `useBoxArea`, `interactionSize` (X, Y), `interactionOffset`; metoda `IsInRange`. Domyślnie wyłączone, więc stare wejścia działają kołem `interactionRange` jak dotąd. Gizmo rysuje prostokąt. Powód: do domu dało się wejść od dachu i od tyłu.

### 2026-11-30
- **Dash-cios (#18), nowy `DashStrike` (na graczu):** dash z kijem przelatuje przez przeciwników (na czas dasha `Physics2D.IgnoreCollision` z pobliskimi stworzeniami) i trafia każdego raz za 70–85% obrażeń zwykłego ciosu (`PlayerCombat.CalculateMeleeDamage`, nowa wspólna metoda), z krytykiem i efektem dodatkowym broni. Trafienia liczone `CircleCastAll` po drodze, przyzwane szkielety pomijane. Odblokowanie: znacznik `Umiejetnosc_DashCios` w `WorldState` (ustawić w dialogu Bogdana polem `Set Flag`), komunikat nad głową przy odblokowaniu; `debugAlwaysUnlocked` do testów. `ItemData` ma nowe pole `isStaff` (zaznaczyć w QuaterStaff i Wukong's Staff).

### 2026-12-01
- **Zwrot w planie: najpierw tryb Wyniszczenie** (wywiad z użytkownikiem po konsultacji z grafikiem; koncepcja w sekcji „Wyniszczenie”). Przerobione: roadmapa (artefakt + PDF), „Grafiki do Akwitanii” (nowa sekcja z planem demo, stary plan opisany jako tryb fabularny, odpowiedź w komentarzu o kierunkach: 4), GitHub: kamienie milowe M2–M8 przemianowane na „Fabuła: …”, nowe W1–W7, etykieta `priorytet: 2 – wycinek` → `priorytet: 2 – demo`, nowa `wyniszczenie`, 29 nowych zadań (#59–#87), 7 przeniesionych do W, reszta fabuły bez numerów z `priorytet: 4 – później`.
- **Menu → Endless:** `MainMenuUI` ma `endlessButton` i `storyModeLocked` (domyślnie włączone: „Nowa gra” i „Wczytaj grę” nieaktywne). `GameSession.IsEndless`; `LocationManager` ma `endlessStartLocation` = `Oboz` i `endlessStartSpawnId` = `Start`.
- **Meta-postęp:** nowy `MetaProgress` (statyczny, plik `meta.json` obok zapisów, osobno od `save01.json`): znaczniki, usłyszane przepisy, waluta stała (licznik), liczba biegów i śmierci, dane ostatniego biegu.
- **Lassi w obozie:** `CampLassiTalk` (na Lassi w scenie `Oboz`) + dane `LassiCampTalkData` (plik `Dialogues/Lassi/Lassi_Oboz.asset`: pierwsze spotkanie, 10 przepisów na klasy, 7 kwestii lore, 5 komentarzy do śmierci z `{poziom}`/`{klasa}`/`{komnaty}`/`{zabojca}`, kwestie powtórki). Przy każdej wizycie jeden temat: pierwsze spotkanie → komentarz śmierci (80%) → przepis (40%, każdy raz na całą grę) → lore (bez powtórki z rzędu); potem tylko krótkie pożegnanie. Węzły dialogu tworzone w trakcie gry i podstawiane do `NPCInteraction.startingNode`.
- **`RunTracker`** (w Bootstrap): w trybie Endless zapisuje śmierć (poziom, klasa, komnaty) do `MetaProgress`; `BeginRun()` resetuje postać na start biegu.
- **Pętla komnat (#59–#63, #65):** jedna scena biegu (`Bieg_Las`), komnaty to prefaby. `Room` (punkty wejścia/spawnu/nagrody, `cameraBounds` dla `CinemachineConfiner2D`, wyjścia, fale wrogów; wrogowie dostają `Aggressive`, duży zasięg agro i mnożnik trudności HP/obrażeń), `RoomExit` (zamknięte do oczyszczenia, potem ikona nagrody NASTĘPNEJ komnaty; `blocker`, wizualia), `RunManager` (pule prefabów: walka/handlarz/minibos/boss; trasa 4 walki → minibos → 4 walki → handlarz → boss, potem okrążenia z `difficultyPerLoop`; 1–3 wyjścia, szansa na drzwi do handlarza; nagrody EXP/złoto/przedmiot z `LootTable`, minibos/boss dają walutę stałą; przejście z ekranem `LocationManager.fader`), `RunStartGate` (trigger w obozie: `RunTracker.BeginRun` + `GoTo(Bieg_Las)`). `RunTracker`: zapamiętuje stan początkowy postaci, reset (poziom, statystyki, złoto, umiejętności, ekwipunek) + broń i przedmioty startowe. `DeathScreenUI` w trybie Endless: „Lassi cię odnalazła”, bez kary złota, powrót do `Oboz` i reset postaci.

### 2026-12-02
- **Nazwy w projekcie:** obóz to scena **`Camp`** (spawn `CampSpawn`, wyjście `IntoForest` z `RunStartGate`), scena biegu to **`Run_Forest`**, pierwsza komnata `Prefabs/Rooms/Las_01`. `RunTracker` siedzi na Canvasie w Bootstrap.
- **Błąd „Scene 'Oboz' couldn't be loaded” i znikający Canvas:** w Bootstrap były DWA `LocationManager` (na obiekcie LocationManager i omyłkowo na Canvasie). Singleton niszczy duplikat razem z całym obiektem, więc ginął Canvas (UI, `RunTracker`, minimapa), a działał ten ze starym `Oboz`. Rozwiązanie: usunąć komponent z Canvasa, ustawić pola na obiekcie LocationManager.
- `MinimapUI` i `MapUI` szukają Canvasa ze swojej sceny (`FindOwnCanvas`), a nie pierwszego lepszego (łapały Canvas MainMenu); minimapa nie rzuca błędu, gdy Canvas zniknie.
- Las_01: Closed/Open Visual wyjść wskazywały na samo wyjście (wyłączałoby całe wyjście) → do ustawienia na None.
- „Grafiki do Akwitanii”: tabela „Kolejność dla grafika: demo Wyniszczenia” (19 pozycji, priorytety 1–3, kolumna Status; P1 224 h, P2 240 h, P3 60 h, z poprawkami ok. 630 h).
- GitHub: zamknięte #59, #60, #61, #62, #64, #65, #69, #77, #82 (pętla komnat działa w Unity, nagrody z Item Prefab z ItemData); komentarze postępu w #18, #63, #66, #67, #68, #84. Faktyczne nazwy: scena obozu `Oboz` (użytkownik przemianował z `Camp`), scena biegu `Run_Forest`.
- **Okruchy esencji (#67):** waluta stała. Za każdą komnatę z walką `biomeLevel × essencePerRoom` (las 1, 2. kraina 2, 3. kraina 3), opcjonalna premia za minibossa/bossa (`miniBossCurrency`, `bossCurrency`, domyślnie 0). Ceny ulepszeń rosną wykładniczo. `MetaProgress.EssenceText` (odmiana: okruch/okruchy/okruchów), `TrySpendCurrency`, poziomy ulepszeń. Licznik `EssenceCounterUI`. `RunTracker.essenceEarned` do podsumowania.
- **Tajemniczy handlarz w obozie (#78):** `CampMerchantTalk` + `CampMerchantData` (`Dialogues/Shopkeeper/Handlarz_Oboz.asset`): powitanie → sklep stałych ulepszeń (cena = baseCost × costMultiplier^poziom) / opowieść o krainie / pożegnanie. Ulepszenia: twarda skóra (+WIT), siła drwala (+SIŁ), wrodzony talent (+punkty), sakiewka (+25 zł), zapasowa mikstura, Dash-cios (znacznik w MetaProgress). Działają na start biegu (`RunTracker.permanentUpgrades` = ten sam plik). W obozie handlarz bez zawodu „Kupiec”; między komnatami handluje sprzętem. `DialogueOption.onChosen` (NonSerialized) – opcje z kodu mogą coś robić po wyborze.

---

### 2026-12-03
- **Podsumowanie biegu (#63):** nowy `RunSummaryUI`, budowany sam na Canvasie `DeathScreenUI` (nic nie trzeba ustawiać; opcjonalne pola: czcionka, grafiki ramki/przycisku 9-slice). W trybie Endless zastępuje stary panel śmierci (czerwone tło zostaje): komnaty z rekordem, pokonani, poziom i klasa, czas, zdobyte okruchy i stan przy ognisku, „Nowy rekord!”, kto zabił. „Wróć do ogniska [E]” (też Enter, po 0,8 s) i „Menu główne”. `RunTracker`: `kills`, czas biegu, `lastAttacker`, `LastSummary` (`RunSummaryData`), `RegisterKill`, `NoteAttacker` (wołają `Room`, `EnemyMeleeAttack`, `EnemyProjectile` przez nowe pole `owner` ustawiane w `ArcherAI`, nowe AI). `MetaProgress`: `BestRooms`, `BestLevel`, liczniki na całe życie (`TotalKills`, `TotalRoomsCleared`, `TotalEssenceEarned`, `BossesKilled`, `MiniBossesKilled`; `RecordRunTotals`, `CountBossKill` w `RunManager`) – pod przyszłe osiągnięcia (#88).
- **Przeciwnicy lasu ustaleni z użytkownikiem:** dzik (mądrzejszy), wilk, leprekaun, rabusie (BanditMeele1 + BanditRange2), rój os; miniboss **drzewiec**, boss **Aztekowiec / Khaz'ka**. Grzybiak, błędny ognik, Prastary Ent → inne krainy (#85). Rozmowa z bossem wymuszona po podejściu.
- **`EnemyBrain`** (baza): agro i gubienie agro, `CombatTracker`, Stun/Slow, ruch przez `DesiredVelocity`, odbijanie sprite'a (samo się wyłącza, gdy Animator ma `MoveX`), parametry Animatora tylko jeśli istnieją, telegraf kolorem (`Tint`), `TryHitPlayer` (nietykalność dasha, `onHitStatus`, kto zabił), `IsBlocked` (rb.Cast, ignoruje gracza i stworzenia), `PredictPlayer`, `DifficultyScale` (stosunek `baseDmg` po `Room` do tego z Awake), `Damage` = baseDmg × `damageMultiplier`. `IRoomEnemy.EnterRoomMode` – w komnacie wróg widzi z daleka i nie odpuszcza.
- **Dzik (`CreatureAI` przepisany na `EnemyBrain`):** pola jak wcześniej (`walkSpeed`, `runSpeed`, `prepTime`, `attackDamage`, agro), nowe: `chargeRange`, `minChargeDistance` (za blisko → odskok), `overshoot`, `aimLead`, `hitRadius`, `recoverTime`, `dazeTime`, `chargeCooldown`. Usunięte pola czasów spaceru (jest wspólny spacer z bazy). Animator: `Attack`, opcjonalnie `Prep`, `Dazed`. Obrażenia szarży rosną z trudnością (`Scaled`).
- **`WolfAI`:** stado dzieli okrąg (każdy wilk swój kąt), jeden skok naraz (`packAttackGap`), zapowiedź, skok z wyprzedzeniem, krwawienie, odwrót. **`LeprechaunAI`:** pierścień `preferredRange`, podskoki, taniec (`Dance` bool), rzut gazem (lot po łuku + koło + chmura trucizny), ucieczka z „pierdnięciem”. **`SwarmAI`:** orbita z szumem Perlina, zryw i ukłucie. **`TreantBossAI`:** uderzenie z kołem (obrażenia + spowolnienie), korzenie pod graczem, druga faza <50% (szybszy, fala korzeni, napis nad głową). **`EnemyAreaHazard`:** `Settings` (promień, zapowiedź, lot, wybuch, chmura z tickami, status), rysuje kółka z kodu, opcjonalny prefab grafiki.
- **`BossIntro`:** na prefabie bossa; wyłącza AI (EnemyBrain/BossController/BanditAI/ArcherAI) do końca rozmowy, rozmowa startuje po wejściu w `triggerRadius`, imię i portret bossa w oknie, `repeatLines` w kolejnych biegach (znacznik `Intro_<imię>` w `MetaProgress`), atak z daleka budzi bossa bez rozmowy.
- `Room` ustawia też agro `ArcherAI` i `BossController` oraz woła `IRoomEnemy`. Kod sprawdzony kompilatorem mono na zaślepkach Unity (składnia i typy nowych plików), nie w Unity.
- **Omijanie przeszkód (po teście wilka, który drgał przy drzewie):** `EnemyBrain.Steer(dir)` – najpierw prosto, potem obrót o 35/70/105/140° w bok; wybrana strona trzyma się `detourCommitTime` (0,5 s), sonda `avoidProbe` (0,45). `StuckTime` (chce iść, a stoi). Wilk przy zaklinowaniu > 0,6 s zmienia kierunek krążenia i przeskakuje o 120° po okręgu. `Steer` używają: wilk (krążenie, odwrót), dzik (podchodzenie), drzewiec (chód).
- **Leprekaun przy drzewie spamował gazem:** ucieczka odpalała się co klatkę (skok w drzewo kończył się od razu), a każda miała 40% szansy na chmurę. Teraz: `fleeCooldown` (0,8 s), `fartCooldown` (4 s), `maxActiveClouds` (2 chmury naraz na leprekauna, dotyczy też rzutów), ucieczka przez `Steer` (w bok, a przyparty stoi).
- GitHub: #72–#75 przemianowane i opisane od nowa, komentarze w #63, #72–#74, #76, #85; nowe **#88 System osiągnięć** (W7, `priorytet: 4 – później`).

### 2026-12-04
- Użytkownik: moby i komnaty gotowe (wygląd dopracuje później). Plan dalej: 1) skażenie + kwestie bossów → 2) W2: #66 towar handlarza z głębokości, rzadkość łupu z głębokością → 3) W3: #70 tempo poziomów, #71 nowe umiejętności (8–12) → 4) pierwszy pełny bieg na próbę i balans.
- **`CorruptionAura` (skażenie barona):** `Room` dokleja ją każdemu wrogowi komnaty (pole `addCorruption`, domyślnie wł.; ręcznie dodana na prefabie nie jest nadpisywana). Czarno-zielone kwadraciki unoszą się z dolnej części sprite'a (`motesPerSecond` 7, `riseHeight`, `moteSize`, `greenShare`), materiał i warstwa jak sprite wroga (światło działa tak samo), kolejność +1. Przy śmierci: rozbłysk oczyszczenia (`burstCount` 14) i romb-okruch esencji (tylko w Endless, ozdoba – okruchy liczy komnata), który podskakuje i leci do gracza. Cząsteczki żyją w osobnym obiekcie `<wróg>_Skazenie`, więc dogasają po zniszczeniu wroga. Klatki od grafika: `Mote Frames`, `Shard Frames`.
- **Kwestie bossów (szkic w czacie):** drzewiec – skażony dawny strażnik lasu; Khaz'ka – sługa barona, czuje każdą oczyszczoną bestię. Pierwsza rozmowa 4 kwestie + powtórka 1 kwestia, `fightText` własny.
- GitHub: zamknięte #63, #67, #78, #72, #73 (z komentarzami); komentarz w #76.
- **`BossIntro`: podejście jako cutscenka** (`autoWalk`, domyślnie wł.): `walkStartDelay` (0,8 s) po pojawieniu się bossa blokada `UILock("BossIntro")`, gracz sam idzie do bossa (`walkSpeed` 3, animator gracza `Horizontal`/`Vertical`/`Speed`), staje w `walkStopDistance` (3) albo wcześniej w `triggerRadius` i startuje rozmowa; zabezpieczenia: `walkTimeout` 6 s, utknięcie 0,5 s, zdjęcie blokady w `OnDisable`. Uwaga: pole `Pause During Intro` zostawiać puste (przeciągnięty obiekt łapie CapsuleCollider2D zamiast AI); pusta lista `Lines` = brak rozmowy.


- **Punkt 2 planu (W2), czeka na test:** `LootTable.Roll()` w biegu (Endless + `RunManager.instance`) sam używa `Roll(boost, maxRarity)`: waga × (1 + boost)^stopień rzadkości; działa dla nagród, łupu z wrogów (`CreatureLoot`), skrzyń i handlarza. `RunManager`: `rarityBoostPerRoom` 0,08, `rarityBoostPerLoop` 0,6, `bossRarityBonus` 0,8, `epicFromRoom` 4, `legendaryFromRoom` 9, `RarityBoost()`, `MaxRarity()`; nagroda minibossa/bossa ma limit o stopień wyżej. Nowy `RunMerchantStock` (na handlarzu w komnacie handlarza, obok `NPCStats` z zawodem Kupiec): w `Start` losuje `stockCount` 5–8 różnych przedmiotów z `stockTable` (+`extraRarityBoost` 0,3) + `alwaysInStock`, wpisuje do `NPCStats.shopItems`, `RefreshShopStock`; ceny kupna × `NPCStats.priceMultiplier` (nowe pole NonSerialized, używa `ShopManager.GetBuyPrice`) = 1 + 3%/komnatę + 30%/okrążenie. Komentarze w #66 i #68.

- **Punkt 3 planu, część A – tempo poziomów (#70):** `RunTracker` w Endless przy resecie postaci ustawia `runFirstLevelExp` 80, `runLevelScaling` 1,15 (cel: poziom 3 po ~2 komnatach, 5 przy minibossie, 7–8 przy bossie) i `PlayerSkills.levelsPerSkillPoint` = `runLevelsPerSkillPoint` 1 (punkt umiejętności co poziom; nadal 2 pkt statystyk). `RunTracker.RunSeconds`. `RunManager`: `RouteIndex`, `RouteLength`, `CurrentRoomType`, log `[Tempo] Komnata x/y (okr.), min, poziom, EXP, trudność` w konsoli po każdej komnacie. Nowy `RunInfoUI` (pola TMP: `levelText` – plakietka na portrecie, `expText`, `roomText` – „Komnata 5/11 · minibos”, w obozie „Obóz”, od 2. okrążenia dopisek); użytkownik chce to widoczne cały czas w grze (referencja: pod licznikiem okruchów).
- **Część B – umiejętności (#71), lista zatwierdzona:** Siła: Rozpłatanie (akt.: cios w półkolu, odrzut + krwawienie), Szał bitewny (pas.: +8% obr. na 5 s za zabójstwo, do 5×). Witalność: Kamienna skóra (akt.: 4 s −60% obrażeń), Drugi oddech (pas.: **raz na bieg** – zmiana od użytkownika – przy <25% HP leczy 30%). Inteligencja: Kula ognia (akt.: wybuch + podpalenie), Mroźna fala (akt.: spowolnienie wokół). Zręczność: Wachlarz noży (akt.: 5 noży, krwawienie), Cień po dashu (pas.: +50% szansy na kryt po dashu). Charyzma: Pieśń wojenna (akt.: 6 s +20% obr. i szybkości, małe leczenie), Złoty język (pas.: +30% złota z wrogów, −15% cen u handlarza). Ulepszenia: Kościana horda (+1 szkielet, zatruwają), Podwójny młyniec (wir 2×). Drzewko nie blokuje klasą (gałąź = tylko miejsce węzła). Efekty rysowane w kodzie na start; **użytkownik chce móc później podmieniać/nadawać animacje umiejętnościom** (pola na prefab/klatki/trigger animatora gracza) – co trudniejsze, zapisać na później. Kolejność: najpierw system pasywnych, potem aktywne po kolei. Użytkownik może dorzucić pomysły.

- **Pasywne umiejętności (#71, część 1):** `SkillData`: enum `PassiveKind` (BattleFrenzy, SecondWind, DashCrit, GoldenTongue, ExtraSummons, DoubleCast) + pola `passiveKind`, `passiveValue`, `passiveValue2`, `passiveDuration`, `passiveMaxStacks`, `upgradesSkill` (znaczenie opisane przy enumie). Nowy `PlayerPassives` (dokleja go `PlayerSkills.Awake`): lista odblokowanych pasywnych z `SkillDatabase`, odświeżana na `onSkillsChanged`. `PlayerStats`: nowe pola NonSerialized `bonusDamagePercent` (pasywne, co klatkę), `buffDamagePercent` (pod aktywne), `tempCritBonus`, `damageTakenMultiplier` (pod Kamienną skórę), `goldGainMultiplier`, `bonusDiscount`; `RollCrit()` (wszystkie rzuty na kryt gracza: PlayerMeleeAttack, Projectile, FireSparkProjectile, DashStrike), `AddLootMoney()` (Creature, CreatureLoot), zdarzenie `onAfterDamage` przed sprawdzeniem śmierci. `Creature.OnAnyDeath` (statyczne). `SummonedCreatureAI` nakłada `onHitStatus` przy trafieniu. `PlayerSkills`: Kościana horda w `CastSummon` (+sługi ponad limit, trucizna 100%), Podwójny młyniec w `CastActiveEffect` (`RecastLater`), pasywnej nie da się „rzucić”. 6 assetów w `Resources` (BattleFrenzy, SecondWind, DashShadow, GoldenTongue, BoneHorde, DoubleWindmill) dopisanych do `SkillDatabase`; gałęzie: Barbarzyńca, Obrońca, Łowca, Bard, Nekromanta, Mnich. Drugi oddech resetuje się, gdy pasywna znika z odblokowanych (czyli każdy nowy bieg). W `Resources` jest też `Acrobatics` użytkownika (Passive bez rodzaju – nic nie robi).

## Wyniszczenie (koncepcja, ustalona 2026-12-01)
- **Hades + RPG.** Gramy Wojciechem. Obóz (jedna komnata) → bieg przez komnaty krainy → minibos w połowie → boss na końcu → kolejne krainy → nieskończone piętra. Po śmierci powrót do obozu.
- **W biegu:** EXP i poziomy, punkty statystyk i umiejętności, klasy liczone z podziału punktów jak dotąd. Nagrody za komnaty: EXP i punkty, przedmioty z rzadkością, złoto (wybór drogi po symbolu nad drzwiami). Handlarz między komnatami. **Po śmierci wszystko z biegu przepada.**
- **Obóz:** za walutę stałą (okruchy esencji) bonusy startowe, nowe bronie, nowe gałęzie umiejętności, lepsze łupy. Do tego stojak z bronią i manekin.
- **Rozmowy:** tylko handlarz i bossowie przed walką (zwykły `DialogueManager`).
- **Skażenie barona (2026-12-03):** wrogowie Wyniszczenia mają czarne/ciemnozielone cząsteczki (odróżnia ich od wersji fabularnych). Fabularnie: baron wyssał esencję lasu i skaził stworzenia; pokonując je, Wojciech je oczyszcza, a uwolnione okruchy esencji przywracają las do normalności. Grafik rysuje klatki cząsteczek, rozbłysk oczyszczenia i okruch; ruch i kolory w Unity (system cząsteczek). Do zrobienia w kodzie.
- Roadmapa (artefakt) i „Grafiki do Akwitanii” zaktualizowane 2026-12-03 (nowa lista wrogów, drzewiec, Aztekowiec, skażenie; grafika demo ok. 570 h).
- **Demo:** 1 kraina, **Zaczarowany Las**: przeciwnicy dzik, wilk, leprekaun, rabusie (wręcz i łuk), rój os; minibos **drzewiec**, boss **Aztekowiec / Khaz'ka** (zmiana 2026-12-03); bieg ok. 15 min, po bossie kolejne okrążenia z wyższą trudnością. Postacie w **4 kierunkach**.
- **Szacunek:** kod demo ok. 355 h (6–9 mies. przy 10–15 h/tydz.), grafiki demo ok. 580 h (9–14 mies. przy 10–16 h/tydz.), demo ok. wrzesień 2027 – luty 2028. Pełne Wyniszczenie: +650 h grafiki. Tryb fabularny potem ok. 1100–1200 h grafiki.
- Gdzie: roadmapa (artefakt „Roadmapa Akwitanii”, wersja z 2026-12-01 + PDF), sekcja „Wyniszczenie: grafiki do demo” w „Grafikach do Akwitanii”, GitHub W1–W7 (#59–#87 + przeniesione #12, #17, #18, #48, #50, #52, #53).

## Otwarte sprawy
- [ ] **NASTĘPNE (2026-12-03):** użytkownik robi komnaty. Test w Unity: podsumowanie biegu (#63), dzik v2, prefaby wilka, leprekauna, osy i drzewca, `BossIntro` na drzewcu i Aztekowcu (kwestie do napisania), rabusie w falach. Potem balans wrogów, #66 towar handlarza z głębokości, #70 tempo poziomów. Po bossie docelowo nowa kraina (#84); w demo okrążenie lasu.
- [ ] Wpisać kwestie w `BossIntro` drzewca i Aztekowca, przetestować, zamknąć #74, #75, #76. Sprawdzić wygląd `CorruptionAura` w komnacie.
- [ ] Przebudowa dialogów, etap 1 (#57, odłożona do trybu fabularnego) – kwestia gracza w oknie (portret + imię Wojciecha, klik „dalej”), pole pełnej kwestii gracza, opcje „bez wypowiedzi”, ręczny auto-wybór w węźle (nie liczyć opcji!), puste pole na głos. Nowe pola opcjonalne, stare 17 węzłów działa bez zmian. Klawisz „dalej”: nie Spacja (dash) ani E. Etap 2 (później, z `CutscenePlayer`): lista kwestii z wieloma mówiącymi (scena z baronem: baron, Bogdan, Wojciech).
- [ ] Sprawdzić w Unity, czy `FadeWhenPlayerBehind` jest dodany do prefabu drzewa i działa.
- [ ] MainMenu → `MainMenuUI` → **Options Back Button** jest puste. Podpiąć `BackOptionsButton`.
- [ ] Usunąć zbędne `Global Volume`: 2 w prefabie opcji (pod `FullScreenText (TMP)` i `FullScreenToggle`) i 1 w Bootstrap pod Canvasem.
- [ ] Lassi: opcjonalny węzeł powitania „znajomy” (`Lassi_Start_Znajomy`) i przepięcie powrotów z `ask_for_place`, `ask_for_someone` i `flirt`.
- [ ] Ramki UI jako 9-slice (Sprite Editor → Border, Image Type: Sliced).
- [ ] Sprawdzić w Unity przewijanie opcji dialogu (Lassi ma 6+ opcji), potem zamknąć #9.

## Pomysły na później (po pierwszym wycinku gry)
- Poziomy trudności. Na łatwym np. 1,5 s przerwy dzika po szarży; ta przerwa jest teraz w kodzie, ale nie działa.
- Warunki dialogów zależne od sympatii (np. ent wypomina cios).
- Pixel-perfect skalowanie UI (Reference Resolution 640×360).
- Playtest ze znajomymi przez `FeedbackPanel`.

## Muzyka
Plan nauki teorii muzyki i kompozycji z Claude w MuseScore Studio (MuseHub zainstalowany). Odłożone na później, szczegóły są w pamięci Claude.

## Fabuła (stan konceptu)
Pełny scenariusz jest w Notion: **Akwitania → Lore** (wersja 3, 2026-11-03), schemat blokowy jako artefakt „Scenariusz Akwitanii”.
- Bohater **Wojciech** z wioski. Prolog: trening milicji u **Bogdana** (sołtys, instruktor), Rozelia (sympatia), atak rabusiów, Bogdan zatruty.
- Akt 1: antidotum od druidki **Lassi** za obietnicę powrotu, kruk śledzi gracza; wyręb drwali (**Boromir**): atak / układ (boss **Khaz'ka**, czyli Aztekowiec) / oba. Rabusie przechodzą na służbę barona.
- Akt 2: wieś (ciasteczka dla Rozelii, stolarz Tomasz i obóz bandytów), prośba Lassi, zwiadowcy **Wastera**, przyjazd barona z kordonem, Wojciech jedzie do zamku.
- Akt 3 (zarys, 2026-11-13): baron potrzebuje pieniędzy i wysyła Wojciecha do jaskini pod zamkiem (70% dla barona). Atak na barona = porażka i powrót do początku rozmowy. Dziedziniec: kowal (zadanie z częścią do artefaktu, nagroda miecz + lepszy sklep), stajenny (przepisy na Paladyna i Skrytobójcę). Jaskinia: golem, potem lochy z falami (wariant 2), na końcu czarodziej: zabić (= strona barona, bez ucieczki) albo dogadać się i oddać artefakt wybranej stronie. Nocna ucieczka: kawaleria Siemki; Boromir (jeśli żyje) pomaga albo łączy siły z Siemką przeciw baronowi. Tajemniczy nieznajomy = Bogdan (wyjaśni się w epilogu). Kruk śledzi gracza dalej.
- Stajenny: były słynny skrytobójca, ścigany listem gończym; po nieudanym zamachu (dwie strzały) pokutuje przy koniach. Przeszłość wychodzi na jaw tylko po stronie barona.
- Epilog: przygotowania i rozmowy w obu obozach, potem bitwa w sekcjach: fale przeciwników + ratowanie sojuszników z potrzasku jako kolejne cele (np. mury, potem dziedziniec). Od epilogu scenariusze pisane osobno dla każdej strony. „Artefakt” to nazwa robocza (osobne przedmioty).
- Po ukończeniu gry: tryb **„Wyniszczenie”** (nieskończone lochy z coraz silniejszymi przeciwnikami i bossami).
- Szacowany czas: prolog 15–20 min, akt 1 25–40 min, akt 2 30–45 min.
