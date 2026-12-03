using UnityEngine;

// WYJSCIE Z KOMNATY (drzwi, przesmyk miedzy drzewami...).
// Zamkniete do oczyszczenia komnaty. Potem pokazuje symbol nagrody NASTEPNEJ komnaty
// (jak w Hadesie) - gracz wybiera droge, wchodzac w wybrane wyjscie.
//
// Ustawienie: obiekt z BoxCollider2D (Is Trigger) w przejsciu + ten skrypt.
//   - Blocker: dziecko z kolizja (nie trigger), ktore zamyka przejscie,
//   - Closed Visual / Open Visual: opcjonalna grafika zamknietych i otwartych drzwi,
//   - Reward Icon: SpriteRenderer nad wyjsciem (symbol nagrody ustawia RunManager).
// Wyjscie niewykorzystane w danej komnacie zostaje zamkniete i bez symbolu.
[RequireComponent(typeof(Collider2D))]
public class RoomExit : MonoBehaviour
{
    public enum ExitState { Closed, Open, Unused }

    public GameObject blocker;
    public GameObject closedVisual;
    public GameObject openVisual;
    public SpriteRenderer rewardIcon;

    public ExitState State { get; private set; } = ExitState.Closed;
    public RewardType Reward { get; private set; }

    void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    public void SetState(ExitState state)
    {
        State = state;
        bool open = state == ExitState.Open;

        if (blocker != null) blocker.SetActive(!open);
        if (closedVisual != null) closedVisual.SetActive(!open);
        if (openVisual != null) openVisual.SetActive(open);
        if (rewardIcon != null) rewardIcon.gameObject.SetActive(open);
    }

    public void Open(RewardType reward, Sprite icon)
    {
        Reward = reward;
        if (rewardIcon != null) rewardIcon.sprite = icon;
        SetState(ExitState.Open);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (State != ExitState.Open) return;
        if (!other.CompareTag("Player")) return;
        if (RunManager.instance != null) RunManager.instance.GoThrough(this);
    }
}
